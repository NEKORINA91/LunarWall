// "Now playing": asks Windows what is playing (the same source as the volume pop-up) and sends play, pause and skip.
// These Windows features are looked up by name while running, so the compiler inside Windows can still build the app.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace LunarWall
{
    class Media : IDisposable
    {
        const string Dotnet = ", System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089", Control = "Windows.Media.Control.GlobalSystemMediaTransportControlsSession";
        readonly Action<Dictionary<string, object>> onState; readonly AutoResetEvent wake = new AutoResetEvent(false); readonly Queue<KeyValuePair<string, double>> orders = new Queue<KeyValuePair<string, double>>(); volatile bool wanted, watching, once, over, again;
        Type managerType, sessionType, propsType, infoType, timeType; MethodInfo asTask; object manager; string songKey, art = "", lastSent; double lastPos; DateTime lastAt;
        public Media(Action<Dictionary<string, object>> state) { onState = state; var t = new Thread(Run) { IsBackground = true, Name = "Now playing" }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
        public bool Wanted { set { if (value && !wanted) { again = true; wanted = true; wake.Set(); } wanted = value; } }
        /// <summary>Slower checks, for the list of songs you play a lot.</summary>
        public bool Watching { set { if (value && !watching) { again = true; watching = true; wake.Set(); } watching = value; } }
        /// <summary>One look right now, whatever else is on.</summary>
        public void Once() { again = true; once = true; wake.Set(); }
        public void Order(string what, double value) { lock (orders) if (orders.Count < 5) orders.Enqueue(new KeyValuePair<string, double>(what, value)); wake.Set(); }
        public void Dispose() { over = true; wake.Set(); }

        void Run()
        {
            int fails = 0;
            while (!over)
            {
                wake.WaitOne(wanted ? 1000 + Math.Min(fails, 10) * 3000 : watching ? 5000 + Math.Min(fails, 10) * 3000 : Timeout.Infinite); if (over) return; bool asked = once; once = false; if (!wanted && !watching && !asked) continue; if (asked) again = true;
                try { if (manager == null) Setup(); Look(); fails = 0; }
                catch (Exception e)
                {
                    while (e is TargetInvocationException || e is AggregateException) { if (e.InnerException == null) break; e = e.InnerException; }
                    if (fails++ == 0 || asked) { Log.Write("Now playing: " + e); lastSent = null; onState(new Dictionary<string, object> { { "t", "np" }, { "state", "error" }, { "title", "" }, { "artist", "" }, { "error", e.Message } }); } manager = null;
                }
            }
        }
        static Type Win(string name) { return Type.GetType(name + ", " + name.Substring(0, name.LastIndexOf('.')) + ", ContentType=WindowsRuntime", true); }
        void Setup()
        {
            managerType = Win(Control + "Manager"); sessionType = Win(Control); propsType = Win(Control + "MediaProperties"); infoType = Win(Control + "PlaybackInfo"); timeType = Win(Control + "TimelineProperties");
            asTask = Type.GetType("System.WindowsRuntimeSystemExtensions" + Dotnet, true).GetMethods().First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");
            manager = Wait(managerType.GetMethod("RequestAsync").Invoke(null, null), managerType); if (manager == null) throw new InvalidOperationException("Windows didn't share what is playing");
        }
        object Wait(object operation, Type result)
        {
            var task = (Task)asTask.MakeGenericMethod(result).Invoke(null, new[] { operation }); if (!task.Wait(4000)) throw new TimeoutException("Windows took too long to answer");
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }
        static object Get(Type t, object o, string name) { return t.GetProperty(name).GetValue(o, null); }

        void Look()
        {
            var session = managerType.GetMethod("GetCurrentSession").Invoke(manager, null);
            while (true)
            {
                KeyValuePair<string, double> o; lock (orders) { if (orders.Count == 0) break; o = orders.Dequeue(); }
                if (session != null) { Obey(session, o.Key, o.Value); Thread.Sleep(250); again = true; }
            }
            if (session == null) { songKey = null; Send("none", "", "", "", 0, 0, false); return; }
            var props = Wait(sessionType.GetMethod("TryGetMediaPropertiesAsync").Invoke(session, null), propsType); if (props == null) return;
            string title = (string)Get(propsType, props, "Title") ?? "", artist = (string)Get(propsType, props, "Artist") ?? "", source = Name((string)Get(sessionType, session, "SourceAppUserModelId") ?? "");
            bool playing = Get(infoType, sessionType.GetMethod("GetPlaybackInfo").Invoke(session, null), "PlaybackStatus").ToString() == "Playing";
            var line = sessionType.GetMethod("GetTimelineProperties").Invoke(session, null); double pos = ((TimeSpan)Get(timeType, line, "Position")).TotalSeconds, end = ((TimeSpan)Get(timeType, line, "EndTime")).TotalSeconds;
            var updated = (DateTimeOffset)Get(timeType, line, "LastUpdatedTime"); if (playing && updated.Year > 2000) pos += Math.Max(0, (DateTimeOffset.Now - updated).TotalSeconds); if (end > 0) pos = Math.Min(pos, end);
            var key = title + "\n" + artist;
            if (key != songKey) { songKey = key; art = ""; Thread.Sleep(150); }
            if (art == "") art = Art(Get(propsType, props, "Thumbnail"));   // some players add the cover a moment later, so keep asking until there is one
            Send(playing ? "playing" : "paused", title, artist, source, pos, end, playing);
        }
        void Send(string state, string title, string artist, string source, double pos, double end, bool playing)
        {
            var id = state + "|" + title + "|" + artist + "|" + Math.Round(end) + "|" + art.Length; double expected = playing ? lastPos + (DateTime.Now - lastAt).TotalSeconds : lastPos;
            if (!again && id == lastSent && Math.Abs(expected - pos) < 2) return; again = false; lastSent = id; lastPos = pos; lastAt = DateTime.Now;
            onState(new Dictionary<string, object> { { "t", "np" }, { "state", state }, { "title", title }, { "artist", artist }, { "source", source }, { "pos", pos }, { "end", end }, { "art", state == "none" ? "" : art } });
        }
        void Obey(object session, string what, double value)
        {
            var name = what == "play" ? "TryTogglePlayPauseAsync" : what == "next" ? "TrySkipNextAsync" : what == "prev" ? "TrySkipPreviousAsync" : what == "seek" ? "TryChangePlaybackPositionAsync" : null; if (name == null) return; object[] args = null;
            if (what == "seek") { var line = sessionType.GetMethod("GetTimelineProperties").Invoke(session, null); var end = (TimeSpan)Get(timeType, line, "EndTime"); if (end.Ticks <= 0) return; args = new object[] { (long)(end.Ticks * Math.Max(0, Math.Min(1, value))) }; }
            Wait(sessionType.GetMethod(name).Invoke(session, args), typeof(bool));
        }
        string Art(object reference)
        {
            if (reference == null) return "";
            try
            {
                var open = Wait(Win("Windows.Storage.Streams.IRandomAccessStreamReference").GetMethod("OpenReadAsync").Invoke(reference, null), Win("Windows.Storage.Streams.IRandomAccessStreamWithContentType"));
                var read = Type.GetType("System.IO.WindowsRuntimeStreamExtensions" + Dotnet, true).GetMethods().First(m => m.Name == "AsStreamForRead" && m.GetParameters().Length == 1);
                using (var s = (Stream)read.Invoke(null, new[] { open })) using (var copy = new MemoryStream())
                {
                    var part = new byte[32768]; int n; while ((n = s.Read(part, 0, part.Length)) > 0) { copy.Write(part, 0, n); if (copy.Length > 20000000) return ""; }
                    if (copy.Length == 0) return ""; copy.Position = 0; using (var image = Image.FromStream(copy)) return Pictures.Url(image, 320, false);
                }
            }
            catch (Exception e) { Log.Write("Cover: " + (e.InnerException ?? e).Message); return ""; }
        }
        /// <summary>Turns an app id such as "Spotify.exe" or "SpotifyAB.SpotifyMusic_x!Spotify" into a short name.</summary>
        static string Name(string id)
        {
            if (id.Contains("!")) id = id.Substring(id.LastIndexOf('!') + 1); if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = Path.GetFileNameWithoutExtension(id); if (id.Length == 0 || id.Length > 24 || id.Length >= 12 && id.All(Uri.IsHexDigit)) return "";
            return char.ToUpperInvariant(id[0]) + id.Substring(1);
        }
    }

    static class Pictures
    {
        /// <summary>Shrinks a picture and packs it as text the wallpaper page can show.</summary>
        public static string Url(Image image, int size, bool clear)
        {
            double k = Math.Min(1.0, (double)size / Math.Max(image.Width, image.Height)); int w = Math.Max(1, (int)(image.Width * k)), h = Math.Max(1, (int)(image.Height * k));
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) using (var m = new MemoryStream())
            {
                using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(image, 0, 0, w, h); }
                b.Save(m, clear ? ImageFormat.Png : ImageFormat.Jpeg); return (clear ? "data:image/png;base64," : "data:image/jpeg;base64,") + Convert.ToBase64String(m.ToArray());
            }
        }
    }
}

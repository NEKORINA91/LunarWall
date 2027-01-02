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
        Type managerType, sessionType, propsType, infoType, timeType; MethodInfo asTask; object manager; string songKey, art = "", lastSent; double lastPos; DateTime lastAt; readonly Cover cover = new Cover(); bool listFailed; volatile bool songsOnly = true;
        public Media(Action<Dictionary<string, object>> state) { onState = state; var t = new Thread(Run) { IsBackground = true, Name = "Now playing" }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
        public bool Wanted { set { if (value && !wanted) { again = true; wanted = true; wake.Set(); } wanted = value; } }
        /// <summary>Slower checks, for the list of songs you play a lot.</summary>
        public bool Watching { set { if (value && !watching) { again = true; watching = true; wake.Set(); } watching = value; } }
        /// <summary>Leaves out long videos and video editors.</summary>
        public bool SongsOnly { set { if (value == songsOnly) return; songsOnly = value; again = true; wake.Set(); } }
        /// <summary>One look right now, whatever else is on.</summary>
        public void Once() { again = true; once = true; wake.Set(); }
        public void Order(string what, double value) { lock (orders) if (orders.Count < 5) orders.Enqueue(new KeyValuePair<string, double>(what, value)); wake.Set(); }
        public void Dispose() { over = true; wake.Set(); }

        void Run()
        {
            int fails = 0;
            while (!over)
            {
                wake.WaitOne(wanted || watching && cover.New && fails == 0 ? 1000 + Math.Min(fails, 10) * 3000 : watching ? 5000 + Math.Min(fails, 10) * 3000 : Timeout.Infinite); if (over) return; bool asked = once; once = false; if (!wanted && !watching && !asked) continue; if (asked) again = true;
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
            var best = Best(); var session = best == null ? null : best.Session; bool obeyed = false;
            while (true)
            {
                KeyValuePair<string, double> o; lock (orders) { if (orders.Count == 0) break; o = orders.Dequeue(); }
                if (session != null) { Obey(session, o.Key, o.Value); Thread.Sleep(250); again = obeyed = true; }
            }
            if (obeyed) best = Best(); if (best == null) { songKey = null; Send("none", "", "", "", 0, 0, false, true, ""); return; }
            if (best.Key != songKey) { songKey = best.Key; cover.Start(DateTime.UtcNow); art = ""; Thread.Sleep(150); }
            if (cover.Due(DateTime.UtcNow))
            {
                var now = Read(best.Session) ?? best; if (now.Key != best.Key) { again = true; cover.Start(DateTime.UtcNow); wake.Set(); return; }      // it changed just now: look again in a moment
                var bytes = Bytes(Get(propsType, now.Props, "Thumbnail")); if (bytes != null) { var was = cover.Hash; if (!cover.Take(bytes, best.Artist, Browser(best.Id), DateTime.UtcNow)) art = ""; else if (cover.Hash != was || art == "") art = Small(bytes); }
            }
            Send(best.Playing ? "playing" : "paused", best.Title, best.Artist, Name(best.Id), best.Pos, best.End, best.Playing, best.Song, best.Id);
        }

        // ---- choosing what to show ----
        internal class Seen { public object Session, Props; public string Title, Artist, Id; public bool Playing; public double Pos, End; public string Key { get { return Title + "\n" + Artist + "\n" + Id; } } public bool Song { get { return End <= Longest && !Editor(Id, Title, Artist); } } }
        /// <summary>Anything over 15 minutes is probably a video or a movie.</summary>
        internal const double Longest = 900;
        static bool Has(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
        static readonly string[] Editors = { "clipchamp", "capcut", "resolve", "premiere", "videoeditor" }, Browsers = { "chrome", "edge", "firefox", "308046B0AF4A39CB", "brave", "opera", "vivaldi", "zen" };
        internal static bool Editor(string id, string title, string artist) { return Editors.Any(e => Has(id, e)) || Has(title, "clipchamp") || Has(artist, "clipchamp.") || Has(artist, "capcut."); }
        internal static bool Browser(string id) { return Browsers.Any(b => Has(id, b)); }
        /// <summary>The first one is what Windows itself would show. A song that is playing wins, then a paused one.</summary>
        internal static Seen Choose(IEnumerable<Seen> all, bool songsOnly)
        {
            Seen paused = null; foreach (var s in all) { if (!songsOnly) return s; if (!s.Song) continue; if (s.Playing) return s; if (paused == null) paused = s; } return paused;
        }
        Seen Best() { return Choose(Sessions(), songsOnly); }
        /// <summary>Reads the next player only when it is needed, so one player costs no more than before.</summary>
        IEnumerable<Seen> Sessions()
        {
            var first = managerType.GetMethod("GetCurrentSession").Invoke(manager, null); if (first == null) yield break; var s = Read(first); if (s != null) yield return s;
            foreach (var o in Others()) { Seen x = null; try { x = Read(o); } catch { } if (x != null) yield return x; }      // one of them may have just closed
        }
        List<object> Others()
        {
            var r = new List<object>(); if (listFailed) return r;
            try
            {
                var list = managerType.GetMethod("GetSessions").Invoke(manager, null); int n = (int)typeof(IReadOnlyCollection<>).MakeGenericType(sessionType).GetProperty("Count").GetValue(list, null); var item = typeof(IReadOnlyList<>).MakeGenericType(sessionType).GetProperty("Item");
                for (int i = 0; i < n && i < 8; i++) r.Add(item.GetValue(list, new object[] { i }));
            }
            catch (Exception e) { listFailed = true; Log.Write("Players: " + (e.InnerException ?? e).Message); }
            return r;
        }
        Seen Read(object session)
        {
            var props = Wait(sessionType.GetMethod("TryGetMediaPropertiesAsync").Invoke(session, null), propsType); if (props == null) return null;
            string title = (string)Get(propsType, props, "Title") ?? "", artist = (string)Get(propsType, props, "Artist") ?? "", id = (string)Get(sessionType, session, "SourceAppUserModelId") ?? "";
            bool playing = Get(infoType, sessionType.GetMethod("GetPlaybackInfo").Invoke(session, null), "PlaybackStatus").ToString() == "Playing";
            var line = sessionType.GetMethod("GetTimelineProperties").Invoke(session, null); double pos = ((TimeSpan)Get(timeType, line, "Position")).TotalSeconds, end = ((TimeSpan)Get(timeType, line, "EndTime")).TotalSeconds;
            var updated = (DateTimeOffset)Get(timeType, line, "LastUpdatedTime"); if (playing && updated.Year > 2000) pos += Math.Max(0, (DateTimeOffset.Now - updated).TotalSeconds); if (end > 0) pos = Math.Min(pos, end);
            return new Seen { Session = session, Props = props, Title = title, Artist = artist, Id = id, Playing = playing, Pos = pos, End = end };
        }
        void Send(string state, string title, string artist, string source, double pos, double end, bool playing, bool song, string app)
        {
            var id = app + "|" + state + "|" + title + "|" + artist + "|" + Math.Round(end) + "|" + (art == "" ? 0 : cover.Hash); double expected = playing ? lastPos + (DateTime.Now - lastAt).TotalSeconds : lastPos;
            if (!again && id == lastSent && Math.Abs(expected - pos) < 2) return; again = false; lastSent = id; lastPos = pos; lastAt = DateTime.Now;
            onState(new Dictionary<string, object> { { "t", "np" }, { "state", state }, { "title", title }, { "artist", artist }, { "source", source }, { "pos", pos }, { "end", end }, { "art", state == "none" ? "" : art }, { "song", song }, { "app", app } });
        }
        void Obey(object session, string what, double value)
        {
            var name = what == "play" ? "TryTogglePlayPauseAsync" : what == "next" ? "TrySkipNextAsync" : what == "prev" ? "TrySkipPreviousAsync" : what == "seek" ? "TryChangePlaybackPositionAsync" : null; if (name == null) return; object[] args = null;
            if (what == "seek") { var line = sessionType.GetMethod("GetTimelineProperties").Invoke(session, null); var end = (TimeSpan)Get(timeType, line, "EndTime"); if (end.Ticks <= 0) return; args = new object[] { (long)(end.Ticks * Math.Max(0, Math.Min(1, value))) }; }
            Wait(sessionType.GetMethod(name).Invoke(session, args), typeof(bool));
        }
        /// <summary>The picture as the player gave it. Empty when there is none, null when it could not be read.</summary>
        byte[] Bytes(object reference)
        {
            if (reference == null) return new byte[0];
            try
            {
                var open = Wait(Win("Windows.Storage.Streams.IRandomAccessStreamReference").GetMethod("OpenReadAsync").Invoke(reference, null), Win("Windows.Storage.Streams.IRandomAccessStreamWithContentType"));
                var read = Type.GetType("System.IO.WindowsRuntimeStreamExtensions" + Dotnet, true).GetMethods().First(m => m.Name == "AsStreamForRead" && m.GetParameters().Length == 1);
                using (var s = (Stream)read.Invoke(null, new[] { open })) using (var copy = new MemoryStream())
                {
                    var part = new byte[32768]; int n; while ((n = s.Read(part, 0, part.Length)) > 0) { copy.Write(part, 0, n); if (copy.Length > 20000000) return new byte[0]; }
                    return copy.ToArray();
                }
            }
            catch (Exception e) { Log.Write("Cover: " + (e.InnerException ?? e).Message); return null; }
        }
        static string Small(byte[] b) { try { using (var s = new MemoryStream(b)) using (var image = Image.FromStream(s)) return Pictures.Url(image, 320, false); } catch (Exception e) { Log.Write("Cover: " + e.Message); return ""; } }
        /// <summary>Turns an app id such as "Spotify.exe" or "SpotifyAB.SpotifyMusic_x!Spotify" into a short name.</summary>
        static string Name(string id)
        {
            if (id.Contains("!")) id = id.Substring(id.LastIndexOf('!') + 1); if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = Path.GetFileNameWithoutExtension(id); if (id.Length == 0 || id.Length > 24 || id.Length >= 12 && id.All(Uri.IsHexDigit)) return "";
            return char.ToUpperInvariant(id[0]) + id.Substring(1);
        }
    }

    /// <summary>Decides if a cover belongs to this song. With two tabs playing, a browser changes the title first and the picture later,
    /// so for a moment the new title comes with the other tab's picture.</summary>
    class Cover
    {
        public long Hash; long ownHash; string owner = ""; DateTime since, next;
        /// <summary>True for the first 10 seconds of a song, when the picture may still change.</summary>
        public bool New { get { return (DateTime.UtcNow - since).TotalSeconds < 10; } }
        public void Start(DateTime now) { Hash = 0; since = next = now; }
        /// <summary>Often at first, then only now and then.</summary>
        public bool Due(DateTime now) { if (now < next) return false; next = now.AddSeconds((now - since).TotalSeconds < 10 ? 0.9 : 15); return true; }
        /// <summary>False means: show no picture for now.</summary>
        public bool Take(byte[] b, string artist, bool browser, DateTime now)
        {
            if (b.Length == 0) { Hash = 0; return false; } long h = Of(b); if (browser && h == ownHash && artist != owner) { Hash = 0; return false; }      // still the other tab's
            if (h == Hash && (now - since).TotalSeconds > 3) { ownHash = h; owner = artist; } Hash = h; return true;
        }
        static long Of(byte[] b) { unchecked { long h = 1469598103934665603; foreach (var x in b) h = (h ^ x) * 1099511628211; return h == 0 ? 1 : h; } }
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

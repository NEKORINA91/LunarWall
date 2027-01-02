// "Listening to" on Discord. Off until you turn it on.
// It talks only to the Discord app on this PC, through the private channel Discord opens for games. Lunar Wall itself never goes online,
// but Discord then shows the song to the people who can see your profile.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace LunarWall
{
    class Discord : IDisposable
    {
        /// <summary>The number Discord gave Lunar Wall. It is public, not a password. If it is ever empty, settings asks for one instead.</summary>
        public const string BuiltIn = "1588770582898540569";
        class Track { public string Title, Artist; public long Start, End; public bool Like(Track o) { return o != null && o.Title == Title && o.Artist == Artist && Math.Abs(o.Start - Start) < 3000 && (o.End == 0) == (End == 0); } }

        readonly Action<string> tell; readonly Func<int, Stream> open; readonly AutoResetEvent wake = new AutoResetEvent(false); readonly object key = new object();
        bool on; volatile bool over; string id = "", state = ""; Track want; DateTime since;      // guarded by key
        Stream pipe; string pipeId = "", badId = ""; Track shown; bool cleared; DateTime sent; int count, fails;       // used only on the thread below
        public Discord(Action<string> onState) : this(onState, Pipe) { }
        public Discord(Action<string> onState, Func<int, Stream> opener) { tell = onState; open = opener; new Thread(Run) { IsBackground = true, Name = "Discord" }.Start(); }
        public static bool Valid(string s) { return s != null && s.Length >= 17 && s.Length <= 20 && s.All(c => c >= '0' && c <= '9'); }

        public void Set(bool use, string app) { lock (key) { on = use; id = app ?? ""; } wake.Set(); }
        /// <summary>Nothing is shown while paused. Anything over 15 minutes is probably a video or a movie, and something without a length is probably a livestream, so those stay private.</summary>
        public void Song(string title, string artist, double pos, double end, bool playing)
        {
            Track t = null; if (playing && title.Trim() != "" && end > 0 && end <= 900) { long now = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds, from = now - (long)(pos * 1000); t = new Track { Title = Fit(title), Artist = artist.Trim() == "" ? "" : Fit(artist), Start = from, End = from + (long)(end * 1000) }; }
            lock (key) { if (t == null ? want == null : want != null && want.Title == t.Title && want.Artist == t.Artist) { want = t; } else { want = t; since = DateTime.UtcNow; } } wake.Set();
        }
        /// <summary>Discord wants 2 to 128 letters.</summary>
        static string Fit(string s) { s = s.Trim(); if (s.Length > 128) { s = s.Substring(0, 127); if (char.IsHighSurrogate(s[126])) s = s.Substring(0, 126); s += "\u2026"; } return s.Length < 2 ? s + "\u2800" : s; }

        void Run()
        {
            int wait = Timeout.Infinite;
            while (!over)
            {
                wake.WaitOne(wait); if (over) break; bool use; string app; Track t; DateTime at; lock (key) { use = on; app = id; t = want; at = since; }
                if (!use) { Close(); badId = ""; State("off"); wait = Timeout.Infinite; continue; } if (!Valid(app)) { Close(); State("noid"); wait = Timeout.Infinite; continue; } if (app == badId) { wait = Timeout.Infinite; continue; }
                try
                {
                    if (pipe != null && pipeId != app) Close(); if (pipe == null) Connect(app); State("on"); var now = DateTime.UtcNow;
                    // Skipping through songs shouldn't flicker on your profile, and Discord allows only a few changes at a time.
                    double soon = Math.Max(t == null ? 0 : 2.5 - (now - at).TotalSeconds, 4 - (now - sent).TotalSeconds); bool same = t == null ? cleared : t.Like(shown);
                    if (same && (now - sent).TotalSeconds < 30) { wait = 30000; continue; }
                    if (soon > 0.01) { wait = (int)(soon * 1000) + 20; continue; }
                    Show(t); shown = t; cleared = t == null; sent = DateTime.UtcNow; fails = 0; wait = 30000;     // the repeat notices when Discord was closed or restarted
                }
                catch (Refused e) { Close(); badId = app; Log.Write("Discord: " + e.Message); State("bad"); wait = Timeout.Infinite; }
                catch (Exception e) { bool was = pipe != null && pipeId != ""; Close(); if (!(e is FileNotFoundException)) Log.Write("Discord: " + e.Message); State("waiting"); wait = was && fails++ == 0 ? 1000 : 15000; }
            }
            Close();
        }
        class Refused : Exception { public Refused(string m) : base(m) { } }
        void State(string s) { if (s == state) return; state = s; tell(s); }
        void Close() { if (pipe != null) try { pipe.Dispose(); } catch { } pipe = null; pipeId = ""; shown = null; cleared = false; sent = DateTime.MinValue; }

        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool WaitNamedPipe(string name, int ms);
        static Stream Pipe(int n)
        {
            var name = "discord-ipc-" + n; if (!WaitNamedPipe(@"\\.\pipe\" + name, 20)) return null; var p = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { p.Connect(300); return p; } catch { p.Dispose(); return null; }
        }
        void Connect(string app)
        {
            for (int i = 0; i < 10 && pipe == null; i++) pipe = open(i); if (pipe == null) throw new FileNotFoundException("Discord isn't open");
            Put(0, new Dictionary<string, object> { { "v", 1 }, { "client_id", app } }); int op; var m = Take(out op); if (op == 2) throw new Refused(Store.Get(m, "message", "refused")); pipeId = app; cleared = true;
        }
        void Show(Track t)
        {
            Dictionary<string, object> a = null;
            if (t != null)
            {
                a = new Dictionary<string, object> { { "type", 2 }, { "status_display_type", 2 }, { "details", t.Title }, { "instance", false } }; if (t.Artist != "") a["state"] = t.Artist;
                var times = new Dictionary<string, object> { { "start", t.Start } }; if (t.End > 0) times["end"] = t.End; a["timestamps"] = times;
            }
            var nonce = "lw" + ++count; Put(1, new Dictionary<string, object> { { "cmd", "SET_ACTIVITY" }, { "args", new Dictionary<string, object> { { "pid", Process.GetCurrentProcess().Id }, { "activity", a } } }, { "nonce", nonce } });
            for (int i = 0; i < 20; i++)
            {
                int op; var m = Take(out op); if (op == 2) throw new IOException("Discord closed the connection: " + Store.Get(m, "message", "")); if (op == 3) { Put(4, m); continue; }
                if (Store.Get(m, "nonce", "") != nonce) continue; if (Store.Get(m, "evt", "") == "ERROR") Log.Write("Discord didn't take the song: " + Store.Json(Store.Child(m, "data"))); return;
            }
        }
        /// <summary>Each message is a kind, a length, then text.</summary>
        void Put(int op, object m) { var text = Encoding.UTF8.GetBytes(Store.Json(m)); var all = BitConverter.GetBytes(op).Concat(BitConverter.GetBytes(text.Length)).Concat(text).ToArray(); var w = pipe.WriteAsync(all, 0, all.Length); if (!w.Wait(4000)) throw new TimeoutException("Discord took too long"); }
        Dictionary<string, object> Take(out int op) { var head = Bytes(8); op = BitConverter.ToInt32(head, 0); int n = BitConverter.ToInt32(head, 4); if (n < 0 || n > 1000000) throw new InvalidDataException("Strange answer"); return n == 0 ? new Dictionary<string, object>() : Store.Parse(Encoding.UTF8.GetString(Bytes(n))) ?? new Dictionary<string, object>(); }
        byte[] Bytes(int n) { var b = new byte[n]; int at = 0; while (at < n) { var r = pipe.ReadAsync(b, at, n - at); if (!r.Wait(6000)) throw new TimeoutException("Discord took too long"); if (r.Result == 0) throw new EndOfStreamException("Discord closed"); at += r.Result; } return b; }
        public void Dispose() { over = true; wake.Set(); }
    }
}

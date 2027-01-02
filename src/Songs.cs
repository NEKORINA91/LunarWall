// The songs you gave a heart, and the ones you keep playing. All of it stays in songs.json on this PC.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LunarWall
{
    static class Songs
    {
        const int Days = 7, Often = 3;   // "obsessed" means played this often within this many days
        static readonly string FilePath = Path.Combine(Store.Dir, "songs.json");
        static List<Dictionary<string, object>> hearts = new List<Dictionary<string, object>>(), plays = new List<Dictionary<string, object>>();
        public static bool Track { get; private set; }
        static string title = "", artist = ""; static bool playing, counted; static double end, pos; static int heard; static DateTime at;

        static List<Dictionary<string, object>> Read(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is IList ? ((IList)o).OfType<Dictionary<string, object>>().Where(x => Text(x, "title") != "" && Text(x, "id") != "").ToList() : new List<Dictionary<string, object>>(); }
        static string Text(Dictionary<string, object> d, string k) { return Store.Get(d, k, ""); }
        static string Short(string s) { s = (s ?? "").Trim(); return s.Length > 200 ? s.Substring(0, 200) : s; }
        public static void Load()
        {
            try { if (!File.Exists(FilePath)) return; var d = Store.Parse(File.ReadAllText(FilePath)); if (d == null) return; Track = Store.Get(d, "track", false); hearts = Read(d, "hearts"); plays = Read(d, "plays"); }
            catch (Exception e) { Log.Write(e); }
        }
        static void Save()
        {
            try { var tmp = FilePath + ".tmp"; File.WriteAllText(tmp, Store.Json(new { track = Track, hearts = hearts, plays = plays })); if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); }
            catch (Exception e) { Log.Write(e); }
        }
        static bool Same(Dictionary<string, object> s, string t, string a) { return string.Equals(Text(s, "title"), t, StringComparison.OrdinalIgnoreCase) && string.Equals(Text(s, "artist"), a, StringComparison.OrdinalIgnoreCase); }
        static bool Loved(string t, string a) { return hearts.Any(h => Same(h, t, a)); }

        /// <summary>Takes in what Windows says is playing, and marks it if it already has a heart.</summary>
        public static void Now(Dictionary<string, object> m)
        {
            string t = Short(Text(m, "title")), a = Short(Text(m, "artist")); double p = Store.Get(m, "pos", 0.0), was = pos + (playing ? (DateTime.UtcNow - at).TotalSeconds : 0);
            if (t != title || a != artist || p + 30 < was) { heard = 0; counted = false; }   // another song, or this one from the start again
            title = t; artist = a; playing = Text(m, "state") == "playing"; end = Store.Get(m, "end", 0.0); pos = p; at = DateTime.UtcNow; m["loved"] = t != "" && Loved(t, a);
        }
        /// <summary>Called once a second. A song counts after 45 seconds, or half of a very short one. Long videos never count.</summary>
        public static bool Tick()
        {
            if (!Track || !playing || counted || title == "" || end > 900) return false; if (++heard < (end > 0 ? Math.Min(45, end / 2) : 45)) return false;
            counted = true; var s = plays.FirstOrDefault(x => Same(x, title, artist)); if (s == null) plays.Add(s = New(title, artist));
            var list = Times(s); list.Add(Day(DateTime.Today)); s["days"] = list; Tidy(); Save(); return true;
        }
        static int Day(DateTime d) { return (int)(d - new DateTime(2020, 1, 1)).TotalDays; }
        static List<int> Times(Dictionary<string, object> s) { object o; int since = Day(DateTime.Today) - Days; return s.TryGetValue("days", out o) && o is IList ? ((IList)o).Cast<object>().Where(x => x is int).Cast<int>().Where(x => x > since).ToList() : new List<int>(); }
        static void Tidy() { plays = plays.Where(s => Times(s).Count > 0).OrderByDescending(s => Times(s).Max()).Take(300).ToList(); foreach (var s in plays) s["days"] = Times(s); }
        static Dictionary<string, object> New(string t, string a) { return new Dictionary<string, object> { { "id", Store.NewId() }, { "title", t }, { "artist", a } }; }

        public static bool IsLoved { get { return title != "" && Loved(title, artist); } }
        public static string Love(bool toggle)
        {
            if (title == "") return "none"; var h = hearts.FirstOrDefault(x => Same(x, title, artist));
            if (h != null) { if (!toggle) return "already"; hearts.Remove(h); Save(); return "removed"; }
            Add(title, artist); return "added";
        }
        static void Add(string t, string a) { hearts.Insert(0, New(t, a)); if (hearts.Count > 500) hearts.RemoveAt(500); Save(); }
        public static string Name { get { return Clean(title); } }
        public static string By { get { return artist.EndsWith(" - Topic") ? artist.Substring(0, artist.Length - 8) : artist; } }

        /// <summary>Everything the pages may ask for. They only ever name a song by its number.</summary>
        public static void Do(string what, string id, bool on)
        {
            var s = hearts.Concat(plays).FirstOrDefault(x => Text(x, "id") == id);
            switch (what)
            {
                case "open": if (s != null) { var words = Text(s, "title") + " " + Text(s, "artist"); if (words.EndsWith(" - Topic")) words = words.Substring(0, words.Length - 8); Process.Start("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(words.Trim())); } return;
                case "remove": hearts.RemoveAll(x => Text(x, "id") == id); break;
                case "forget": plays.RemoveAll(x => Text(x, "id") == id); break;
                case "love": if (s != null && !Loved(Text(s, "title"), Text(s, "artist"))) Add(Text(s, "title"), Text(s, "artist")); break;
                case "track": Track = on; heard = 0; break;
                case "clear": plays.Clear(); heard = 0; break;
                default: return;
            }
            Save();
        }
        static object Row(Dictionary<string, object> s, int count) { var a = Text(s, "artist"); return new { id = Text(s, "id"), name = Clean(Text(s, "title")), artist = a.EndsWith(" - Topic") ? a.Substring(0, a.Length - 8) : a, count = count, loved = Loved(Text(s, "title"), a) }; }
        public static object State
        {
            get
            {
                var hot = plays.Select(s => new { s, d = Times(s) }).Where(x => x.d.Count >= Often).OrderByDescending(x => x.d.Count).ThenByDescending(x => x.d.Max()).Take(8).Select(x => Row(x.s, x.d.Count)).ToArray();
                return new { t = "songs", track = Track, hot = hot, hearts = hearts.Select(h => Row(h, 0)).ToArray() };
            }
        }
        /// <summary>Drops the "(Official Video) [4K]" kind of extras from a title.</summary>
        static string Clean(string t)
        {
            var c = Regex.Replace(t, @"[\(\[\{][^\)\]\}]*\b(official|lyrics?|video|audio|mv|m/v|4k|hd|hq|visuali[sz]er|remaster(ed)?)\b[^\)\]\}]*[\)\]\}]", "", RegexOptions.IgnoreCase);
            c = Regex.Replace(c, @"\s*[\|\-]\s*(official\s+)?(music\s+|lyric\s+|lyrics\s+)?(video|audio|mv|lyrics)\s*$", "", RegexOptions.IgnoreCase); c = Regex.Replace(c, @"\s{2,}", " ").Trim(' ', '-', '|'); return c == "" ? t : c;
        }
    }

    /// <summary>The big number shown on each screen for a few seconds, so you can tell them apart.</summary>
    class NumberCard : Form
    {
        static readonly List<NumberCard> open = new List<NumberCard>(); readonly string text;
        NumberCard(Screen s, int n)
        {
            text = n.ToString(); FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; BackColor = Color.FromArgb(24, 33, 53);
            int z = Math.Max(120, s.Bounds.Height / 5); Bounds = new Rectangle(s.Bounds.Left + z / 4, s.Bounds.Bottom - z - z / 2, z, z);
            var t = new Timer { Interval = 3500 }; t.Tick += delegate { t.Dispose(); open.Remove(this); Close(); Dispose(); }; t.Start();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80 | 0x20; return c; } }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var f = new Font("Segoe UI", Height * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel)) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) using (var p = new Pen(Color.FromArgb(240, 162, 124), Math.Max(3, Height / 40)))
            { e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; e.Graphics.DrawString(text, f, Brushes.White, ClientRectangle, c); e.Graphics.DrawRectangle(p, 1, 1, Width - 3, Height - 3); }
        }
        public static void ShowAll() { if (open.Count > 0) return; foreach (var s in Screen.AllScreens) { var c = new NumberCard(s, Screens.Number(s)); open.Add(c); c.Show(); } }
    }

    /// <summary>Numbers for the screens, and the choices kept for each one.</summary>
    static class Screens
    {
        static int Raw(Screen s) { int n; return int.TryParse(new string(s.DeviceName.Where(char.IsDigit).ToArray()), out n) ? n : 0; }
        public static int Number(Screen s) { return Screen.AllScreens.Count(x => Raw(x) < Raw(s)) + 1; }
        static bool Flag(string key, string k, bool fallback)
        {
            if (!Store.Global.ContainsKey("screens")) return fallback; var all = Store.Child(Store.Global, "screens"); return all.ContainsKey(key) ? Store.Get(Store.Child(all, key), k, fallback) : fallback;
        }
        public static bool On(Screen s) { return !Flag(Wall.KeyOf(s), "off", false); }
        /// <summary>The scenes that take part in changing by themselves.</summary>
        public static List<Dictionary<string, object>> Cycling()
        {
            if (Store.Flag("sameAll", true)) return new List<Dictionary<string, object>> { Store.Child(Store.Child(Store.Config, "scenes"), "all") };
            return Screen.AllScreens.Where(s => On(s) && Flag(Wall.KeyOf(s), "cycle", true)).Select(s => Store.OwnScene(Wall.KeyOf(s))).ToList();
        }
    }
}

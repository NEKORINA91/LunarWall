// The moon button: a small moon that stays on screen. Press it for brightness, volume and quick switches.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace LunarWall
{
    class MoonCard
    {
        public const int Orb = 60, Wide = 306; const float Side = 16, Right = 284, Track = 46;
        public class Row { public string Key, Name; public int Value; public bool Off; }
        public static readonly string[][] Tiles = { new[] { "pin", "Music player", "\uE718" }, new[] { "freeze", "Freeze", "\uE769" }, new[] { "stream", "Stream mode", "\uE714" }, new[] { "next", "Wallpaper", "\uE8B9" }, new[] { "snip", "Screenshot", "\uE8C6" }, new[] { "settings", "Settings", "\uE713" } };
        public List<Row> Rows = new List<Row>(); public HashSet<string> Lit = new HashSet<string>(); public bool Open, Day, Autumn; public string Hover = "", Down = "";
        public Size Area { get { return Open ? new Size(Wide, (int)Top + 2 * 57 + 14) : new Size(Orb, Orb); } }
        float Top { get { return 52 + Rows.Count * 46 + 4; } }
        RectangleF Tile(int i) { return new RectangleF(Side + i % 3 * 91, Top + i / 3 * 57, 84, 50); }
        static RectangleF Line(int i) { return new RectangleF(Track, 52 + i * 46 + 20, Right - Track, 22); }
        public string Hit(float x, float y)
        {
            if (!Open) return new RectangleF(3, 3, 50, 50).Contains(x, y) ? "orb" : ""; if (new RectangleF(262, 12, 26, 26).Contains(x, y)) return "close";
            for (int i = 0; i < Rows.Count; i++) { var l = Line(i); if (l.Contains(x, y)) return "s:" + Rows[i].Key; if (Rows[i].Key == "volume" && new RectangleF(Side - 4, l.Y - 2, 27, 26).Contains(x, y)) return "mute"; }
            for (int i = 0; i < Tiles.Length; i++) if (Tile(i).Contains(x, y)) return Tiles[i][0]; return "";
        }
        public static int Along(float x) { return (int)Math.Round(Math.Max(0, Math.Min(1, (x - Track - 9) / (Right - Track - 18))) * 100); }

        /// <summary>The logo. The app icon and the installer pictures show the same moon.</summary>
        internal static void Moon(Graphics g, RectangleF r, Color edge, float pen)
        {
            using (var b = new SolidBrush(MiniCard.C("#f6f8ff"))) g.FillEllipse(b, r); using (var b = new SolidBrush(MiniCard.C("#c3cff2"))) foreach (var c in new[] { new[] { .2f, .24f, .2f }, new[] { .52f, .48f, .27f }, new[] { .55f, .14f, .14f } }) g.FillEllipse(b, r.X + r.Width * c[0], r.Y + r.Height * c[1], r.Width * c[2], r.Height * c[2]);
            using (var p = new Pen(edge, pen)) g.DrawEllipse(p, r);
        }
        static void Icon(Graphics g, string s, float size, RectangleF r, Color c) { using (var f = new Font("Segoe MDL2 Assets", size, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c)) using (var m = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(s, f, b, r, m); }
        public void Paint(Graphics g, float scale)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.ScaleTransform(scale, scale); Func<string, Color> C = MiniCard.C;
            Color card = Day ? C(Autumn ? "#fffcf5" : "#ffffff") : C("#27316f"), soft = Day ? C(Autumn ? "#ffe6c4" : "#ffe3ed") : C("#1c2459"), text = Day ? C(Autumn ? "#3d241d" : "#2b2454") : C("#f4f7ff"), line = Day ? text : C("#e4ebff"), drop = Day ? text : C("#070b26"), pop = Day ? C(Autumn ? "#ff9d5c" : "#ff9dbf") : C("#a9e4ff"), lav = Day ? C(Autumn ? "#cfc6ff" : "#c3bcff") : C("#b5b3ff"), ink = C("#231f4a"), none = Color.FromArgb(0, card);
            if (!Open) { var o = new RectangleF(4, 4, 48, 48); if (Down != "") o.Offset(2, 3); else using (var b = new SolidBrush(drop)) g.FillEllipse(b, 7, 9, 48, 48); Moon(g, o, ink, 2.5f); return; }
            float h = Area.Height; var face = new RectangleF(2, 2, Wide - 8, h - 9); var low = face; low.Offset(4, 5); using (var s = MiniCard.Round(low, 18)) using (var b = new SolidBrush(drop)) g.FillPath(b, s); using (var s = MiniCard.Round(face, 18)) { using (var b = new SolidBrush(card)) g.FillPath(b, s); using (var p = new Pen(line, 2.5f)) g.DrawPath(p, s); }
            Moon(g, new RectangleF(15, 12, 26, 26), ink, 2); MiniCard.Write(g, "Quick controls", 15, FontStyle.Bold, new RectangleF(48, 13, 200, 24), text, none, StringAlignment.Near);
            if (Hover == "close") using (var b = new SolidBrush(MiniCard.Clear(text, .18))) g.FillEllipse(b, 262, 12, 26, 26); using (var p = new Pen(text, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { g.DrawLine(p, 271, 21, 279, 29); g.DrawLine(p, 271, 29, 279, 21); }
            for (int i = 0; i < Rows.Count; i++)
            {
                var r = Rows[i]; var l = Line(i); bool vol = r.Key == "volume"; float y = l.Y + 11, f = Math.Max(0, r.Value) / 100f, x = l.X + 9 + (l.Width - 18) * f;
                MiniCard.Write(g, r.Name, 12.5f, FontStyle.Bold, new RectangleF(Side - 3, l.Y - 20, 215, 18), text, none, StringAlignment.Near); MiniCard.Write(g, r.Value < 0 ? "…" : r.Off ? "Muted" : r.Value + "%", 12.5f, FontStyle.Regular, new RectangleF(200, l.Y - 20, Right - 197, 18), text, none, StringAlignment.Far);
                var ic = new RectangleF(Side - 4, l.Y - 2, 27, 26); if (vol && Hover == "mute") using (var b = new SolidBrush(MiniCard.Clear(text, .18))) g.FillEllipse(b, ic); Icon(g, vol ? r.Off ? "\uE74F" : "\uE767" : "\uE706", 16, ic, text);
                using (var s = MiniCard.Round(new RectangleF(l.X, y - 6, l.Width, 12), 6)) { using (var b = new SolidBrush(soft)) g.FillPath(b, s); if (r.Value >= 0) { var d = new RectangleF(l.X, y - 6, Math.Max(12, x - l.X), 12); using (var q = MiniCard.Round(d, 6)) using (var b = new SolidBrush(r.Off ? lav : pop)) g.FillPath(b, q); } using (var p = new Pen(line, 2)) g.DrawPath(p, s); }
                if (r.Value < 0) continue; var knob = new RectangleF(x - 9, y - 10, 18, 20); using (var s = MiniCard.Round(knob, 6)) { using (var b = new SolidBrush(Color.White)) g.FillPath(b, s); using (var p = new Pen(ink, 2)) g.DrawPath(p, s); }
            }
            for (int i = 0; i < Tiles.Length; i++)
            {
                var t = Tiles[i]; var r = Tile(i); r.Width -= 3; r.Height -= 4; bool on = Lit.Contains(t[0]), down = Down == t[0] && Hover == t[0]; if (Hover == t[0] && !down) r.Offset(-1, -1); if (!down) { var q = r; q.Offset(2, 3); using (var s = MiniCard.Round(q, 11)) using (var b = new SolidBrush(drop)) g.FillPath(b, s); } else r.Offset(2, 3);
                using (var s = MiniCard.Round(r, 11)) { using (var b = new SolidBrush(on ? pop : soft)) g.FillPath(b, s); using (var p = new Pen(on ? ink : line, 2)) g.DrawPath(p, s); } var c = on ? ink : text;
                Icon(g, t[2], 16, new RectangleF(r.X, r.Y + 4, r.Width, 22), c); MiniCard.Write(g, t[1], 11, FontStyle.Bold, new RectangleF(r.X - 6, r.Y + 26, r.Width + 12, 17), c, none, StringAlignment.Center);
            }
        }
    }

    class Moon : Form
    {
        readonly MoonCard card = new MoonCard(); readonly Action<string> act; readonly Action<Point> moved; readonly Func<List<Lamp>> screens; readonly Func<IEnumerable<string>> lit; readonly Light light; readonly Timer away = new Timer { Interval = 60 };
        Point home, from; Point? grab; bool dragged, over; string slide = "";
        public Moon(Action<string> onAct, Action<Point> onMoved, Func<List<Lamp>> allScreens, Func<IEnumerable<string>> active)
        {
            act = onAct; moved = onMoved; screens = allScreens; lit = active; Text = "Lunar Wall moon"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; TopMost = true; var force = Handle;
            light = new Light(l => { try { BeginInvoke(new Action(delegate { var r = card.Rows.FirstOrDefault(x => x.Key == l.Key); if (r == null || slide == l.Key) return; r.Value = l.Value; r.Name = Label(l); Draw(); })); } catch { } });
            away.Tick += delegate { if (slide == "" && ((Native.GetAsyncKeyState(1) | Native.GetAsyncKeyState(2)) & 0x8000) != 0 && !Bounds.Contains(Cursor.Position)) Fold(); };     // a press anywhere else closes it
        }
        static string Label(Lamp l) { return l.Name + (l.Kind == "soft" ? ", soft" : ""); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x8; return c; } }
        Size Area() { var k = Layer.Scale(this); var a = card.Area; return new Size((int)Math.Ceiling(a.Width * k), (int)Math.Ceiling(a.Height * k)); }
        static Point Inside(Point p, Size z) { var a = Screen.FromRectangle(new Rectangle(p, z)).WorkingArea; return new Point(Math.Max(a.Left, Math.Min(p.X, a.Right - z.Width)), Math.Max(a.Top, Math.Min(p.Y, a.Bottom - z.Height))); }

        public void Set(bool day, bool autumn, Point? at)
        {
            card.Day = day; card.Autumn = autumn; if (grab != null) return; if (card.Open) { Mark(); Draw(); return; } var a = Screen.PrimaryScreen.WorkingArea; var z = Area();
            home = Inside(at ?? new Point(a.Right - z.Width - 8, a.Top + a.Height / 2), z); Location = home; Draw();
        }
        /// <summary>After a screen was added, removed or changed. Soft dimming is put back if Windows dropped it.</summary>
        public void Rescan() { light.Look(screens()); if (card.Open) Unfold(); }
        void Mark() { card.Lit = new HashSet<string>(lit()); }
        public void Toggle() { if (card.Open) Fold(); else Unfold(); }
        void Unfold()
        {
            var all = screens(); card.Rows = all.Select(l => new MoonCard.Row { Key = l.Key, Name = l.Name, Value = -1 }).ToList(); int v = Volume.Level; if (v >= 0) card.Rows.Add(new MoonCard.Row { Key = "volume", Name = "Volume", Value = v, Off = Volume.Muted });
            var small = card.Open ? new Size(0, 0) : Area(); card.Open = true; card.Hover = card.Down = slide = ""; Mark(); var z = Area(); var a = Screen.FromPoint(new Point(home.X + small.Width / 2, home.Y + small.Height / 2)).WorkingArea;
            Location = Inside(new Point(home.X + small.Width / 2 < a.Left + a.Width / 2 ? home.X : home.X + small.Width - z.Width, home.Y + small.Height / 2 < a.Top + a.Height / 2 ? home.Y : home.Y + small.Height - z.Height), z); Draw(); light.Look(all); away.Start();
        }
        void Fold() { if (!card.Open) return; away.Stop(); card.Open = false; card.Hover = card.Down = slide = ""; over = false; Location = home; Draw(); }
        /// <summary>Called once a second, like the pinned player.</summary>
        public void Beat(bool allowed)
        {
            if (!allowed || Coverage.GameOn(Screen.FromControl(this).Bounds)) { if (Visible && grab == null) { Fold(); Hide(); } return; }
            if (!Visible) { Show(); Location = home = Inside(home, Area()); Draw(); } if (card.Open) { var was = string.Join(",", card.Lit); Mark(); if (was != string.Join(",", card.Lit)) Draw(); } Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }

        string Spot(Point p) { var k = Layer.Scale(this); return card.Hit(p.X / k, p.Y / k); }
        void Slide(int v)
        {
            var r = card.Rows.FirstOrDefault(x => x.Key == slide); if (r == null || r.Value < 0) return; v = Math.Max(0, Math.Min(100, v)); if (r.Value == v) return; r.Value = v; if (slide != "volume") light.Set(slide, v); else { Volume.Level = v; if (r.Off) { r.Off = false; Volume.Muted = false; } } Draw();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (grab != null) { var p = Cursor.Position; int x = p.X - grab.Value.X, y = p.Y - grab.Value.Y; if (dragged || Math.Abs(x) + Math.Abs(y) > 5) { dragged = true; Location = new Point(from.X + x, from.Y + y); } return; }
            if (slide != "") { Slide(MoonCard.Along(e.X / Layer.Scale(this))); return; } var h = Spot(e.Location); Cursor = h == "" ? Cursors.Default : Cursors.Hand; if (h == card.Hover && over) return; card.Hover = h; over = true; Draw();
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (grab != null || slide != "") return; over = false; card.Hover = card.Down = ""; Draw(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return; var h = card.Down = card.Hover = Spot(e.Location); if (h == "orb") { grab = Cursor.Position; from = Location; dragged = false; } if (h.StartsWith("s:")) { slide = h.Substring(2); Slide(MoonCard.Along(e.X / Layer.Scale(this))); } Draw();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return; var down = card.Down; card.Down = ""; slide = ""; if (grab != null) { bool click = !dragged; Drop(); if (click) Unfold(); return; }
            Draw(); if (down == "" || down.StartsWith("s:") || down == "orb" || Spot(e.Location) != down) return; if (down == "close") { Fold(); return; }
            if (down == "mute") { var r = card.Rows.First(x => x.Key == "volume"); r.Off = !r.Off; Volume.Muted = r.Off; Draw(); return; }
            if (down == "snip" || down == "settings" || down == "stream") Fold(); act(down); if (card.Open) { Mark(); Draw(); }
        }
        protected override void OnMouseWheel(MouseEventArgs e) { if (!card.Open || slide != "") return; var h = Spot(PointToClient(Cursor.Position)); if (!h.StartsWith("s:")) return; slide = h.Substring(2); var r = card.Rows.First(x => x.Key == slide); Slide(r.Value + Math.Sign(e.Delta) * 5); slide = ""; }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (Capture) return; slide = ""; if (dragged) Drop(); }
        void Drop() { if (grab == null) return; grab = null; card.Down = ""; if (!dragged) return; dragged = false; home = Inside(Location, Area()); Location = home; Draw(); moved(home); }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } if (m.Msg == 0x2E0) { Draw(); return; } base.WndProc(ref m); }
        void Draw() { if (!Visible) return; var k = Layer.Scale(this); Layer.Draw(this, Area(), card.Open || over || grab != null ? 255 : 190, g => card.Paint(g, k)); }
        protected override void Dispose(bool d) { if (d) { away.Dispose(); light.Dispose(); } base.Dispose(d); }
    }
}

// The pinned music player: a small see-through card that stays above other windows.
// Windows draws it directly, without a web page, so it costs almost nothing. It never takes the keyboard away from what you are doing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LunarWall
{
    /// <summary>What the card shows, and how it is painted.</summary>
    class MiniCard
    {
        public const int Width = 356, Height = 101;             // at 100% size, shadow included
        static readonly RectangleF Card = new RectangleF(2, 2, 348, 93), Cover = new RectangleF(13, 13, 71, 71), Line = new RectangleF(97, 50, 240, 12);
        public static readonly Dictionary<string, RectangleF> Spots = new Dictionary<string, RectangleF>
        {
            { "close", new RectangleF(324, 7, 20, 20) }, { "heart", new RectangleF(95, 61, 28, 28) }, { "volume", new RectangleF(127, 61, 28, 28) }, { "prev", new RectangleF(163, 61, 28, 28) }, { "play", new RectangleF(200, 59, 32, 32) }, { "next", new RectangleF(241, 61, 28, 28) }, { "seek", Line }
        };
        public string Title = "", Artist = "", State = "none", Hover = "", Down = ""; public bool Loved, Over, Day, Autumn; public double Pos, End; public int See = 35, Level = -2; public bool Loud;      // Loud: the line is the volume of the music app for now. Level: -2 not read yet, -1 no sound open
        public Image Art; public DateTime At = DateTime.UtcNow;
        public bool None { get { return State != "playing" && State != "paused"; } }
        public double Now { get { var p = Pos + (State == "playing" ? (DateTime.UtcNow - At).TotalSeconds : 0); return End > 0 ? Math.Max(0, Math.Min(End, p)) : 0; } }
        public static string Hit(float x, float y) { foreach (var s in Spots) if (s.Value.Contains(x, y)) return s.Key; return ""; }
        public static float Along(float x) { return Math.Max(0, Math.Min(1, (x - Line.X) / Line.Width)); }

        internal static Color C(string hex) { return ColorTranslator.FromHtml(hex); }
        internal static Color Clear(Color c, double a) { return Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, a))), c); }
        internal static GraphicsPath Round(RectangleF r, float q) { var p = new GraphicsPath(); q *= 2; p.AddArc(r.X, r.Y, q, q, 180, 90); p.AddArc(r.Right - q, r.Y, q, q, 270, 90); p.AddArc(r.Right - q, r.Bottom - q, q, q, 0, 90); p.AddArc(r.X, r.Bottom - q, q, q, 90, 90); p.CloseFigure(); return p; }
        /// <summary>Picks a Windows font that has the letters of this title, so songs in any language show properly.</summary>
        static string Face(string s)
        {
            foreach (var c in s)
            {
                if (c >= 0x0900 && c <= 0x0DFF) return "Nirmala UI";                                                  // Hindi, Tamil, Sinhala and their neighbors
                if (c >= 0x1100 && c <= 0x11FF || c >= 0xAC00 && c <= 0xD7AF) return "Malgun Gothic";                 // Korean
                if (c >= 0x3040 && c <= 0x30FF || c >= 0x4E00 && c <= 0x9FFF) return "Yu Gothic UI";                  // Japanese and Chinese
                if (c >= 0x0E00 && c <= 0x0E7F) return "Leelawadee UI";                                               // Thai
            }
            return "Segoe UI";
        }
        internal static void Write(Graphics g, string s, float size, FontStyle style, RectangleF r, Color c, Color under, StringAlignment side)
        {
            using (var f = new Font(Face(s), size, style, GraphicsUnit.Pixel)) using (var fmt = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center, Alignment = side })
            {
                using (var b = new SolidBrush(under)) foreach (var o in Halo) { var low = r; low.Offset(o); g.DrawString(s, f, b, low, fmt); } using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, fmt);
            }
        }
        static readonly PointF[] Halo = { new PointF(-1, 0), new PointF(1, 0), new PointF(0, -1), new PointF(0, 1.2f), new PointF(0.8f, 0.9f), new PointF(-0.8f, 0.9f) };   // keeps words readable over a bright window
        static string Clock(double s) { var t = TimeSpan.FromSeconds(Math.Floor(Math.Max(0, s))); return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0}:{1:00}", t.Minutes, t.Seconds); }

        public void Paint(Graphics g, float scale)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.ScaleTransform(scale, scale);
            Color card = Day ? C(Autumn ? "#fffcf5" : "#ffffff") : C("#27316f"), text = Day ? C(Autumn ? "#3d241d" : "#2b2454") : C("#f4f7ff"), line = Day ? text : C("#e4ebff"), drop = Day ? text : C("#070b26"), pop = Day ? C(Autumn ? "#ff9d5c" : "#ff9dbf") : C("#a9e4ff"), ink = C("#231f4a");
            double solid = 1 - See / 100.0; if (Over) solid = Math.Max(solid, 0.93);
            using (var shape = Round(Card, 17))
            {
                var low = Card; low.Offset(4, 5); using (var s = Round(low, 17)) using (var b = new SolidBrush(Clear(drop, 0.35 + solid * 0.6))) g.FillPath(b, s);
                g.CompositingMode = CompositingMode.SourceCopy; using (var b = new SolidBrush(Color.Transparent)) g.FillPath(b, shape); g.CompositingMode = CompositingMode.SourceOver;   // no shadow behind the see-through part
                using (var b = new SolidBrush(Clear(card, solid))) g.FillPath(b, shape); using (var p = new Pen(line, 2.5f)) g.DrawPath(p, shape);
            }
            using (var shape = Round(Cover, 10))
            {
                if (Art != null) { float k = Math.Max(Cover.Width / Art.Width, Cover.Height / Art.Height), w = Cover.Width / k, h = Cover.Height / k; g.SetClip(shape); g.DrawImage(Art, Cover, new RectangleF((Art.Width - w) / 2, (Art.Height - h) / 2, w, h), GraphicsUnit.Pixel); g.ResetClip(); }
                else
                {
                    using (var b = new SolidBrush(Day ? C(Autumn ? "#cfc6ff" : "#c3bcff") : C("#b5b3ff"))) g.FillPath(b, shape);   // no cover: a small moon
                    var m = new RectangleF(Cover.X + 18, Cover.Y + 18, 35, 35); using (var moon = new GraphicsPath()) using (var bite = new GraphicsPath()) using (var b = new SolidBrush(C("#f6f8ff"))) { moon.AddEllipse(m); bite.AddEllipse(m.X + 12, m.Y - 5, 31, 31); using (var r = new Region(moon)) { r.Exclude(bite); g.FillRegion(b, r); } }
                }
                using (var p = new Pen(line, 2)) g.DrawPath(p, shape);
            }
            var under = Clear(card, 0.25 + See / 120.0); var name = None ? "Nothing playing" : Title == "" ? "Unknown title" : Title; var by = None ? "Play something to begin" : Artist;
            Write(g, name, 15, FontStyle.Bold, new RectangleF(94, 9, Over ? 228 : 248, 22), text, under, StringAlignment.Near); Write(g, by, 12, FontStyle.Regular, new RectangleF(94, 29, 248, 18), Clear(text, 0.88), under, StringAlignment.Near);
            bool timed = !None && End > 0 && !Loud; float done = timed ? (float)(Now / End) : 0; var bar = new RectangleF(Line.X, Line.Y + 2.5f, Line.Width, 6);
            if (Loud) Volume(g, text, line, ink, under); else using (var all = Round(bar, 3)) using (var b = new SolidBrush(Clear(text, 0.25))) g.FillPath(b, all);
            if (timed) { var d = bar; d.Width = Math.Max(6, bar.Width * done); using (var s = Round(d, 3)) using (var b = new SolidBrush(pop)) g.FillPath(b, s); using (var b = new SolidBrush(Color.White)) using (var p = new Pen(ink, 1.6f)) { float x = bar.X + 5 + (bar.Width - 10) * done; g.FillEllipse(b, x - 5, bar.Y - 2, 10, 10); g.DrawEllipse(p, x - 5, bar.Y - 2, 10, 10); } Write(g, Clock(Now) + " / " + Clock(End), 11, FontStyle.Regular, new RectangleF(270, 66, 71, 18), Clear(text, 0.9), under, StringAlignment.Far); }
            foreach (var s in Spots) if (s.Key != "seek" && (s.Key != "close" || Over)) Button(g, s.Key, s.Value, text, pop, ink, drop);
        }
        void Volume(Graphics g, Color text, Color line, Color ink, Color under)
        {
            var r = new RectangleF(Line.X, Line.Y + 1, Line.Width, 10); float x = r.X + 7 + (r.Width - 14) * Math.Max(0, Level) / 100f; var lav = C(Day ? Autumn ? "#cfc6ff" : "#c3bcff" : "#b5b3ff");
            using (var s = Round(r, 5)) { using (var b = new SolidBrush(Clear(text, 0.2))) g.FillPath(b, s); if (Level >= 0) using (var q = Round(new RectangleF(r.X, r.Y, Math.Max(10, x - r.X), r.Height), 5)) using (var b = new SolidBrush(lav)) g.FillPath(b, q); using (var p = new Pen(line, 1.8f)) g.DrawPath(p, s); }
            if (Level >= 0) using (var s = Round(new RectangleF(x - 7, r.Y - 3, 14, 16), 5)) { using (var b = new SolidBrush(Color.White)) g.FillPath(b, s); using (var p = new Pen(ink, 1.8f)) g.DrawPath(p, s); }
            Write(g, Level >= 0 ? Level + "%" : Level == -1 ? "No sound" : "\u2026", 11, FontStyle.Regular, new RectangleF(270, 66, 71, 18), Clear(text, 0.9), under, StringAlignment.Far);
        }
        void Button(Graphics g, string what, RectangleF r, Color text, Color pop, Color ink, Color drop)
        {
            bool main = what == "play", over = Hover == what && !None || Hover == what && what == "close", down = over && Down == what; if (down) r.Offset(1, 1);
            if (main) { var low = r; low.Offset(1.5f, 2); if (!down) using (var b = new SolidBrush(drop)) g.FillEllipse(b, low); using (var b = new SolidBrush(pop)) g.FillEllipse(b, r); using (var p = new Pen(ink, 2)) g.DrawEllipse(p, r); }
            else if (what == "volume" && Loud) { using (var b = new SolidBrush(C(Day ? Autumn ? "#cfc6ff" : "#c3bcff" : "#b5b3ff"))) g.FillEllipse(b, r); using (var p = new Pen(ink, 1.8f)) g.DrawEllipse(p, r); }
            else if (over) using (var b = new SolidBrush(Clear(text, 0.18))) g.FillEllipse(b, r);
            float x = r.X + r.Width / 2, y = r.Y + r.Height / 2; var c = main || what == "volume" && Loud ? ink : None && what != "close" ? Clear(text, 0.45) : text;
            using (var b = new SolidBrush(c)) using (var p = new Pen(c, 2) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                switch (what)
                {
                    case "play":
                        if (State == "playing") { g.FillRectangle(b, x - 5.5f, y - 6, 4, 12); g.FillRectangle(b, x + 1.5f, y - 6, 4, 12); }
                        else Solid(g, b, p, new PointF(x - 3.5f, y - 5.5f), new PointF(x + 5.5f, y), new PointF(x - 3.5f, y + 5.5f)); break;
                    case "next": case "prev": float d = what == "next" ? 1 : -1; Solid(g, b, p, new PointF(x - 5 * d, y - 5), new PointF(x + 3 * d, y), new PointF(x - 5 * d, y + 5)); g.DrawLine(p, x + 6 * d, y - 5, x + 6 * d, y + 5); break;
                    case "volume":
                        Solid(g, b, p, new PointF(x - 7, y - 2.2f), new PointF(x - 4.2f, y - 2.2f), new PointF(x - 0.8f, y - 5.2f), new PointF(x - 0.8f, y + 5.2f), new PointF(x - 4.2f, y + 2.2f), new PointF(x - 7, y + 2.2f));
                        if (Loud && Level == 0) { g.DrawLine(p, x + 3, y - 2.5f, x + 8, y + 2.5f); g.DrawLine(p, x + 3, y + 2.5f, x + 8, y - 2.5f); } else { g.DrawArc(p, x - 1, y - 3.5f, 6, 7, -55, 110); g.DrawArc(p, x - 1.5f, y - 6.5f, 10.5f, 13, -52, 104); } break;
                    case "close": g.DrawLine(p, x - 4, y - 4, x + 4, y + 4); g.DrawLine(p, x - 4, y + 4, x + 4, y - 4); break;
                    case "heart":
                        using (var h = new GraphicsPath())
                        {
                            h.AddBezier(x, y + 7, x - 13, y - 1, x - 7, y - 10, x, y - 3.5f); h.AddBezier(x, y - 3.5f, x + 7, y - 10, x + 13, y - 1, x, y + 7); h.CloseFigure();
                            if (Loved) using (var f = new SolidBrush(C("#ff6f91"))) g.FillPath(f, h); using (var o = new Pen(Loved ? ink : c, 1.8f) { LineJoin = LineJoin.Round }) g.DrawPath(o, h);
                        }
                        break;
                }
        }
        static void Solid(Graphics g, Brush b, Pen p, params PointF[] at) { g.FillPolygon(b, at); g.DrawPolygon(p, at); }
    }

    /// <summary>The window around the card. It hides itself over full-screen games and while stream mode hides widgets.</summary>
    class Mini : Form
    {
        readonly MiniCard card = new MiniCard(); readonly Action<string, double> act; readonly Action<Point> moved; string art = ""; double size = 1; Point? grab; Point from; bool dragged, sliding; readonly AppVolume sound; string app = ""; int away; DateTime slid;
        public Mini(Action<string, double> onAct, Action<Point> onMoved)
        {
            act = onAct; moved = onMoved; Text = "Lunar Wall player"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; TopMost = true;
            sound = new AppVolume((id, v) => { try { BeginInvoke(new Action(delegate { if (!card.Loud || id != app || v >= 0 && (sliding || (DateTime.UtcNow - slid).TotalSeconds < 0.7) || v == card.Level) return; card.Level = v; Draw(); })); } catch { } });
        }
        // ---- the volume of the app that plays the music ----
        void Open(bool on) { if (on == card.Loud || on && card.None) return; card.Loud = on; card.Level = -2; sliding = false; away = 0; if (on) sound.Look(app); Draw(); }
        void Slide(int v) { v = Math.Max(0, Math.Min(100, v)); slid = DateTime.UtcNow; if (card.Level < 0 || v == card.Level) return; card.Level = v; sound.Set(app, v); Draw(); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (grab != null || sliding || !card.Loud && Spot(PointToClient(Cursor.Position)) != "volume") return; if (!card.Loud) Open(true); else Slide(card.Level + Math.Sign(e.Delta) * 5);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x8; return c; } }

        float Factor { get { return (float)(Layer.Scale(this) * size); } }
        /// <summary>Takes the choices from settings. Without a remembered place it starts in the corner above the clock.</summary>
        public void Set(int percent, int see, bool day, bool autumn, Point? at)
        {
            size = Math.Max(70, Math.Min(180, percent)) / 100.0; card.See = Math.Max(0, Math.Min(75, see)); card.Day = day; card.Autumn = autumn; if (grab != null) return; var want = Area(); Size = want;
            if (at != null) Location = at.Value; else { var a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Right - want.Width - 16, a.Bottom - want.Height - 16); }
            Keep(); Draw();
        }
        Size Area() { var k = Factor; return new Size((int)Math.Ceiling(MiniCard.Width * k), (int)Math.Ceiling(MiniCard.Height * k)); }
        /// <summary>Never leaves the card lost outside the screens, such as after unplugging one.</summary>
        void Keep()
        {
            var z = Area(); var a = Screen.FromRectangle(new Rectangle(Location, z)).WorkingArea; var p = new Point(Math.Max(a.Left, Math.Min(Left, a.Right - z.Width)), Math.Max(a.Top, Math.Min(Top, a.Bottom - z.Height))); if (p != Location) Location = p;
        }
        public void Song(Dictionary<string, object> m, string title, string artist)
        {
            card.State = Store.Get(m, "state", "none"); card.Title = title; card.Artist = artist; card.Pos = Store.Get(m, "pos", 0.0); card.End = Store.Get(m, "end", 0.0); card.Loved = Store.Get(m, "loved", false); card.At = DateTime.UtcNow;
            var id = Store.Get(m, "app", ""); if (id != app) { app = id; sliding = false; if (card.Loud) { card.Level = -2; sound.Look(app); } } if (card.None) Open(false);
            var a = Store.Get(m, "art", ""); if (a != art) { art = a; if (card.Art != null) card.Art.Dispose(); card.Art = Picture(a); } Draw();
        }
        public void Loved(bool on) { if (card.Loved == on) return; card.Loved = on; Draw(); }
        static Image Picture(string url)
        {
            int at = url.IndexOf("base64,"); if (at < 0) return null;
            try { using (var s = new MemoryStream(Convert.FromBase64String(url.Substring(at + 7)))) using (var i = Image.FromStream(s)) return new Bitmap(i); } catch (Exception e) { Log.Write("Cover: " + e.Message); return null; }
        }
        /// <summary>Called once a second: shows or hides the card, moves the time along and stays above newer windows.</summary>
        public void Beat(bool allowed)
        {
            bool show = allowed && !Coverage.GameOn(Screen.FromControl(this).Bounds);
            if (!show) { if (Visible && grab == null) { Open(false); card.Over = false; card.Hover = ""; Hide(); } return; }
            if (!Visible) { Show(); Keep(); Draw(); } else if (card.State == "playing" && card.End > 0) Draw();
            if (card.Loud) { away = card.Over ? 0 : away + 1; if (away > 3) Open(false); else if (!sliding) sound.Look(app); }      // the slider puts itself away, and follows Windows while it is open
            Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (grab != null) { var p = Cursor.Position; var to = new Point(from.X + p.X - grab.Value.X, from.Y + p.Y - grab.Value.Y); if (dragged || Math.Abs(p.X - grab.Value.X) + Math.Abs(p.Y - grab.Value.Y) > 4) { dragged = true; Location = to; } return; }
            if (sliding) { Slide(Percent(e.X)); return; }
            var h = Spot(e.Location); Cursor = h == "" ? Cursors.SizeAll : Cursors.Hand; if (h == card.Hover && card.Over) return; card.Hover = h; card.Over = true; Draw();
        }
        int Percent(int x) { return (int)Math.Round(MiniCard.Along(x / Factor) * 100); }
        string Spot(Point p) { var k = Factor; return MiniCard.Hit(p.X / k, p.Y / k); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (grab != null || sliding) return; card.Over = false; card.Hover = card.Down = ""; Draw(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return; card.Down = card.Hover = Spot(e.Location); if (card.Down == "seek" && card.Loud) { sliding = card.Level >= 0; if (sliding) Slide(Percent(e.X)); return; } if (card.Down == "") { grab = Cursor.Position; from = Location; dragged = false; } else Draw();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return; var down = card.Down; card.Down = ""; if (grab != null) { Drop(); return; } if (sliding || down == "seek" && card.Loud) { sliding = false; return; }
            Draw(); if (down == "" || Spot(e.Location) != down) return; if (down == "volume") { Open(!card.Loud); return; } act(down, down == "seek" ? MiniCard.Along(e.X / Factor) : 0);
        }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (Capture) return; sliding = false; Drop(); }
        void Drop() { if (grab == null) return; grab = null; if (!dragged) return; dragged = false; Keep(); Draw(); moved(Location); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }                              // a click must not take the keyboard from your game chat or editor
            if (m.Msg == 0x2E0) { if (grab == null) Keep(); Draw(); return; }                     // moved to a screen with another zoom level
            base.WndProc(ref m);
        }

        void Draw() { if (!Visible) return; var k = Factor; Layer.Draw(this, Area(), 255, g => card.Paint(g, k)); }
        protected override void Dispose(bool d) { if (d) sound.Dispose(); if (d && card.Art != null) card.Art.Dispose(); card.Art = null; base.Dispose(d); }
    }

    /// <summary>Paints a see-through window straight onto the screen.</summary>
    static class Layer
    {
        /// <summary>1 on a normal screen, 1.25 on one zoomed to 125%, and so on.</summary>
        public static float Scale(Form f) { uint d = 96; try { d = GetDpiForWindow(f.Handle); } catch { } return (d == 0 ? 96 : d) / 96f; }
        public static void Draw(Form f, Size z, int strength, Action<Graphics> paint)
        {
            if (!f.IsHandleCreated) return; IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                using (var b = new Bitmap(z.Width, z.Height, PixelFormat.Format32bppArgb)) { using (var g = Graphics.FromImage(b)) paint(g); bmp = b.GetHbitmap(Color.FromArgb(0)); }
                old = SelectObject(dc, bmp); var at = new Native.POINT { X = f.Left, Y = f.Top }; var zero = new Native.POINT(); var s = new Native.POINT { X = z.Width, Y = z.Height }; var mix = new Blend { Alpha = (byte)strength, Format = 1 };
                if (!UpdateLayeredWindow(f.Handle, screen, ref at, ref s, dc, ref zero, 0, ref mix, 2)) Log.Write("Layer: " + Marshal.GetLastWin32Error());
            }
            catch (Exception e) { Log.Write(e); }
            finally { if (old != IntPtr.Zero) SelectObject(dc, old); if (bmp != IntPtr.Zero) DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen); }
        }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref Native.POINT at, ref Native.POINT size, IntPtr dc, ref Native.POINT from, int key, ref Blend blend, int flags);
        [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
    }
}

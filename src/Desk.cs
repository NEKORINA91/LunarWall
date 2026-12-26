// The to-do list, focus timer, shortcuts and performance meter.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LunarWall
{
    static class Todo
    {
        public static List<Dictionary<string, object>> List { get { return Store.Items("todo"); } }
        public static void Add(string text) { text = text.Trim(); if (text == "") return; var l = List; if (l.Count >= 50) return; l.Add(new Dictionary<string, object> { { "id", Store.NewId() }, { "text", text.Length > 120 ? text.Substring(0, 120) : text }, { "done", false } }); Store.Config["todo"] = l; }
        public static void Toggle(string id) { var t = List.FirstOrDefault(x => Store.Get(x, "id", "") == id); if (t != null) t["done"] = !Store.Get(t, "done", false); }
        public static void Clear() { Store.Config["todo"] = List.Where(x => !Store.Get(x, "done", false)).ToList(); }
        /// <summary>The wallpaper can't take typing, so this small box does.</summary>
        public static string Ask(Point at)
        {
            using (var f = new Form { Text = "New task", FormBorderStyle = FormBorderStyle.FixedToolWindow, StartPosition = FormStartPosition.Manual, TopMost = true, ShowInTaskbar = false, BackColor = Color.FromArgb(24, 33, 53), ForeColor = Color.White, Font = new Font("Segoe UI", 11), AutoScaleMode = AutoScaleMode.Dpi })
            {
                var box = new TextBox { MaxLength = 120, BackColor = Color.FromArgb(34, 46, 72), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Left = 12, Top = 12, Width = 300 };
                var add = new Button { Text = "Add", DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, Left = 320, Top = 11, Width = 64, Height = box.Height + 2 };
                f.Controls.Add(box); f.Controls.Add(add); f.AcceptButton = add; f.ClientSize = new Size(396, box.Height + 26); f.KeyPreview = true; f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
                var a = Screen.FromPoint(at).WorkingArea; f.Location = new Point(Math.Max(a.Left, Math.Min(at.X - 60, a.Right - f.Width)), Math.Max(a.Top, Math.Min(at.Y - 20, a.Bottom - f.Height))); f.Shown += delegate { f.Activate(); box.Focus(); };
                return f.ShowDialog() == DialogResult.OK ? box.Text : "";
            }
        }
    }

    /// <summary>Focus and break sessions. It runs here, not in the page, so it stays right while the wallpaper sleeps.</summary>
    class Focus
    {
        public string Phase = "focus"; public bool On; public int Round = 1; DateTime ends; double left = -1; readonly Action<string, string> tell;
        public Focus(Action<string, string> notify) { tell = notify; }
        static int Setting(string k, int fallback) { return Math.Max(1, Math.Min(180, Store.Get(Store.Child(Store.Config, "focus"), k, fallback))); }
        double Total { get { return 60.0 * (Phase == "focus" ? Setting("work", 25) : Phase == "long" ? Setting("long", 15) : Setting("rest", 5)); } }
        double Left { get { return On ? Math.Max(0, (ends - DateTime.UtcNow).TotalSeconds) : left < 0 ? Total : left; } }
        public object State { get { return new { t = "focus", phase = Phase, on = On, left = Left, total = Math.Max(Total, Left), round = Round, rounds = Setting("rounds", 4) }; } }
        public void Toggle() { if (On) { left = Left; On = false; } else { ends = DateTime.UtcNow.AddSeconds(Left); On = true; } }
        public void Reset() { On = false; left = -1; Phase = "focus"; Round = 1; }
        public void Skip() { Move(); }
        void Move()
        {
            bool go = On; int rounds = Setting("rounds", 4);
            if (Phase == "focus") Phase = Round >= rounds ? "long" : "rest"; else { Round = Phase == "long" ? 1 : Round + 1; Phase = "focus"; }
            On = false; left = -1; if (go && Store.Get(Store.Child(Store.Config, "focus"), "auto", true)) Toggle();
        }
        /// <summary>True when a session just ended.</summary>
        public bool Tick()
        {
            if (!On || DateTime.UtcNow < ends) return false; bool late = (DateTime.UtcNow - ends).TotalMinutes > 2; if (late) { Reset(); return true; }   // the PC was asleep: don't pile up sessions
            Move(); if (Phase == "focus") tell("Break's over", "Back to it: round " + Round + "."); else tell("Nice work!", Phase == "long" ? "Take a long break, you earned it." : "Time for a short break."); return true;
        }
    }

    /// <summary>Shortcuts. Only files picked in Windows' own file window can ever be opened: pages never supply a location.</summary>
    static class Shortcuts
    {
        public static List<Dictionary<string, object>> List { get { return Store.Items("apps"); } }
        public static object ForPage { get { return List.Select(a => new { id = Store.Get(a, "id", ""), name = Store.Get(a, "name", ""), icon = Store.Get(a, "icon", "") }).ToArray(); } }
        public static void Add(string file)
        {
            var l = List; if (l.Count >= 24) return; var name = Path.GetFileNameWithoutExtension(file); if (name.EndsWith(" - Shortcut")) name = name.Substring(0, name.Length - 11);
            l.Add(new Dictionary<string, object> { { "id", Store.NewId() }, { "name", name.Length > 24 ? name.Substring(0, 24) : name }, { "path", file }, { "icon", Icon(file) } }); Store.Config["apps"] = l;
        }
        public static void SetIcon(string id, string png) { var a = List.FirstOrDefault(x => Store.Get(x, "id", "") == id); if (a == null) return; using (var i = Image.FromFile(png)) a["icon"] = Pictures.Url(i, 128, true); }
        /// <summary>Settings may rename, sort or remove shortcuts, but the location and icon always stay the ones we stored.</summary>
        public static void Guard(List<Dictionary<string, object>> trusted)
        {
            var ok = new List<Dictionary<string, object>>();
            foreach (var a in List) { var t = trusted.FirstOrDefault(x => Store.Get(x, "id", "") == Store.Get(a, "id", "?")); if (t == null) continue; a["path"] = Store.Get(t, "path", ""); a["icon"] = Store.Get(t, "icon", ""); ok.Add(a); }
            Store.Config["apps"] = ok;
        }
        static DateTime last;
        public static void Open(string id)
        {
            var a = List.FirstOrDefault(x => Store.Get(x, "id", "") == id); if (a == null || (DateTime.Now - last).TotalSeconds < 1) return; last = DateTime.Now; var file = Store.Get(a, "path", "");
            if (!Store.IsLocal(file) || !File.Exists(file)) { MessageBox.Show("Can't find \"" + Store.Get(a, "name", "") + "\". It may have been moved or uninstalled.\n\nYou can add it again in Lunar Wall's settings.", "Lunar Wall"); return; }
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(file) });
        }
        static string Icon(string file)
        {
            IntPtr bmp = IntPtr.Zero, dc = IntPtr.Zero;
            try
            {
                var iid = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f; SHCreateItemFromParsingName(file, IntPtr.Zero, ref iid, out f); int hr = f.GetImage(new SIZE { cx = 96, cy = 96 }, 4, out bmp); Marshal.ReleaseComObject(f); if (hr < 0) Marshal.ThrowExceptionForHR(hr);
                var h = new BITMAPINFOHEADER { biSize = 40 }; dc = GetDC(IntPtr.Zero); GetDIBits(dc, bmp, 0, 0, null, ref h, 0); int w = h.biWidth, n = Math.Abs(h.biHeight); if (w < 1 || n < 1 || w > 512 || n > 512) throw new InvalidDataException("icon size");
                var bits = new byte[w * n * 4]; h = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -n, biPlanes = 1, biBitCount = 32 }; if (GetDIBits(dc, bmp, 0, (uint)n, bits, ref h, 0) == 0) throw new InvalidDataException("icon bits");
                bool seeThrough = false; for (int i = 3; i < bits.Length; i += 4) if (bits[i] != 0) { seeThrough = true; break; } if (!seeThrough) for (int i = 3; i < bits.Length; i += 4) bits[i] = 255;
                var pin = GCHandle.Alloc(bits, GCHandleType.Pinned); try { using (var b = new Bitmap(w, n, w * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject())) return Pictures.Url(b, 96, true); } finally { pin.Free(); }
            }
            catch (Exception e) { Log.Write("Icon: " + e.Message); try { using (var i = System.Drawing.Icon.ExtractAssociatedIcon(file)) using (var b = i.ToBitmap()) return Pictures.Url(b, 96, true); } catch { return ""; } }
            finally { if (dc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, dc); if (bmp != IntPtr.Zero) DeleteObject(bmp); }
        }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPels, biYPels, biClrUsed, biClrImportant; long spare0, spare1; }
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }
        [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory f);
        [DllImport("gdi32")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint first, uint lines, byte[] bits, ref BITMAPINFOHEADER h, uint use);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32")] static extern IntPtr GetDC(IntPtr w);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
    }

    /// <summary>How much processor, memory and graphics Lunar Wall itself uses, counted the way Task Manager does.</summary>
    class Meter
    {
        readonly Dictionary<int, TimeSpan> before = new Dictionary<int, TimeSpan>(); DateTime at; Dictionary<string, CounterSample> gpuBefore; bool noGpu;
        public double Cpu, Memory, Gpu = -1; public bool Ready;
        /// <summary>The first call only starts the count. Every later one covers the time since the call before it.</summary>
        public void Sample(int[] ids)
        {
            var now = DateTime.UtcNow; double used = 0, memory = 0; var seen = new HashSet<int>();
            foreach (var id in ids) try { using (var p = Process.GetProcessById(id)) { var t = p.TotalProcessorTime; TimeSpan b; if (before.TryGetValue(id, out b)) used += (t - b).TotalSeconds; before[id] = t; seen.Add(id); memory += p.PrivateMemorySize64; } } catch { }
            foreach (var gone in before.Keys.Where(k => !seen.Contains(k)).ToArray()) before.Remove(gone);
            double seconds = (now - at).TotalSeconds; if (at != default(DateTime) && seconds > 0) { Cpu = Math.Max(0, Math.Min(100, used / seconds / Environment.ProcessorCount * 100)); Ready = true; } at = now; Memory = memory / 1048576;
            Graphics(ids);
        }
        void Graphics(int[] ids)
        {
            if (noGpu) return;
            try
            {
                var tags = ids.Select(i => "pid_" + i + "_").ToArray(); var now = new Dictionary<string, CounterSample>(); var sums = new Dictionary<string, double>();
                var all = new PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"]; if (all == null) { noGpu = true; return; }
                foreach (InstanceData d in all.Values)
                {
                    var name = d.InstanceName; if (!tags.Any(t => name.StartsWith(t, StringComparison.OrdinalIgnoreCase))) continue; now[name] = d.Sample; CounterSample b; if (gpuBefore == null || !gpuBefore.TryGetValue(name, out b)) continue;
                    var kind = name.Substring(name.IndexOf("luid", StringComparison.OrdinalIgnoreCase)); double s; sums.TryGetValue(kind, out s); sums[kind] = s + CounterSample.Calculate(b, d.Sample);
                }
                if (gpuBefore != null) Gpu = Math.Min(100, sums.Count == 0 ? 0 : sums.Values.Max()); gpuBefore = now;
            }
            catch (Exception e) { noGpu = true; Gpu = -1; Log.Write("Graphics meter: " + e.Message); }
        }
    }
}

// Brightness for every screen, and the PC's volume, for the moon button.
// A laptop's own screen is changed through Windows, and a monitor through the cable, the same as its own buttons would.
// Some monitors and adapters don't pass that on. Those get "soft" dimming: the picture itself is made darker.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LunarWall
{
    class Lamp { public string Key, Device, Name, Kind = ""; public Point Middle; public bool Soft; public int Value = -1; }

    /// <summary>Monitors can take a moment to answer, so all of this happens on its own thread.</summary>
    class Light : IDisposable
    {
        readonly object key = new object(); readonly AutoResetEvent wake = new AutoResetEvent(false); readonly Action<Lamp> tell; volatile bool over; bool look; List<Lamp> lamps = new List<Lamp>(); readonly Dictionary<string, int> orders = new Dictionary<string, int>();
        readonly Dictionary<string, ushort[]> normal = new Dictionary<string, ushort[]>(); readonly Dictionary<string, int> dimmed = new Dictionary<string, int>();
        public Light(Action<Lamp> onRead) { tell = onRead; var t = new Thread(Run) { IsBackground = true, Name = "Brightness" }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
        /// <summary>Reads what every screen is set to now.</summary>
        public void Look(List<Lamp> screens) { lock (key) { lamps = screens; look = true; } wake.Set(); }
        /// <summary>While a slider moves, only its newest place matters.</summary>
        public void Set(string screen, int value) { lock (key) orders[screen] = Math.Max(0, Math.Min(100, value)); wake.Set(); }

        void Run()
        {
            while (true)
            {
                wake.WaitOne(); if (over) return; List<Lamp> all; bool read; lock (key) { all = lamps; read = look; look = false; }
                if (read) { var panels = Panels(); foreach (var l in all) { try { Read(l, panels); } catch (Exception e) { Log.Write("Brightness: " + e.Message); l.Kind = "soft"; l.Value = 100; } if (over) return; tell(l); } }
                while (!over)
                {
                    KeyValuePair<string, int> o; lock (key) { if (orders.Count == 0) break; o = orders.First(); orders.Remove(o.Key); } var l = all.FirstOrDefault(x => x.Key == o.Key); if (l == null || l.Kind == "") continue;
                    try { Write(l, o.Value); l.Value = o.Value; } catch (Exception e) { Log.Write("Brightness: " + e.Message); }
                    Thread.Sleep(l.Kind == "monitor" ? 60 : 15);      // monitors get confused when asked too fast
                }
            }
        }
        void Read(Lamp l, Dictionary<string, int> panels)
        {
            var id = Id(l.Device); var p = panels.Keys.FirstOrDefault(k => id != "" && k.StartsWith(id, StringComparison.OrdinalIgnoreCase));
            if (p != null) { l.Kind = "panel"; l.Device = p; l.Value = panels[p]; return; }
            int v = l.Soft ? -1 : Monitor(l.Middle, -1); if (v < 0 && !l.Soft) { Thread.Sleep(120); v = Monitor(l.Middle, -1); }
            if (v >= 0) { if (dimmed.ContainsKey(l.Key)) { Dim(l, 100); dimmed.Remove(l.Key); } l.Kind = "monitor"; l.Value = v; return; }
            l.Kind = "soft"; int was; l.Value = dimmed.TryGetValue(l.Key, out was) ? was : 100; if (l.Value < 100) Dim(l, l.Value);   // Windows forgets it after a screen change
        }
        void Write(Lamp l, int v)
        {
            if (l.Kind == "panel") SetPanel(l.Device, v); else if (l.Kind == "monitor") { if (Monitor(l.Middle, v) < 0) throw new InvalidOperationException(l.Name + " didn't answer"); } else { Dim(l, v); dimmed[l.Key] = v; }
        }

        // ---- the laptop's own screen ----
        static Dictionary<string, int> Panels()
        {
            var r = new Dictionary<string, int>();
            try { using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active = TRUE")) using (var all = s.Get()) foreach (ManagementObject o in all) using (o) r[(string)o["InstanceName"]] = Convert.ToInt32(o["CurrentBrightness"]); }
            catch (ManagementException) { }      // no such screen on this PC
            catch (Exception e) { Log.Write("Brightness: " + e.Message); }
            return r;
        }
        static void SetPanel(string name, int v)
        {
            using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = TRUE")) using (var all = s.Get()) foreach (ManagementObject o in all) using (o) if ((string)o["InstanceName"] == name) { o.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)v }); return; }
        }
        /// <summary>Turns \\?\DISPLAY#ABC123#4-5-6#{...} into DISPLAY\ABC123\4-5-6, the way the brightness list writes it.</summary>
        public static string Plain(string id) { if (!id.StartsWith(@"\\?\")) return ""; id = id.Substring(4); int end = id.LastIndexOf("#{"); return (end > 0 ? id.Substring(0, end) : id).Replace('#', '\\'); }
        static string Id(string device) { var d = new DISPLAY_DEVICE(); d.cb = Marshal.SizeOf(d); return EnumDisplayDevices(device, 0, ref d, 1) ? Plain(d.DeviceID ?? "") : ""; }

        // ---- monitors on a cable ----
        /// <summary>Reads the brightness, or sets it when v is 0 or more. Returns -1 if the monitor doesn't answer.</summary>
        static int Monitor(Point at, int v)
        {
            var h = MonitorFromPoint(new Native.POINT { X = at.X, Y = at.Y }, 2); uint n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(h, out n) || n == 0 || n > 16) return -1; var all = new PHYSICAL_MONITOR[n]; if (!GetPhysicalMonitorsFromHMONITOR(h, n, all)) return -1; int r = -1;
            try { foreach (var m in all) { uint lo, now, hi; if (!GetMonitorBrightness(m.Handle, out lo, out now, out hi) || hi <= lo || now > hi) continue; if (v < 0) { r = (int)Math.Round((now - (double)lo) / (hi - lo) * 100); break; } if (SetMonitorBrightness(m.Handle, (uint)Math.Round(lo + (hi - lo) * v / 100.0))) r = v; } }
            finally { DestroyPhysicalMonitors(n, all); }
            return r;
        }

        // ---- soft dimming ----
        /// <summary>100 is the normal picture and 0 is half as bright, the darkest Windows allows.</summary>
        public static ushort[] Darker(ushort[] from, int v) { double k = 0.5 + Math.Max(0, Math.Min(100, v)) / 200.0; return from.Select(x => (ushort)Math.Round(x * k)).ToArray(); }
        public static ushort[] Plain() { var r = new ushort[768]; for (int i = 0; i < 768; i++) r[i] = (ushort)(i % 256 * 257); return r; }
        void Dim(Lamp l, int v)
        {
            lock (normal)
            {
            if (over) return; var dc = CreateDC(l.Device, null, null, IntPtr.Zero); if (dc == IntPtr.Zero) throw new InvalidOperationException("no access to " + l.Name);
            try
            {
                ushort[] from; if (!normal.TryGetValue(l.Device, out from)) { from = new ushort[768]; if (!GetDeviceGammaRamp(dc, from) || from[255] < 60000) from = Plain(); normal[l.Device] = from; }   // a dark one is left over from a crash
                if (v < 100) Remember();
                if (!SetDeviceGammaRamp(dc, Darker(from, v))) throw new InvalidOperationException("Windows refused to dim " + l.Name);
            }
            finally { DeleteDC(dc); }
            }
        }
        // If Lunar Wall is closed by force while a screen is dimmed, this note lets the next start put the screen back.
        static string Note { get { return System.IO.Path.Combine(Store.Dir, "dimmed.json"); } }
        string noted = "";
        void Remember()
        {
            var text = Store.Json(normal.ToDictionary(p => p.Key, p => (object)string.Join(",", p.Value))); if (text == noted) return;
            try { System.IO.File.WriteAllText(Note, text); noted = text; } catch (Exception e) { Log.Write("Brightness: " + e.Message); }
        }
        internal static Dictionary<string, ushort[]> Parse(string text)
        {
            var r = new Dictionary<string, ushort[]>(); var d = Store.Parse(text); if (d == null) return r;
            foreach (var p in d) { var v = (p.Value as string ?? "").Split(','); var n = new ushort[768]; if (v.Length == 768 && v.Select((x, i) => ushort.TryParse(x, out n[i])).ToArray().All(ok => ok) && n[255] >= 60000) r[p.Key] = n; }
            return r;
        }
        /// <summary>Called once when the app starts.</summary>
        public static void Recover()
        {
            try { if (!System.IO.File.Exists(Note)) return; var was = Parse(System.IO.File.ReadAllText(Note)); System.IO.File.Delete(Note); foreach (var p in was) Put(p.Key, p.Value); } catch (Exception e) { Log.Write("Brightness: " + e.Message); }
        }
        static void Put(string device, ushort[] ramp) { var dc = CreateDC(device, null, null, IntPtr.Zero); if (dc == IntPtr.Zero) return; SetDeviceGammaRamp(dc, ramp); DeleteDC(dc); }
        /// <summary>Puts softly dimmed screens back to normal.</summary>
        public void Dispose()
        {
            over = true; wake.Set(); lock (normal) { foreach (var p in normal) Put(p.Key, p.Value); if (noted != "") try { System.IO.File.Delete(Note); } catch { } }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DISPLAY_DEVICE { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString; public int StateFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)] struct PHYSICAL_MONITOR { public IntPtr Handle; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint n, ref DISPLAY_DEVICE d, uint flags);
        [DllImport("user32")] static extern IntPtr MonitorFromPoint(Native.POINT p, uint flags);
        [DllImport("dxva2", SetLastError = true)] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h, out uint n);
        [DllImport("dxva2", SetLastError = true)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h, uint n, [Out] PHYSICAL_MONITOR[] all);
        [DllImport("dxva2", SetLastError = true)] static extern bool DestroyPhysicalMonitors(uint n, [In] PHYSICAL_MONITOR[] all);
        [DllImport("dxva2", SetLastError = true)] static extern bool GetMonitorBrightness(IntPtr h, out uint lo, out uint now, out uint hi);
        [DllImport("dxva2", SetLastError = true)] static extern bool SetMonitorBrightness(IntPtr h, uint v);
        [DllImport("gdi32", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string driver, string device, string output, IntPtr mode);
        [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32")] static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);
        [DllImport("gdi32")] static extern bool SetDeviceGammaRamp(IntPtr dc, [In] ushort[] ramp);
    }

    /// <summary>The same volume as the one by the clock.</summary>
    static class Volume
    {
        static T With<T>(Func<IAudioEndpointVolume, T> f, T fallback)
        {
            object en = null, o = null; IMMDevice d = null;
            try { en = new MMDeviceEnumerator(); if (((IMMDeviceEnumerator)en).GetDefaultAudioEndpoint(0, 1, out d) < 0) return fallback; var iid = typeof(IAudioEndpointVolume).GUID; if (d.Activate(ref iid, 23, IntPtr.Zero, out o) < 0) return fallback; return f((IAudioEndpointVolume)o); }
            catch (Exception e) { Log.Write("Volume: " + e.Message); return fallback; }
            finally { foreach (var x in new[] { o, d, en }) if (x != null) Marshal.ReleaseComObject(x); }
        }
        static Guid me = new Guid("7a0f2f0e-58a5-4e5c-9a35-6c1b7c1c9b91");
        /// <summary>-1 when there is nothing to play sound on.</summary>
        public static int Level { get { return With(v => { float f; return v.GetMasterVolumeLevelScalar(out f) < 0 ? -1 : (int)Math.Round(f * 100); }, -1); } set { With(v => v.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, value)) / 100f, ref me), 0); } }
        public static bool Muted { get { return With(v => { bool m; return v.GetMute(out m) >= 0 && m; }, false); } set { With(v => v.SetMute(value, ref me), 0); } }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr n); [PreserveSig] int UnregisterControlChangeNotify(IntPtr n); [PreserveSig] int GetChannelCount(out uint n);
            [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid who); [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid who); [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
            [PreserveSig] int SetChannelVolumeLevel(uint c, float db, ref Guid who); [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float v, ref Guid who); [PreserveSig] int GetChannelVolumeLevel(uint c, out float db); [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float v);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, ref Guid who); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool on);
        }
    }
}

// Lunar Wall: draws a wallpaper behind the desktop icons.
// Written in plain C# 5 so the compiler that ships inside Windows can build it (see rebuild.bat).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Lunar Wall")]
[assembly: AssemblyProduct("Lunar Wall")]
[assembly: AssemblyVersion("0.2.0.0")]

namespace LunarWall
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (var mutex = new Mutex(true, "LunarWall.OneCopy", out first))
            using (var openSettings = new EventWaitHandle(false, EventResetMode.AutoReset, "LunarWall.OpenSettings"))
            {
                if (!first) { openSettings.Set(); return; }   // already running: just open its settings
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write(e.ExceptionObject); };
                TaskScheduler.UnobservedTaskException += delegate(object s, UnobservedTaskExceptionEventArgs e) { Log.Write(e.Exception); e.SetObserved(); };
                Application.Run(new App(openSettings, args.Contains("--startup")));
                GC.KeepAlive(mutex);
            }
        }
    }

    static class Log
    {
        public static void Write(object what)
        {
            try
            {
                var f = new FileInfo(Path.Combine(Store.Dir, "log.txt"));
                if (f.Exists && f.Length > 200000) f.Delete();
                File.AppendAllText(f.FullName, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + what + Environment.NewLine);
            }
            catch { }
        }
    }

    /// <summary>Settings on disk. The web pages own the full list of options and their defaults.</summary>
    static class Store
    {
        public static readonly string Dir = Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LunarWall")).FullName;
        static readonly string FilePath = Path.Combine(Dir, "settings.json");
        static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 10000000 };
        public static Dictionary<string, object> Config = new Dictionary<string, object>();
        public static bool FirstRun;

        public static string Json(object o) { return Js.Serialize(o); }
        public static Dictionary<string, object> Parse(string s) { return Js.Deserialize<Dictionary<string, object>>(s); }

        public static void Load()
        {
            FirstRun = !File.Exists(FilePath);
            foreach (var p in new[] { FilePath, FilePath + ".bak" })
                try { if (File.Exists(p)) { var c = Parse(File.ReadAllText(p)); if (c != null) { Config = c; return; } } }
                catch (Exception e) { Log.Write(e); }
        }
        public static void Save()
        {
            try
            {
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, Json(Config));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak"); else File.Move(tmp, FilePath);
            }
            catch (Exception e) { Log.Write(e); }
        }
        public static Dictionary<string, object> Child(Dictionary<string, object> d, string k)
        {
            object o; var c = d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null;
            if (c == null) d[k] = c = new Dictionary<string, object>();
            return c;
        }
        public static T Get<T>(Dictionary<string, object> d, string k, T fallback)
        {
            object o; if (!d.TryGetValue(k, out o) || o == null) return fallback;
            try { return (T)Convert.ChangeType(o, typeof(T)); } catch { return fallback; }
        }
        public static Dictionary<string, object> Global { get { return Child(Config, "global"); } }
        public static bool Flag(string k, bool fallback) { return Get(Global, k, fallback); }

        /// <summary>The scenes a tray menu change should apply to: the shared one, or every screen's own.</summary>
        public static List<Dictionary<string, object>> Scenes()
        {
            var all = Child(Config, "scenes"); var list = new List<Dictionary<string, object>> { Child(all, "all") };
            if (!Flag("sameAll", true)) list.AddRange(all.Where(p => p.Key != "all").Select(p => p.Value).OfType<Dictionary<string, object>>());
            return list;
        }
        public static Dictionary<string, object> SceneFor(string key)
        {
            var all = Child(Config, "scenes"); object o;
            if (!Flag("sameAll", true) && all.TryGetValue(key, out o) && o is Dictionary<string, object>) return (Dictionary<string, object>)o;
            return Child(all, "all");
        }
    }

    static class Startup
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        static string Command { get { return "\"" + Application.ExecutablePath + "\" --startup"; } }
        public static bool On
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && k.GetValue("LunarWall") != null && !SwitchedOffInTaskManager; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key)) { if (value) k.SetValue("LunarWall", Command); else k.DeleteValue("LunarWall", false); }
                if (value) using (var k = Registry.CurrentUser.OpenSubKey(Approved, true)) if (k != null) k.DeleteValue("LunarWall", false);
            }
        }
        static bool SwitchedOffInTaskManager
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Approved)) { var b = k == null ? null : k.GetValue("LunarWall") as byte[]; return b != null && b.Length > 0 && (b[0] & 1) == 1; } }
        }
        /// <summary>If the folder was moved, point the startup entry at the new place.</summary>
        public static void Repair()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key, true)) if (k != null && k.GetValue("LunarWall") != null && (string)k.GetValue("LunarWall") != Command) k.SetValue("LunarWall", Command);
        }
    }

    /// <summary>One web engine shared by every window, to keep memory down.</summary>
    static class Web
    {
        static Task<CoreWebView2Environment> env;
        public static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web");
        public static Task<CoreWebView2Environment> Env()
        {
            if (env == null || env.IsFaulted)
                env = CoreWebView2Environment.CreateAsync(null, Path.Combine(Store.Dir, "web"), new CoreWebView2EnvironmentOptions(
                    // Occlusion checks think a wallpaper is "hidden" and stop videos, so they are off: we do our own pausing.
                    "--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion --disable-background-timer-throttling --disable-renderer-backgrounding --force_low_power_gpu --allow-file-access-from-files"));
            return env;
        }
        public static string Url(string file, string hash) { return new Uri(Path.Combine(Folder, file)).AbsoluteUri + hash; }
        public static void Lock(CoreWebView2 w)
        {
            w.Settings.AreDefaultContextMenusEnabled = false; w.Settings.AreDevToolsEnabled = false; w.Settings.IsZoomControlEnabled = false;
            w.Settings.IsStatusBarEnabled = false; w.Settings.AreBrowserAcceleratorKeysEnabled = false; w.Settings.IsReputationCheckingRequired = false;
            w.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
            w.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e) { if (!e.Uri.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
        }
    }

    /// <summary>Finds the layer between the wallpaper and the icons, on both older and newer Windows 11.</summary>
    static class Desktop
    {
        public static IntPtr Progman, Host, Icons, Backdrop;
        public static bool Raised;   // Windows 11 24H2 and later
        public static bool Find()
        {
            Progman = Native.FindWindow("Progman", null); if (Progman == IntPtr.Zero) return false;
            IntPtr r; Native.SendMessageTimeout(Progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out r);
            Host = Icons = Backdrop = IntPtr.Zero;
            Raised = (Native.GetWindowLongPtr(Progman, -20).ToInt64() & 0x00200000) != 0;
            if (Raised)
            {
                Icons = Native.FindWindowEx(Progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                Backdrop = Native.FindWindowEx(Progman, IntPtr.Zero, "WorkerW", null);
                if (Icons != IntPtr.Zero) Host = Progman;
            }
            else
                Native.EnumWindows(delegate(IntPtr h, IntPtr p)
                {
                    var v = Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (v != IntPtr.Zero) { Icons = v; Host = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null); }
                    return true;
                }, IntPtr.Zero);
            return Host != IntPtr.Zero;
        }
        public static bool Alive { get { return Host != IntPtr.Zero && Native.IsWindow(Host) && Native.IsWindow(Icons); } }
        public static void Attach(IntPtr w, Rectangle screen)
        {
            long style = Native.GetWindowLongPtr(w, -16).ToInt64();
            Native.SetWindowLongPtr(w, -16, new IntPtr((style & ~0x80000000L) | 0x40000000L));   // popup -> child
            if (Raised)
            {
                Native.SetWindowLongPtr(w, -20, new IntPtr(Native.GetWindowLongPtr(w, -20).ToInt64() | 0x80000));
                Native.SetLayeredWindowAttributes(w, 0, 255, 2);
            }
            if (Native.SetParent(w, Host) == IntPtr.Zero) Log.Write("SetParent failed: " + Marshal.GetLastWin32Error());
            Place(w, screen);
        }
        public static void Place(IntPtr w, Rectangle s)
        {
            var p = new Native.POINT { X = s.X, Y = s.Y }; Native.ScreenToClient(Host, ref p);
            Native.SetWindowPos(w, Raised ? Icons : IntPtr.Zero, p.X, p.Y, s.Width, s.Height, 0x10 | 0x40 | (Raised ? 0u : 0x4u));
            if (Raised && Backdrop != IntPtr.Zero) Native.SetWindowPos(Backdrop, new IntPtr(1), 0, 0, 0, 0, 0x13);
        }
    }

    /// <summary>The wallpaper on one screen.</summary>
    class Wall : Form
    {
        public readonly string Key; public readonly Rectangle Area;
        readonly WebView2 web = new WebView2(); bool ready, loaded, asleep; bool? running; int hiddenFor; Point lastMouse;
        public bool Failed;

        public Wall(Screen s)
        {
            Key = KeyOf(s); Area = s.Bounds; Text = "Lunar Wall"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual; Bounds = Area; BackColor = Color.FromArgb(10, 15, 28);
            web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web);
        }
        public static string KeyOf(Screen s) { return s.DeviceName.Replace(@"\\.\", ""); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80; return c; } }

        public async void Start()
        {
            try
            {
                CreateHandle(); Desktop.Attach(Handle, Area); Show(); Desktop.Place(Handle, Area);
                await web.EnsureCoreWebView2Async(await Web.Env()); if (IsDisposed) return;
                Web.Lock(web.CoreWebView2);
                web.CoreWebView2.WebMessageReceived += delegate { loaded = true; Send(); running = null; };
                web.CoreWebView2.ProcessFailed += delegate(object s, CoreWebView2ProcessFailedEventArgs e) { Log.Write("Web process: " + e.ProcessFailedKind); if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) Failed = true; };
                web.CoreWebView2.Navigate(Web.Url("wallpaper.html", "#key=" + Uri.EscapeDataString(Key))); ready = true;
            }
            catch (Exception e) { Log.Write(e); Failed = true; if (e is WebView2RuntimeNotFoundException) App.MissingRuntime(); }
        }
        public void Post(object m) { try { if (ready && loaded && !asleep) web.CoreWebView2.PostWebMessageAsString(Store.Json(m)); } catch (Exception e) { Log.Write(e); } }
        public void Send() { Post(new { t = "config", config = Store.Config, key = Key }); }

        /// <summary>Called once a second. Stops drawing at once; after 3 more seconds behind a window it sleeps fully.</summary>
        public async void Update(bool run, bool hidden)
        {
            if (!ready || !loaded) return;
            try
            {
                if (hidden && !run) hiddenFor++; else hiddenFor = 0;
                if (asleep && hiddenFor == 0) { asleep = false; web.Visible = true; if (web.CoreWebView2.IsSuspended) web.CoreWebView2.Resume(); web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; Send(); running = null; }
                if (running != run) { running = run; Post(new { t = "run", on = run }); }
                if (!asleep && hiddenFor > 3) { asleep = true; web.Visible = false; web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; await web.CoreWebView2.TrySuspendAsync(); }
            }
            catch (Exception e) { Log.Write(e.Message); }
        }
        public void Mouse(Point p)
        {
            if (running != true || p == lastMouse) return; lastMouse = p;
            if (Store.Get(Store.SceneFor(Key), "parallax", 35) == 0) return;
            Func<double, double> c = v => Math.Max(-1, Math.Min(1, v));
            Post(new { t = "mouse", x = Math.Round(c((p.X - Area.X) * 2.0 / Area.Width - 1), 3), y = Math.Round(c((p.Y - Area.Y) * 2.0 / Area.Height - 1), 3) });
        }
        public bool Running { get { return running == true; } }
        public bool WantsStats { get { return Running && Store.Get(Store.Child(Store.SceneFor(Key), "stats"), "on", false); } }
        public bool Lost { get { return IsDisposed || !IsHandleCreated || !Native.IsWindow(Handle); } }
        protected override void Dispose(bool d) { try { if (d) web.Dispose(); } catch { } base.Dispose(d); }
    }

    class SettingsWindow : Form
    {
        readonly WebView2 web = new WebView2(); readonly App app; bool ready;
        public SettingsWindow(App a)
        {
            app = a; Text = "Lunar Wall"; Icon = a.AppIcon; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(17, 24, 39);
            var wa = Screen.PrimaryScreen.WorkingArea; float k; using (var g = CreateGraphics()) k = g.DpiX / 96f;
            Size = new Size(Math.Min((int)(1280 * k), wa.Width - 40), Math.Min((int)(820 * k), wa.Height - 40)); MinimumSize = new Size(Math.Min((int)(860 * k), wa.Width - 40), Math.Min((int)(560 * k), wa.Height - 40));
            web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web); Load += async delegate { await Open(); };
        }
        async Task Open()
        {
            try
            {
                await web.EnsureCoreWebView2Async(await Web.Env()); if (IsDisposed) return;
                Web.Lock(web.CoreWebView2); web.CoreWebView2.WebMessageReceived += Got; web.CoreWebView2.Navigate(Web.Url("settings.html", ""));
            }
            catch (Exception e) { Log.Write(e); if (e is WebView2RuntimeNotFoundException) App.MissingRuntime(); else MessageBox.Show(this, "The settings window couldn't open.\n\n" + e.Message, "Lunar Wall"); }
        }
        public void Init()
        {
            if (!ready || IsDisposed) return;
            var mons = Screen.AllScreens.OrderByDescending(s => s.Primary).Select(s => new { key = Wall.KeyOf(s), w = s.Bounds.Width, h = s.Bounds.Height, primary = s.Primary }).ToArray();
            Send(new { t = "init", config = Store.Config, monitors = mons, startup = Startup.On });
        }
        void Send(object m) { web.CoreWebView2.PostWebMessageAsString(Store.Json(m)); }
        void Got(object s, CoreWebView2WebMessageReceivedEventArgs e)
        {
            var m = Store.Parse(e.TryGetWebMessageAsString());
            switch (Store.Get(m, "t", ""))
            {
                case "ready": ready = true; Init(); break;
                case "save": var c = m["config"] as Dictionary<string, object>; if (c != null) { Store.Config = c; Store.Save(); app.Push(); } break;
                case "startup": Startup.On = Store.Get(m, "on", false); break;
                case "pick":   // open the file window after this event finishes, or the web view would lock up
                    var kind = Store.Get(m, "kind", "image");
                    BeginInvoke(new Action(delegate { var u = App.PickFile(this, kind); if (u != null) Send(new { t = "picked", kind = kind, url = u }); })); break;
            }
        }
        protected override void Dispose(bool d) { try { if (d) web.Dispose(); } catch { } base.Dispose(d); }
    }

    class App : ApplicationContext
    {
        readonly NotifyIcon tray = new NotifyIcon(); readonly List<Wall> walls = new List<Wall>(); readonly Hotkey hotkey; readonly Control ui = new Control();
        readonly System.Windows.Forms.Timer second = new System.Windows.Forms.Timer { Interval = 1000 }, mouse = new System.Windows.Forms.Timer { Interval = 50 };
        readonly RegisteredWaitHandle waiter; SettingsWindow settings; public readonly Icon AppIcon; bool frozen, locked, asleep, rebuild = true; int rebuildIn, tries, ticks; ulong idle, total; static bool warned;

        public App(EventWaitHandle open, bool startup)
        {
            Store.Load(); ui.CreateControl(); var force = ui.Handle; AppIcon = MakeIcon();
            tray.Icon = AppIcon; tray.Text = "Lunar Wall"; tray.Visible = true; tray.ContextMenuStrip = new ContextMenuStrip(); tray.ContextMenuStrip.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { BuildMenu(); e.Cancel = false; }; BuildMenu();
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenSettings(); };
            waiter = ThreadPool.RegisterWaitForSingleObject(open, delegate { try { ui.BeginInvoke(new Action(OpenSettings)); } catch { } }, null, -1, false);
            hotkey = new Hotkey(delegate { Freeze(!frozen); }, delegate { Rebuild(1); });
            SystemEvents.DisplaySettingsChanged += OnDisplay; SystemEvents.SessionSwitch += OnSession; SystemEvents.PowerModeChanged += OnPower;
            second.Tick += delegate { Tick(); }; second.Start(); mouse.Tick += delegate { var p = Cursor.Position; foreach (var w in walls) w.Mouse(p); }; mouse.Start();
            try { Startup.Repair(); } catch (Exception e) { Log.Write(e); }
            Tick();
            if (Store.FirstRun)
            {
                Store.Save();
                if (!startup) ui.BeginInvoke(new Action(delegate
                {
                    try { if (MessageBox.Show("Start Lunar Wall automatically when Windows starts?\n\nYou can change this later from the tray icon.", "Lunar Wall", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) Startup.On = true; } catch (Exception e) { Log.Write(e); }
                    OpenSettings();
                }));
            }
        }
        void OnDisplay(object s, EventArgs e) { ui.BeginInvoke(new Action(delegate { Rebuild(2); })); }
        void OnSession(object s, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionLock) locked = true; if (e.Reason == SessionSwitchReason.SessionUnlock) locked = false; }
        void OnPower(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Suspend) asleep = true; if (e.Mode == PowerModes.Resume) asleep = false; }
        void Rebuild(int seconds) { rebuild = true; rebuildIn = seconds; }

        void Tick()
        {
            ticks++;
            // Explorer restarted, a screen changed, or the web engine crashed: put everything back.
            if (!rebuild && (!Desktop.Alive || walls.Any(w => w.Failed || w.Lost))) { Rebuild(Math.Min(60, 1 + tries * 3)); tries++; }
            if (rebuild) { if (rebuildIn-- > 0) return; Build(); return; }
            if (ticks % 120 == 0) tries = 0;
            var bat = SystemInformation.PowerStatus; bool stop = frozen || Store.Flag("pauseBattery", false) && bat.PowerLineStatus == PowerLineStatus.Offline;
            var cover = Coverage.Check(walls.Select(w => w.Area).ToArray()); bool game = Store.Flag("pauseGame", true) && cover.Game;
            for (int i = 0; i < walls.Count; i++)
            {
                bool hidden = locked || asleep || Store.Flag("pauseCovered", true) && cover.Covered[i];
                walls[i].Update(!(stop || hidden || game), hidden);
            }
            if (ticks % 2 == 0 && walls.Any(w => w.WantsStats)) SendStats(bat);
        }
        void Build()
        {
            foreach (var w in walls) try { w.Dispose(); } catch (Exception e) { Log.Write(e); }
            walls.Clear(); if (!Desktop.Find()) { rebuildIn = 1; return; }   // at sign-in the desktop may not exist yet: keep trying
            rebuild = false; foreach (var s in Screen.AllScreens) { var w = new Wall(s); walls.Add(w); w.Start(); }
            if (settings != null) settings.Init();
        }
        public void Push() { foreach (var w in walls) w.Send(); }
        void Changed() { Store.Save(); Push(); if (settings != null) settings.Init(); }
        void Freeze(bool on) { frozen = on; tray.Text = on ? "Lunar Wall (frozen)" : "Lunar Wall"; Tick(); }
        void OpenSettings()
        {
            if (settings == null) { settings = new SettingsWindow(this); settings.FormClosed += delegate { settings = null; }; settings.Show(); }
            if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal; settings.Activate();
        }
        void SendStats(PowerStatus bat)
        {
            ulong i, k, u; Native.GetSystemTimes(out i, out k, out u); ulong t = k + u; double cpu = t > total && total > 0 ? 100.0 * (1 - (double)(i - idle) / (t - total)) : 0; idle = i; total = t;
            var m = new Native.MEMORYSTATUSEX(); m.dwLength = (uint)Marshal.SizeOf(m); Native.GlobalMemoryStatusEx(ref m);
            var msg = new { t = "stats", cpu = Math.Max(0, Math.Min(100, cpu)), ram = m.dwMemoryLoad, bat = bat.BatteryLifePercent > 1 ? -1 : bat.BatteryLifePercent * 100 };
            foreach (var w in walls.Where(w => w.WantsStats)) w.Post(msg);
        }

        // ---- tray menu ----
        static readonly string[][] Scenes = { new[] { "lunar", "Lunar Eclipse", "mist:25" }, new[] { "snow", "Snowfield", "snow:55,mist:20" }, new[] { "sakura", "Sakura Hill", "petals:55,sun:20" }, new[] { "city", "Rainy City", "rain:60,fog:20" }, new[] { "forest", "Misty Forest", "fog:55,mist:35" }, new[] { "sunny", "Sunny Meadow", "sun:60" } };
        static readonly string[][] Kinds = { new[] { "sun", "Sunny" }, new[] { "mist", "Mist" }, new[] { "fog", "Fog" }, new[] { "rain", "Rain" }, new[] { "storm", "Lightning" }, new[] { "snow", "Snow" }, new[] { "petals", "Sakura petals" } };
        static Dictionary<string, object> Weather(string spec) { var d = Kinds.ToDictionary(k => k[0], k => (object)0); foreach (var p in spec.Split(',')) if (p != "") d[p.Split(':')[0]] = int.Parse(p.Split(':')[1]); return d; }
        static ToolStripMenuItem Item(string text, bool on, Action act) { var i = new ToolStripMenuItem(text) { Checked = on }; i.Click += delegate { try { act(); } catch (Exception e) { Log.Write(e); } }; return i; }
        void Each(Action<Dictionary<string, object>> f) { foreach (var s in Store.Scenes()) f(s); Changed(); }
        void BuildMenu()
        {
            var m = tray.ContextMenuStrip.Items; while (m.Count > 0) m[0].Dispose();
            var now = Store.Scenes()[0]; string type = Store.Get(now, "type", "scene"), id = Store.Get(now, "scene", "lunar");
            var w = now.ContainsKey("weather") ? Store.Child(now, "weather") : Weather("mist:25");
            m.Add(Item("Freeze (Ctrl+Alt+F9)", frozen, delegate { Freeze(!frozen); })); m.Add(new ToolStripSeparator());
            var bg = new ToolStripMenuItem("Wallpaper"); m.Add(bg);
            foreach (var s in Scenes) { var q = s; bg.DropDownItems.Add(Item(q[1], type == "scene" && id == q[0], delegate { Each(d => { d["type"] = "scene"; d["scene"] = q[0]; d["weather"] = Weather(q[2]); }); })); }
            bg.DropDownItems.Add(new ToolStripSeparator());
            foreach (var k in new[] { "video", "image" }) { var q = k; bg.DropDownItems.Add(Item(q == "video" ? "Choose a video..." : "Choose a photo or GIF...", type == q, delegate { var u = PickFile(null, q); if (u != null) Each(d => { if (Store.Get(d, "type", "scene") == "scene") d["weather"] = Weather(""); d["type"] = q; d[q] = u; d["zoom"] = 100; if (q == "video") d["trimStart"] = d["trimEnd"] = 0; }); })); }
            if (type != "scene") { bool en = Store.Get(Store.Child(now, "enh"), "on", false); m.Add(Item("Enhance quality", en, delegate { Each(d => Store.Child(d, "enh")["on"] = !en); })); }
            var we = new ToolStripMenuItem("Weather"); m.Add(we); we.DropDownItems.Add(Item("Clear", w.Values.All(v => Convert.ToDouble(v) == 0), delegate { Each(d => d["weather"] = Weather("")); })); we.DropDownItems.Add(new ToolStripSeparator());
            foreach (var k in Kinds) { var q = k[0]; bool on = Store.Get(w, q, 0.0) > 0; we.DropDownItems.Add(Item(k[1], on, delegate { Each(d => { if (!d.ContainsKey("weather")) d["weather"] = Weather("mist:25"); var x = Store.Child(d, "weather"); x[q] = on ? 0 : 55; if (q == "storm" && !on && Store.Get(x, "rain", 0.0) == 0) x["rain"] = 55; }); })); }
            var wi = new ToolStripMenuItem("Widgets"); m.Add(wi);
            foreach (var k in new[] { new[] { "clock", "Clock" }, new[] { "calendar", "Calendar" }, new[] { "stats", "PC monitor" } }) { var q = k[0]; bool on = now.ContainsKey(q) ? Store.Get(Store.Child(now, q), "on", q != "stats") : q != "stats"; wi.DropDownItems.Add(Item(k[1], on, delegate { Each(d => Store.Child(d, q)["on"] = !on); })); }
            var fps = new ToolStripMenuItem("Frame rate"); m.Add(fps); int cur = Store.Get(Store.Global, "fps", 30);
            foreach (var f in new[] { 15, 24, 30, 60 }) { var q = f; fps.DropDownItems.Add(Item(q + " fps", cur == q, delegate { Store.Global["fps"] = q; Changed(); })); }
            m.Add(new ToolStripSeparator()); m.Add(Item("Settings...", false, OpenSettings)); bool st = Startup.On; m.Add(Item("Start with Windows", st, delegate { Startup.On = !st; if (settings != null) settings.Init(); }));
            m.Add(Item("Reload wallpaper", false, delegate { Rebuild(0); })); m.Add(new ToolStripSeparator()); m.Add(Item("Exit", false, ExitThread));
        }
        public static string PickFile(IWin32Window owner, string kind)
        {
            using (var d = new OpenFileDialog { Title = kind == "video" ? "Choose a video" : "Choose a picture", Filter = kind == "video" ? "Videos|*.mp4;*.webm;*.m4v;*.mov|All files|*.*" : kind == "char" ? "See-through pictures|*.png;*.webp;*.gif|All files|*.*" : "Pictures|*.jpg;*.jpeg;*.png;*.webp;*.gif;*.avif;*.bmp|All files|*.*" })
                return d.ShowDialog(owner) == DialogResult.OK ? new Uri(d.FileName).AbsoluteUri : null;
        }
        public static void MissingRuntime()
        {
            if (warned) return; warned = true;
            MessageBox.Show("Lunar Wall needs Microsoft Edge WebView2, which normally comes with Windows 11 but wasn't found on this PC.\n\nIt's a free download from Microsoft: search for \"WebView2 Runtime\".", "Lunar Wall");
        }
        static Icon MakeIcon()
        {
            using (var b = new Bitmap(32, 32)) using (var g = Graphics.FromImage(b)) using (var p = new GraphicsPath()) using (var ice = new SolidBrush(Color.FromArgb(190, 218, 250)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent); p.AddEllipse(2, 2, 28, 28);
                using (var moon = new Region(p)) using (var bite = new GraphicsPath()) { bite.AddEllipse(11, -1, 24, 24); moon.Exclude(bite); g.FillRegion(ice, moon); }
                return Icon.FromHandle(b.GetHicon());
            }
        }
        protected override void ExitThreadCore()
        {
            second.Stop(); mouse.Stop(); tray.Visible = false; waiter.Unregister(null); hotkey.Dispose();
            SystemEvents.DisplaySettingsChanged -= OnDisplay; SystemEvents.SessionSwitch -= OnSession; SystemEvents.PowerModeChanged -= OnPower;
            if (settings != null) settings.Close(); foreach (var w in walls) try { w.Dispose(); } catch { }
            Native.SystemParametersInfo(20, 0, null, 1);   // ask Windows to redraw your normal wallpaper
            base.ExitThreadCore();
        }
    }

    /// <summary>Ctrl+Alt+F9, plus the "taskbar was recreated" message that means Explorer restarted.</summary>
    class Hotkey : NativeWindow, IDisposable
    {
        readonly Action press, explorer; readonly int taskbar = Native.RegisterWindowMessage("TaskbarCreated");
        public Hotkey(Action p, Action e) { press = p; explorer = e; CreateHandle(new CreateParams { ExStyle = 0x80 }); if (!Native.RegisterHotKey(Handle, 1, 0x4003, (int)Keys.F9)) Log.Write("Ctrl+Alt+F9 is used by another app"); }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) press(); else if (m.Msg == taskbar) explorer(); base.WndProc(ref m); }
        public void Dispose() { Native.UnregisterHotKey(Handle, 1); DestroyHandle(); }
    }

    /// <summary>Works out which screens are covered by a maximized window or a full-screen game.</summary>
    class Coverage
    {
        public bool[] Covered; public bool Game;
        public static Coverage Check(Rectangle[] screens)
        {
            var r = new Coverage { Covered = new bool[screens.Length] }; var front = Native.GetForegroundWindow(); var name = new StringBuilder(64); uint me = (uint)Process.GetCurrentProcess().Id;
            Native.EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                long ex = Native.GetWindowLongPtr(h, -20).ToInt64(); if (h != front && (ex & (0x20 | 0x80 | 0x08000000)) != 0) return true;   // overlays and tool windows
                int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;                    // other desktops, sleeping apps
                Native.RECT q; if (!Native.GetWindowRect(h, out q)) return true; bool max = Native.IsZoomed(h);
                for (int i = 0; i < screens.Length; i++)
                {
                    var s = screens[i]; bool full = q.L <= s.Left && q.T <= s.Top && q.R >= s.Right && q.B >= s.Bottom;
                    var mid = new Point((q.L + q.R) / 2, (q.T + q.B) / 2); if (!full && !(max && s.Contains(mid))) continue;
                    name.Clear(); Native.GetClassName(h, name, 64); var c = name.ToString(); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow") return true;
                    uint pid; Native.GetWindowThreadProcessId(h, out pid); if (pid == me && !max) return true;
                    r.Covered[i] = true; if (full && !max && h == front) r.Game = true;
                }
                return true;
            }, IntPtr.Zero);
            return r;
        }
    }

    static class Native
    {
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong a, b, c, d, e, f, g; }
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string n);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string n);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("user32")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32", SetLastError = true)] public static extern IntPtr SetParent(IntPtr c, IntPtr p);
        [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte a, uint f);
        [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32")] public static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, int key);
        [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
        [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        [DllImport("kernel32")] public static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        [DllImport("kernel32")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    }
}

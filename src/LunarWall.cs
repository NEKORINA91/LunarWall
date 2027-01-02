// Lunar Wall: draws a wallpaper behind the desktop icons.
// Written in plain C# 5 so the compiler that ships inside Windows can build it (see rebuild.bat).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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
[assembly: AssemblyVersion("0.10.1.0")]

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
                bool updated = false, again = args.Contains("--again");
                if (!first && again)                                // restarted from settings: wait for the old copy to finish closing
                {
                    try { if (!mutex.WaitOne(12000)) return; } catch (AbandonedMutexException) { }
                    Thread.Sleep(2500);
                }
                else if (!first)
                {
                    updated = CloseOlderCopy();
                    if (!updated) { openSettings.Set(); return; }   // already running: just open its settings
                    try { if (!mutex.WaitOne(5000)) return; } catch (AbandonedMutexException) { }
                    Thread.Sleep(1500);                             // give the old copy's web engine time to close
                }
                try { File.Delete(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LunarWall.old.exe")); } catch { }
                if (again) openSettings.Set();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write(e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write(e.ExceptionObject); };
                TaskScheduler.UnobservedTaskException += delegate(object s, UnobservedTaskExceptionEventArgs e) { Log.Write(e.Exception); e.SetObserved(); };
                Light.Recover();
                Application.Run(new App(openSettings, args.Contains("--startup")));
                GC.KeepAlive(mutex);
            }
        }

        /// <summary>After an update the old program may still be running. If it started before this file was made, close it.</summary>
        static bool CloseOlderCopy()
        {
            bool closed = false; var made = File.GetLastWriteTime(Application.ExecutablePath); int me = Process.GetCurrentProcess().Id, session = Process.GetCurrentProcess().SessionId;
            foreach (var p in Process.GetProcessesByName("LunarWall"))
                using (p) try { if (p.Id != me && p.SessionId == session && p.StartTime < made) { p.Kill(); p.WaitForExit(5000); closed = true; } } catch { }
            return closed;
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
                try { if (File.Exists(p)) { var c = Parse(File.ReadAllText(p)); if (c != null) { Config = c; CleanMedia(); return; } } }
                catch (Exception e) { Log.Write(e); }
        }
        /// <summary>Media may only come from a drive on this PC: never the internet, never a network share.</summary>
        /// <summary>Takes a file address or a plain path.</summary>
        public static bool IsLocal(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && u.IsFile && !u.IsUnc && u.LocalPath.Length > 2 && u.LocalPath[1] == ':'; }
        public static void CleanMedia()
        {
            var list = Child(Config, "scenes").Values.OfType<Dictionary<string, object>>().Concat(Saves().Select(s => Child(s, "scene"))).ToList();
            // Painted scenes from 0.6 are gone, so anything that used one gets a photo instead.
            Func<string, string> known = id => id == "peaks" || id == "sunny" || id == "snow" ? "peaks" : "pier";
            object times; if (Global.ContainsKey("cycle") && Child(Global, "cycle").TryGetValue("times", out times) && times is IList) foreach (var t in ((IList)times).OfType<Dictionary<string, object>>()) { var id = Get(t, "id", ""); if (id.StartsWith("scene:")) t["id"] = "scene:" + known(id.Substring(6)); }
            foreach (var s in list)
            {
                if (s.ContainsKey("scene")) s["scene"] = known(Get(s, "scene", ""));
                foreach (var k in new[] { "video", "image" }) if (s.ContainsKey(k) && !IsLocal(Get(s, k, ""))) s[k] = "";
                if (s.ContainsKey("viz")) { var z = Child(s, "viz"); if (z.ContainsKey("pic") && !IsLocal(Get(z, "pic", ""))) z["pic"] = ""; }
                if (s.ContainsKey("char")) { var c = Child(s, "char"); if (c.ContainsKey("path") && !IsLocal(Get(c, "path", ""))) c["path"] = ""; }
            }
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
        public static List<Dictionary<string, object>> Items(string k) { object o; return Config.TryGetValue(k, out o) && o is IList ? ((IList)o).OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>(); }
        public static string NewId() { return "i" + Guid.NewGuid().ToString("N").Substring(0, 12); }
        static Dictionary<string, object> Copy(object o) { return Parse(Json(o)); }
        public static List<Dictionary<string, object>> Saves()
        {
            object o; if (!Config.TryGetValue("saves", out o) || !(o is IList)) return new List<Dictionary<string, object>>();
            return ((IList)o).OfType<Dictionary<string, object>>().ToList();
        }
        /// <summary>Adds what is showing to the saved list, so choosing something else never loses it.</summary>
        public static void Keep(Dictionary<string, object> scene, string name)
        {
            var id = "s" + Guid.NewGuid().ToString("N").Substring(0, 12); scene["save"] = id; var list = Saves().Cast<object>().ToList();
            list.Add(new Dictionary<string, object> { { "id", id }, { "name", name.Length > 40 ? name.Substring(0, 40) : name }, { "scene", Copy(scene) }, { "thumb", "" } }); Config["saves"] = list;
        }
        /// <summary>Copies changes made from the tray back into the saved wallpaper they belong to.</summary>
        public static void Sync(Dictionary<string, object> scene)
        {
            var id = Get(scene, "save", ""); if (id == "") return; var s = Saves().FirstOrDefault(x => Get(x, "id", "") == id); if (s == null) return;
            var n = Copy(scene); if (!Flag("sameAll", true)) Widgets(Child(s, "scene"), n); s["scene"] = n;
        }
        /// <summary>Puts a saved wallpaper into a screen's scene, unless its file is gone.</summary>
        public static bool Use(Dictionary<string, object> scene, string id)
        {
            var s = Saves().FirstOrDefault(x => Get(x, "id", "") == id); if (s == null || !Usable(s)) return false;
            var n = Copy(s["scene"]); if (!Flag("sameAll", true)) Widgets(Copy(scene), n); scene.Clear(); foreach (var p in n) scene[p.Key] = p.Value; scene["save"] = id; return true;
        }
        /// <summary>When screens have their own setup, widgets belong to the screen and stay put while its wallpaper changes.</summary>
        static void Widgets(Dictionary<string, object> from, Dictionary<string, object> to) { foreach (var k in new[] { "clock", "calendar", "stats", "viz", "np", "songs", "todo", "focus", "apps" }) { object o; if (from.TryGetValue(k, out o)) to[k] = o; else to.Remove(k); } }
        /// <summary>One screen's own scene. A new screen starts as a copy of the shared one.</summary>
        public static Dictionary<string, object> OwnScene(string key) { var all = Child(Config, "scenes"); if (!all.ContainsKey(key)) all[key] = Copy(Child(all, "all")); return Child(all, key); }
        public static bool Usable(Dictionary<string, object> save)
        {
            var s = Child(save, "scene"); var type = Get(s, "type", "scene"); if (type == "scene") return true;
            try { return File.Exists(new Uri(Get(s, type, "")).LocalPath); } catch { return false; }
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
        /// <summary>This program and the web engine processes that belong to it.</summary>
        public static int[] Processes()
        {
            var ids = new List<int> { Process.GetCurrentProcess().Id };
            try { if (env != null && env.Status == TaskStatus.RanToCompletion) ids.AddRange(env.Result.GetProcessInfos().Select(p => p.ProcessId)); } catch (Exception e) { Log.Write(e.Message); }
            return ids.Distinct().ToArray();
        }
        public static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web");
        public static Task<CoreWebView2Environment> Env()
        {
            if (env == null || env.IsFaulted)
            {
                var options = new CoreWebView2EnvironmentOptions(
                    // Occlusion checks think a wallpaper is "hidden" and stop videos, so they are off: we do our own pausing.
                    "--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion --disable-background-timer-throttling --disable-renderer-backgrounding --allow-file-access-from-files " + Gpu.Argument + " " +
                    // Security: no internet address can be looked up, so the wallpaper can't go online.
                    "--host-resolver-rules=\"MAP * ~NOTFOUND\" --disable-background-networking --disable-component-update --disable-sync --no-pings");
                options.IsCustomCrashReportingEnabled = true;   // means "don't send crash reports to Microsoft"
                env = CoreWebView2Environment.CreateAsync(null, Path.Combine(Store.Dir, "web"), options);
            }
            return env;
        }
        public static string Url(string file, string hash) { return new Uri(Path.Combine(Folder, file)).AbsoluteUri + hash; }
        /// <summary>Only our own two pages count as ours.</summary>
        public static bool Ours(string uri)
        {
            Uri u; if (!Uri.TryCreate(uri, UriKind.Absolute, out u) || !u.IsFile || u.IsUnc != new Uri(Folder).IsUnc) return false;
            return new[] { "wallpaper.html", "settings.html" }.Any(p => string.Equals(u.LocalPath, Path.Combine(Folder, p), StringComparison.OrdinalIgnoreCase));
        }
        public static void Lock(CoreWebView2 w)
        {
            w.Settings.AreHostObjectsAllowed = false; w.Settings.AreDefaultScriptDialogsEnabled = false; w.Settings.IsGeneralAutofillEnabled = false; w.Settings.IsPasswordAutosaveEnabled = false;
            w.PermissionRequested += delegate(object s, CoreWebView2PermissionRequestedEventArgs e) { e.State = CoreWebView2PermissionState.Deny; };
            w.DownloadStarting += delegate(object s, CoreWebView2DownloadStartingEventArgs e) { e.Cancel = true; };
            foreach (var f in new[] { "http://*", "https://*" }) w.AddWebResourceRequestedFilter(f, CoreWebView2WebResourceContext.All);
            w.WebResourceRequested += delegate(object s, CoreWebView2WebResourceRequestedEventArgs e) { e.Response = w.Environment.CreateWebResourceResponse(null, 403, "Blocked", ""); };
            w.FrameNavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e) { if (!Ours(e.Uri)) e.Cancel = true; };
            w.Settings.AreDefaultContextMenusEnabled = false; w.Settings.AreDevToolsEnabled = false; w.Settings.IsZoomControlEnabled = false;
            w.Settings.IsStatusBarEnabled = false; w.Settings.AreBrowserAcceleratorKeysEnabled = false; w.Settings.IsReputationCheckingRequired = false;
            w.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
            w.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e) { if (!Ours(e.Uri)) e.Cancel = true; };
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
        /// <summary>Is the mouse over the desktop itself, not over a window?</summary>
        public static bool Under(Point p)
        {
            var h = Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = p.X, Y = p.Y }), 2); return h != IntPtr.Zero && (h == Progman || h == Native.GetAncestor(Icons, 2) || h == Host);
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
        readonly WebView2 web = new WebView2(); bool ready, loaded, asleep; bool? running; int hiddenFor; Point lastMouse; bool wasOver;
        public bool Failed; public static Action<Dictionary<string, object>> OnAct; public static Action<Wall> OnReady;

        public Wall(Screen s)
        {
            Key = KeyOf(s); Area = s.Bounds; Text = "Lunar Wall"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual; Bounds = Area; BackColor = Color.FromArgb(10, 15, 28);
            web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; web.AllowExternalDrop = false; Controls.Add(web);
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
                web.CoreWebView2.WebMessageReceived += delegate(object s, CoreWebView2WebMessageReceivedEventArgs e) { if (!Web.Ours(e.Source)) return; var m = Store.Parse(e.TryGetWebMessageAsString()); if (Store.Get(m, "t", "") == "act") { if (Running && !App.HideWidgets) BeginInvoke(new Action(delegate { OnAct(m); })); return; } loaded = true; Send(); OnReady(this); running = null; };
                web.CoreWebView2.ProcessFailed += delegate(object s, CoreWebView2ProcessFailedEventArgs e) { Log.Write("Web process: " + e.ProcessFailedKind); if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited || e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) Failed = true; };
                web.CoreWebView2.Navigate(Web.Url("wallpaper.html", "#key=" + Uri.EscapeDataString(Key))); ready = true;
            }
            catch (Exception e) { Log.Write(e); Failed = true; if (e is WebView2RuntimeNotFoundException) App.MissingRuntime(); }
        }
        public void Post(object m) { try { if (ready && loaded && !asleep) web.CoreWebView2.PostWebMessageAsString(Store.Json(m)); } catch (Exception e) { Log.Write(e); } }
        public void Send() { Send(false); }
        string sent = ""; public void Send(bool fade) { var now = Store.Json(Store.SceneFor(Key)); if (fade && now == sent) return; sent = now; Post(new { t = "config", config = new { global = Store.Global, scenes = Store.Child(Store.Config, "scenes"), todo = Todo.List, apps = Shortcuts.ForPage, mini = new { on = App.Pinned } }, key = Key, fade = fade, stream = App.HideWidgets }); }

        /// <summary>Called once a second. Stops drawing at once; after 3 more seconds behind a window it sleeps fully.</summary>
        public async void Update(bool run, bool hidden)
        {
            if (!ready || !loaded) return;
            try
            {
                if (hidden && !run) hiddenFor++; else hiddenFor = 0;
                if (asleep && hiddenFor == 0) { asleep = false; web.Visible = true; if (web.CoreWebView2.IsSuspended) web.CoreWebView2.Resume(); web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; Send(); OnReady(this); running = null; }
                if (running != run) { running = run; Post(new { t = "run", on = run }); }
                if (!asleep && hiddenFor > 3) { asleep = true; web.Visible = false; web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; await web.CoreWebView2.TrySuspendAsync(); }
            }
            catch (Exception e) { Log.Write(e.Message); }
        }
        /// <summary>True when moving the mouse over this screen's empty desktop should wipe the glass or touch the water.</summary>
        public bool Wipes { get { if (!Running) return false; var s = Store.SceneFor(Key); if (s.ContainsKey("ripple") && Store.Get(Store.Child(s, "ripple"), "on", false)) return true; if (!s.ContainsKey("glass")) return false; var g = Store.Child(s, "glass"); return Store.Get(g, "on", false) && Store.Get(g, "wipe", true); } }
        bool Shows(string widget) { if (!Running || App.HideWidgets || widget == "np" && App.Pinned) return false; var s = Store.SceneFor(Key); return s.ContainsKey(widget) && Store.Get(Store.Child(s, widget), "on", false); }
        /// <summary>True when this screen has a widget with buttons on it.</summary>
        public bool Clicks { get { return Shows("np") || Shows("todo") || Shows("focus") || Shows("apps") || Shows("songs"); } }
        public bool WantsMedia { get { return Shows("np"); } }
        public bool WantsOwn { get { return Shows("stats") && Store.Get(Store.Child(Store.SceneFor(Key), "stats"), "own", false); } }
        public void Press(Point p) { if (Area.Contains(p)) Post(new { t = "click", x = (p.X - Area.X + 0.5) / Area.Width, y = (p.Y - Area.Y + 0.5) / Area.Height }); }
        public void Mouse(Point p, bool desktop)
        {
            if (running != true || p == lastMouse) return; lastMouse = p;
            bool over = desktop && Area.Contains(p) && Clicks, d = desktop && Area.Contains(p) && Wipes; if (!d && !over && !wasOver && Store.Get(Store.SceneFor(Key), "parallax", 35) == 0) return; wasOver = over;
            Func<double, double> c = v => Math.Max(-1, Math.Min(1, v));
            Post(new { t = "mouse", x = Math.Round(c((p.X - Area.X) * 2.0 / Area.Width - 1), 3), y = Math.Round(c((p.Y - Area.Y) * 2.0 / Area.Height - 1), 3), d = d, h = over });
        }
        public bool Running { get { return running == true; } }
        public bool WantsStats { get { return Running && Store.Get(Store.Child(Store.SceneFor(Key), "stats"), "on", false); } }
        public bool WantsSound { get { if (!Running || App.HideWidgets) return false; var s = Store.SceneFor(Key); return s.ContainsKey("viz") && Store.Get(Store.Child(s, "viz"), "on", false) || Shows("np"); } }
        public bool Lost { get { return IsDisposed || !IsHandleCreated || !Native.IsWindow(Handle); } }
        protected override void Dispose(bool d) { try { if (d) web.Dispose(); } catch { } base.Dispose(d); }
    }

    class SettingsWindow : Form
    {
        readonly WebView2 web = new WebView2(); readonly App app; bool ready;
        public SettingsWindow(App a)
        {
            app = a; Text = "Lunar Wall"; Icon = a.AppIcon; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(22, 29, 77);
            var wa = Screen.PrimaryScreen.WorkingArea; float k; using (var g = CreateGraphics()) k = g.DpiX / 96f;
            Size = new Size(Math.Min((int)(1280 * k), wa.Width - 40), Math.Min((int)(820 * k), wa.Height - 40)); MinimumSize = new Size(Math.Min((int)(860 * k), wa.Width - 40), Math.Min((int)(560 * k), wa.Height - 40));
            web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; web.AllowExternalDrop = false; Controls.Add(web); Load += async delegate { await Open(); };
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
            var mons = Screen.AllScreens.OrderByDescending(s => s.Primary).Select(s => new { key = Wall.KeyOf(s), n = Screens.Number(s), x = s.Bounds.X, y = s.Bounds.Y, w = s.Bounds.Width, h = s.Bounds.Height, primary = s.Primary }).ToArray();
            Send(new { t = "init", config = Store.Config, monitors = mons, startup = Startup.On, fonts = app.Fonts(), version = typeof(App).Assembly.GetName().Version.ToString(2), sound = app.SoundState, discordId = Discord.BuiltIn != "", check = app.LastCheck, gpus = Gpu.Choices }); app.Greet();
        }
        public void Audio(object m) { try { if (ready && !IsDisposed && Visible && WindowState != FormWindowState.Minimized) Send(m); } catch (Exception e) { Log.Write(e.Message); } }
        void Send(object m) { web.CoreWebView2.PostWebMessageAsString(Store.Json(m)); }
        void Got(object s, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!Web.Ours(e.Source)) return; var m = Store.Parse(e.TryGetWebMessageAsString());
            switch (Store.Get(m, "t", ""))
            {
                case "ready": ready = true; Init(); break;
                case "save": var c = m["config"] as Dictionary<string, object>; if (c != null) { var trusted = Shortcuts.List; foreach (var k in new[] { "miniAt", "moonAt" }) { object at; if (Store.Config.TryGetValue(k, out at)) c[k] = at; else c.Remove(k); } Store.Config = c; Shortcuts.Guard(trusted); Store.CleanMedia(); Store.Save(); app.Push(); } break;
                case "open": App.OpenLink(Store.Get(m, "what", "")); break;
                case "restart": BeginInvoke(new Action(app.Restart)); break;
                case "next": app.Next(); break;
                case "identify": NumberCard.ShowAll(); break;
                case "song": var act = Store.Get(m, "act", ""); var song = Store.Get(m, "id", ""); var on = Store.Get(m, "on", false); BeginInvoke(new Action(delegate { app.Song(act, song, on); })); break;
                case "check": BeginInvoke(new Action(app.StartCheck)); break;
                case "startup": Startup.On = Store.Get(m, "on", false); break;
                case "pick":   // open the file window after this event finishes, or the web view would lock up
                    var kind = Store.Get(m, "kind", "image");
                    if (kind == "app" || kind == "icon") { BeginInvoke(new Action(delegate { app.PickShortcut(this, kind, Store.Get(m, "id", "")); })); break; }
                    BeginInvoke(new Action(delegate { var u = App.PickFile(this, kind); if (u != null) Send(new { t = "picked", kind = kind, url = u }); })); break;
            }
        }
        protected override void Dispose(bool d) { try { if (d) web.Dispose(); } catch { } base.Dispose(d); }
    }

    class App : ApplicationContext
    {
        readonly NotifyIcon tray = new NotifyIcon(); readonly List<Wall> walls = new List<Wall>(); readonly Hotkey hotkey; readonly Control ui = new Control();
        readonly System.Windows.Forms.Timer second = new System.Windows.Forms.Timer { Interval = 1000 }, mouse = new System.Windows.Forms.Timer { Interval = 33 };
        readonly RegisteredWaitHandle waiter; SettingsWindow settings; public readonly Icon AppIcon; bool frozen, locked, asleep, rebuild = true; int rebuildIn, tries, ticks, turn; Point lastPoint; DateTime changed = DateTime.Now; string slot = ""; readonly Random dice = new Random(); object fonts; ulong idle, total; static bool warned; public static bool HideWidgets; bool streaming, byObs, obsWas; Sound sound; int waitingBars; Media media; Dictionary<string, object> nowPlaying; DateTime heartUntil; string trayKey = ""; Focus focus; readonly Meter own = new Meter(); Meter check; int checkFor, checkRuns; double checkCpu, checkGpu, checkMemory; bool sampling, wasDown; public object LastCheck; Mini mini; Moon moon; Discord discord; string discordState = "off";

        public App(EventWaitHandle open, bool startup)
        {
            Store.Load(); Songs.Load(); ui.CreateControl(); var force = ui.Handle; AppIcon = MakeIcon();
            tray.Icon = AppIcon; tray.Text = "Lunar Wall"; tray.Visible = true; tray.ContextMenuStrip = new ContextMenuStrip(); tray.ContextMenuStrip.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { BuildMenu(); e.Cancel = false; }; BuildMenu();
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenSettings(); };
            waiter = ThreadPool.RegisterWaitForSingleObject(open, delegate { try { ui.BeginInvoke(new Action(OpenSettings)); } catch { } }, null, -1, false);
            hotkey = new Hotkey(delegate { Freeze(!frozen); }, delegate { byObs = false; Stream(!streaming); }, delegate { Rebuild(1); }, Heart, delegate { Pin(!Pinned); }, delegate { if (moon != null && moon.Visible) moon.Toggle(); });
            SystemEvents.DisplaySettingsChanged += OnDisplay; SystemEvents.SessionSwitch += OnSession; SystemEvents.PowerModeChanged += OnPower;
            second.Tick += delegate { Tick(); }; second.Start(); mouse.Tick += delegate { var p = Cursor.Position; bool clicks = walls.Any(w => w.Clicks); if (clicks) WatchClick(p); else wasDown = true; if (p == lastPoint) return; lastPoint = p; bool desk = (clicks || walls.Any(w => w.Wipes)) && Desktop.Under(p); foreach (var w in walls) w.Mouse(p, desk); }; mouse.Start();
            try { Startup.Repair(); } catch (Exception e) { Log.Write(e); }
            focus = new Focus(Notify); Wall.OnAct = Act; Wall.OnReady = w => { w.Post(focus.State); w.Post(Songs.State); if (nowPlaying != null) w.Post(nowPlaying); };
            Extras(); Tick();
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
        /// <summary>Closes and opens again with settings showing. The graphics chip can only change this way.</summary>
        public void Restart()
        {
            try { Store.Save(); Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--again") { UseShellExecute = false }); } catch (Exception e) { Log.Write(e); return; }
            ExitThread();
        }
        void OnDisplay(object s, EventArgs e) { ui.BeginInvoke(new Action(delegate { Rebuild(2); Extras(); if (moon != null) moon.Rescan(); })); }
        void OnSession(object s, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionLock) locked = true; if (e.Reason == SessionSwitchReason.SessionUnlock) locked = false; }
        void OnPower(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Suspend) asleep = true; if (e.Mode == PowerModes.Resume) asleep = false; }
        void Rebuild(int seconds) { rebuild = true; rebuildIn = seconds; }

        void Tick()
        {
            ticks++; bool free = !HideWidgets && !locked && !asleep; if (mini != null) mini.Beat(free); if (moon != null) moon.Beat(free);
            // Explorer restarted, a screen changed, or the web engine crashed: put everything back.
            if (!rebuild && (!Desktop.Alive || walls.Any(w => w.Failed || w.Lost))) { Rebuild(Math.Min(60, 1 + tries * 3)); tries++; }
            if (rebuild) { if (rebuildIn-- > 0) return; Build(); return; }
            if (ticks % 120 == 0) tries = 0;
            var bat = SystemInformation.PowerStatus; bool stop = frozen || streaming && StreamFlag("freeze", true) || Store.Flag("pauseBattery", false) && bat.PowerLineStatus == PowerLineStatus.Offline;
            var cover = Coverage.Check(walls.Select(w => w.Area).ToArray()); bool game = Store.Flag("pauseGame", true) && cover.Game;
            // While you use the settings window, its preview does the moving: no need to draw everything twice.
            bool editing = settings != null && settings.IsHandleCreated && settings.WindowState != FormWindowState.Minimized && Native.GetForegroundWindow() == settings.Handle; var at = editing ? settings.Bounds : Rectangle.Empty;
            for (int i = 0; i < walls.Count; i++)
            {
                bool hidden = locked || asleep || Store.Flag("pauseCovered", true) && cover.Covered[i];
                walls[i].Update(!(stop || hidden || game || editing && at.IntersectsWith(walls[i].Area)), hidden);
            }
            if (ticks % 5 == 0) WatchObs();
            bool hear = walls.Any(w => w.WantsSound) || settings != null && AnyScene("viz", "np");
            if (hear && sound == null) sound = new Sound(Bars, SoundChanged); if (sound != null) sound.Wanted = hear;
            bool song = mini != null || walls.Any(w => w.WantsMedia) || settings != null && AnyScene("np"), slow = Songs.Track || discord != null; if ((song || slow) && media == null) media = new Media(SongChanged) { SongsOnly = SongsOnly }; if (media != null) { media.Wanted = song; media.Watching = slow; media.SongsOnly = SongsOnly; } if (Songs.Tick()) ShowSongs();
            if (focus.Tick()) ShowFocus();
            if (check != null) CheckStep(); else if (ticks % 3 == 0 && walls.Any(w => w.WantsOwn)) SampleOwn();
            if (!frozen && !streaming && !locked && !asleep && settings == null) Cycle();
            if (ticks % 2 == 0 && walls.Any(w => w.WantsStats)) SendStats(bat);
        }
        void Build()
        {
            foreach (var w in walls) try { w.Dispose(); } catch (Exception e) { Log.Write(e); }
            walls.Clear(); if (!Desktop.Find()) { rebuildIn = 1; return; }   // at sign-in the desktop may not exist yet: keep trying
            rebuild = false; foreach (var s in Screen.AllScreens.Where(Screens.On)) { var w = new Wall(s); walls.Add(w); w.Start(); }
            if (settings != null) settings.Init();
        }
        /// <summary>Adds or removes the wallpaper of a screen that was just switched on or off.</summary>
        void SyncWalls()
        {
            if (rebuild) return; var want = Screen.AllScreens.Where(Screens.On).ToList(); var gone = walls.Where(w => !want.Any(s => Wall.KeyOf(s) == w.Key)).ToList();
            foreach (var w in gone) { walls.Remove(w); try { w.Dispose(); } catch (Exception e) { Log.Write(e); } } if (gone.Count > 0) Native.SystemParametersInfo(20, 0, null, 1);
            foreach (var s in want) if (!walls.Any(w => w.Key == Wall.KeyOf(s))) { var w = new Wall(s); walls.Add(w); w.Start(); }
        }
        public string SoundState = "";
        void SoundChanged(string state) { try { ui.BeginInvoke(new Action(delegate { SoundState = state; if (settings != null) settings.Audio(new { t = "sound", state = state }); })); } catch { } }
        /// <summary>Called on the sound thread. If the screen is still busy with the last bars, skip these.</summary>
        void Bars(int[] bars)
        {
            if (Interlocked.Exchange(ref waitingBars, 1) == 1) return;
            try { ui.BeginInvoke(new Action(delegate { waitingBars = 0; var m = new { t = "audio", b = bars }; foreach (var w in walls) if (w.WantsSound) w.Post(m); if (settings != null) settings.Audio(m); })); } catch { waitingBars = 0; }
        }

        static bool AnyScene(params string[] widgets) { return Store.Scenes().Any(s => widgets.Any(k => s.ContainsKey(k) && Store.Get(Store.Child(s, k), "on", false))); }

        // ---- widgets with buttons ----
        /// <summary>The wallpaper sits under the icons and gets no clicks itself. While a widget has buttons, this notices a left click on the empty desktop.</summary>
        void WatchClick(Point p)
        {
            int k = Native.GetAsyncKeyState(SystemInformation.MouseButtonsSwapped ? 2 : 1); bool down = (k & 0x8000) != 0, pressed = !wasDown && (down || (k & 1) != 0); wasDown = down;
            if (pressed && Desktop.Under(p)) foreach (var w in walls) if (w.Clicks) w.Press(p);
        }
        /// <summary>Everything a page may ask for. Anything else is ignored.</summary>
        void Act(Dictionary<string, object> m)
        {
            try
            {
                var id = Store.Get(m, "id", "");
                switch (Store.Get(m, "act", ""))
                {
                    case "play": case "next": case "prev": case "seek": if (media != null) media.Order(Store.Get(m, "act", ""), Store.Get(m, "v", 0.0)); break;
                    case "todo": Todo.Toggle(id); Changed(); break;
                    case "todo-add": var text = Todo.Ask(Cursor.Position); if (text.Trim() != "") { Todo.Add(text); Changed(); } break;
                    case "todo-clear": Todo.Clear(); Changed(); break;
                    case "focus": focus.Toggle(); ShowFocus(); break;
                    case "focus-skip": focus.Skip(); ShowFocus(); break;
                    case "focus-reset": focus.Reset(); ShowFocus(); break;
                    case "app": Shortcuts.Open(id); break;
                    case "heart": Love(true); break;
                    case "pin": Pin(!Pinned); break;
                    case "song": Songs.Do("open", id, false); break;
                }
            }
            catch (Exception e) { Log.Write(e); }
        }
        void All(object m) { foreach (var w in walls) w.Post(m); if (settings != null) settings.Audio(m); }
        void ShowFocus() { All(focus.State); }
        void SongChanged(Dictionary<string, object> m) { try { ui.BeginInvoke(new Action(delegate { Songs.Now(m); nowPlaying = m; All(m); if (mini != null) mini.Song(m, Songs.Name, Songs.By); Share(); if (heartUntil > DateTime.Now) { heartUntil = DateTime.MinValue; Love(false); } })); } catch { } }
        void ShowSongs() { All(Songs.State); if (nowPlaying != null) { nowPlaying["loved"] = Songs.IsLoved; if (mini != null) mini.Loved(Songs.IsLoved); if (Store.Get(nowPlaying, "title", "") != "") All(new { t = "loved", on = Songs.IsLoved }); } }
        public void Song(string what, string id, bool on) { try { Songs.Do(what, id, on); if (what != "open") ShowSongs(); } catch (Exception e) { Log.Write(e); } }
        // ---- pinned player and Discord ----
        public static bool Pinned { get { return Store.Get(Store.Child(Store.Config, "mini"), "on", false); } }
        void Pin(bool on) { Store.Child(Store.Config, "mini")["on"] = on; Changed(); Tick(); }
        static bool Sharing { get { return Store.Get(Store.Child(Store.Config, "discord"), "on", false); } }
        /// <summary>Brings the pinned player and the Discord link in line with the settings.</summary>
        void Extras()
        {
            if (!Pinned) { if (mini != null) { mini.Dispose(); mini = null; } }
            else
            {
                bool made = mini == null; if (made) mini = new Mini(MiniAct, p => { Store.Config["miniAt"] = new Dictionary<string, object> { { "x", p.X }, { "y", p.Y } }; Store.Save(); });
                var m = Store.Child(Store.Config, "mini"); var look = Store.Child(Store.Config, "look"); Point? at = null; if (Store.Config.ContainsKey("miniAt")) { var q = Store.Child(Store.Config, "miniAt"); at = new Point(Store.Get(q, "x", 0), Store.Get(q, "y", 0)); }
                mini.Set(Store.Get(m, "size", 100), Store.Get(m, "see", 35), Store.Get(look, "day", DateTime.Now.Hour >= 6 && DateTime.Now.Hour < 18), Store.Get(look, "season", "") == "autumn", at); if (made) AskNow();
            }
            bool soft = Store.Get(Store.Child(Store.Config, "moon"), "soft", false);
            if (!Store.Get(Store.Child(Store.Config, "moon"), "on", false)) { if (moon != null) { moon.Dispose(); moon = null; } }
            else
            {
                bool made = moon == null; if (made) moon = new Moon(MoonAct, p => { Store.Config["moonAt"] = new Dictionary<string, object> { { "x", p.X }, { "y", p.Y } }; Store.Save(); }, Lamps, Active);
                var look = Store.Child(Store.Config, "look"); Point? at = null; if (Store.Config.ContainsKey("moonAt")) { var q = Store.Child(Store.Config, "moonAt"); at = new Point(Store.Get(q, "x", 0), Store.Get(q, "y", 0)); }
                moon.Set(Store.Get(look, "day", DateTime.Now.Hour >= 6 && DateTime.Now.Hour < 18), Store.Get(look, "season", "") == "autumn", at); if (made || soft != moonSoft) moon.Rescan();
            }
            moonSoft = soft;
            if (!Sharing) { if (discord != null) { discord.Dispose(); discord = null; } Linked("off"); return; }
            bool first = discord == null; if (first) discord = new Discord(s => { try { ui.BeginInvoke(new Action(delegate { if (discord != null) Linked(s); })); } catch { } });
            discord.Set(true, Discord.BuiltIn != "" ? Discord.BuiltIn : Store.Get(Store.Child(Store.Config, "discord"), "id", "").Trim()); if (first) AskNow();
        }
        bool moonSoft;
        static List<Lamp> Lamps() { bool soft = Store.Get(Store.Child(Store.Config, "moon"), "soft", false); return Screen.AllScreens.OrderBy(Screens.Number).Select(s => new Lamp { Key = Wall.KeyOf(s), Device = s.DeviceName, Name = "Screen " + Screens.Number(s) + (s.Primary ? " (main)" : ""), Middle = new Point(s.Bounds.X + s.Bounds.Width / 2, s.Bounds.Y + s.Bounds.Height / 2), Soft = soft }).ToList(); }
        IEnumerable<string> Active() { if (Pinned) yield return "pin"; if (frozen) yield return "freeze"; if (streaming) yield return "stream"; }
        /// <summary>The switches in the moon button. They wait until the press is over, because some of them close or hide the moon.</summary>
        void MoonAct(string what)
        {
            ui.BeginInvoke(new Action(delegate
            {
                try
                {
                    switch (what)
                    {
                        case "pin": Pin(!Pinned); break;
                        case "freeze": Freeze(!frozen); break;
                        case "stream": byObs = false; Stream(!streaming); break;
                        case "next": Next(); break;
                        case "snip": Process.Start("ms-screenclip:"); break;      // the same as Windows + Shift + S
                        case "settings": OpenSettings(); break;
                    }
                }
                catch (Exception e) { Log.Write(e); }
            }));
        }
        static bool SongsOnly { get { return Store.Get(Store.Child(Store.Config, "mini"), "songs", true); } }
        void AskNow() { if (media == null) media = new Media(SongChanged) { SongsOnly = SongsOnly }; media.Once(); }
        void MiniAct(string what, double v) { if (what == "close") ui.BeginInvoke(new Action(delegate { Pin(false); })); else Act(new Dictionary<string, object> { { "act", what }, { "v", v } }); }
        void Linked(string s) { if (s == discordState) return; discordState = s; if (settings != null) settings.Audio(new { t = "discord", state = s }); }
        void Share() { if (discord != null && nowPlaying != null) discord.Song(Songs.Name, Songs.By, Store.Get(nowPlaying, "pos", 0.0), Store.Get(nowPlaying, "end", 0.0), Store.Get(nowPlaying, "state", "") == "playing" && Store.Get(nowPlaying, "song", false)); }

        /// <summary>Ctrl+Alt+F8: asks Windows what is playing right now, then keeps it.</summary>
        void Heart() { if (media == null) media = new Media(SongChanged) { SongsOnly = SongsOnly }; heartUntil = DateTime.Now.AddSeconds(8); media.Once(); }
        void Love(bool toggle)
        {
            var r = Songs.Love(toggle); if (r != "none") ShowSongs(); if (toggle || HideWidgets) return;
            tray.ShowBalloonTip(2500, r == "added" ? "Added to your songs" : r == "already" ? "Already in your songs" : "Nothing is playing", r == "none" ? "Play a song, then press Ctrl+Alt+F8 again." : Songs.Name, ToolTipIcon.None);
        }
        public void Greet() { if (settings == null) return; settings.Audio(focus.State); settings.Audio(Songs.State); if (nowPlaying != null) settings.Audio(nowPlaying); settings.Audio(new { t = "discord", state = discordState }); LastCheck = null; }
        void Notify(string title, string text)
        {
            if (HideWidgets) return; if (Store.Get(Store.Child(Store.Config, "focus"), "sound", true)) System.Media.SystemSounds.Asterisk.Play(); tray.ShowBalloonTip(6000, title, text, ToolTipIcon.None);
        }
        public void PickShortcut(IWin32Window owner, string kind, string id)
        {
            try
            {
                using (var d = new OpenFileDialog { Title = kind == "app" ? "Choose an app, game or file" : "Choose a PNG icon", DereferenceLinks = false, Filter = kind == "app" ? "Apps and shortcuts|*.exe;*.lnk;*.url|All files|*.*" : "Pictures|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.ico" })
                {
                    if (kind == "app") d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
                    if (d.ShowDialog(owner) != DialogResult.OK) return; if (!Store.IsLocal(d.FileName)) { MessageBox.Show("Lunar Wall only opens files stored on this PC, for safety.", "Lunar Wall"); return; }
                    if (kind == "app") Shortcuts.Add(d.FileName); else Shortcuts.SetIcon(id, d.FileName); Changed();
                }
            }
            catch (Exception e) { Log.Write(e); MessageBox.Show("That file couldn't be used.\n\n" + e.Message, "Lunar Wall"); }
        }

        // ---- performance ----
        void SampleOwn()
        {
            if (sampling) return; sampling = true; var ids = Web.Processes();
            ThreadPool.QueueUserWorkItem(delegate { try { own.Sample(ids); ui.BeginInvoke(new Action(delegate { sampling = false; if (own.Ready) foreach (var w in walls) if (w.WantsOwn) w.Post(new { t = "own", cpu = own.Cpu, ram = own.Memory, gpu = own.Gpu }); })); } catch (Exception e) { sampling = false; Log.Write(e); } });
        }
        /// <summary>A fair test closes the settings window first, because its live preview uses power too.</summary>
        public void StartCheck()
        {
            if (check != null) return; if (settings != null) settings.Close(); check = new Meter(); checkFor = 0; checkRuns = 0; checkCpu = checkGpu = checkMemory = 0; tray.ShowBalloonTip(4000, "Checking for 20 seconds", "Leave the desktop showing. Settings opens again with the result.", ToolTipIcon.None);
        }
        void CheckStep()
        {
            checkFor++; if (checkFor < 5 || sampling) return; var c = check; bool running = walls.Any(w => w.Running), last = checkFor > 21; sampling = true; var ids = Web.Processes();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { c.Sample(ids); } catch (Exception e) { Log.Write(e); }
                ui.BeginInvoke(new Action(delegate
                {
                    sampling = false; if (check != c) return; if (c.Ready && running) { checkRuns++; checkCpu += c.Cpu; checkMemory += c.Memory; checkGpu += c.Gpu; }
                    if (!last) return; check = null; LastCheck = new { ok = checkRuns > 4, cpu = checkCpu / Math.Max(1, checkRuns), ram = checkMemory / Math.Max(1, checkRuns), gpu = checkGpu / Math.Max(1, checkRuns), at = DateTime.Now.ToString("HH:mm") }; OpenSettings();
                }));
            });
        }

        // ---- stream mode ----
        static bool StreamFlag(string k, bool fallback) { return Store.Global.ContainsKey("stream") ? Store.Get(Store.Child(Store.Global, "stream"), k, fallback) : fallback; }
        void Stream(bool on)
        {
            streaming = on; HideWidgets = on && StreamFlag("hide", true); Label(); Push(); Tick();
        }
        void WatchObs()
        {
            if (!StreamFlag("obs", false)) { obsWas = false; return; }
            var found = Process.GetProcessesByName("obs64"); bool now = found.Length > 0; foreach (var p in found) p.Dispose();
            if (now && !obsWas && !streaming) { byObs = true; Stream(true); } else if (!now && obsWas && byObs) { byObs = false; Stream(false); } obsWas = now;
        }
        void Label() { tray.Text = streaming ? "Lunar Wall (stream mode)" : frozen ? "Lunar Wall (frozen)" : "Lunar Wall"; }

        /// <summary>The About page can open these and nothing else.</summary>
        public static void OpenLink(string what)
        {
            var home = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                switch (what)
                {
                    case "youtube": Process.Start("https://www.youtube.com/@NEKORINA91"); break;
                    case "source": Process.Start("https://github.com/NEKORINA91/LunarWall"); break;
                    case "issues": Process.Start("https://github.com/NEKORINA91/LunarWall/issues"); break;
                    case "by-pier": Process.Start("https://unsplash.com/@sydneylens"); break;
                    case "photo-pier": Process.Start("https://unsplash.com/photos/ces8_Bo7bhQ"); break;
                    case "by-peaks": Process.Start("https://unsplash.com/@vorosbenisop"); break;
                    case "photo-peaks": Process.Start("https://unsplash.com/photos/yrwpJwDNSHE"); break;
                    case "cc0": Process.Start("https://creativecommons.org/publicdomain/zero/1.0/"); break;
                    case "privacy": Note(Path.Combine(home, "PRIVACY.md")); break;
                    case "security": Note(Path.Combine(home, "SECURITY.md")); break;
                    case "license": Note(Path.Combine(home, "LICENSE")); break;
                    case "folder": Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Store.Dir + "\""); break;
                }
            }
            catch (Exception e) { Log.Write(e); }
        }
        static void Note(string file) { Process.Start(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"" + file + "\""); }

        public object Fonts()
        {
            if (fonts == null) try { using (var f = new InstalledFontCollection()) fonts = f.Families.Select(x => x.Name).Where(n => n != "" && !n.Contains("\"")).ToArray(); } catch (Exception e) { Log.Write(e); fonts = new string[0]; }
            return fonts;
        }

        // ---- changing wallpaper by itself ----
        void Cycle()
        {
            if (!Store.Global.ContainsKey("cycle")) return; var c = Store.Child(Store.Global, "cycle"); if (!Store.Get(c, "on", false)) { slot = ""; changed = DateTime.Now; return; }
            if (Store.Get(c, "mode", "every") == "every") { slot = ""; if (DateTime.Now < changed) changed = DateTime.Now; if ((DateTime.Now - changed).TotalMinutes >= Math.Max(1, Store.Get(c, "every", 30))) Next(); return; }
            object o; if (!c.TryGetValue("times", out o) || !(o is IList)) return;
            var times = ((IList)o).OfType<Dictionary<string, object>>().Select(t => new { At = Store.Get(t, "at", ""), Id = Store.Get(t, "id", "") }).Where(t => t.At.Length == 5).OrderBy(t => t.At, StringComparer.Ordinal).ToList(); if (times.Count == 0) return;
            var now = DateTime.Now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture); var due = times.LastOrDefault(t => string.CompareOrdinal(t.At, now) <= 0) ?? times[times.Count - 1];   // before the first time, yesterday's last one still counts
            var id = due.At + due.Id; if (id == slot) return; slot = id; foreach (var s in Screens.Cycling()) Apply(s, due.Id); Switched();
        }
        bool Apply(Dictionary<string, object> s, string id)
        {
            if (!id.StartsWith("scene:")) return Store.Use(s, id);
            var p = Scenes.FirstOrDefault(x => x[0] == id.Substring(6)); if (p == null) return false; s["save"] = ""; s["type"] = "scene"; s["scene"] = p[0]; s["weather"] = Weather(p[2]); return true;
        }
        static string Current(Dictionary<string, object> s) { var id = Store.Get(s, "save", ""); return id != "" ? id : "scene:" + Store.Get(s, "scene", "pier"); }
        public void Next()
        {
            changed = DateTime.Now; var c = Store.Child(Store.Global, "cycle"); var what = Store.Get(c, "what", "saves"); var ids = new List<string>();
            if (what != "saves") ids.AddRange(Scenes.Select(x => "scene:" + x[0])); if (what != "scenes") ids.AddRange(Store.Saves().Where(Store.Usable).Select(x => Store.Get(x, "id", "")));
            if (ids.Count == 0) return; bool random = Store.Get(c, "order", "order") == "shuffle"; var list = Screens.Cycling(); if (list.Count == 0) return; if (list.Count == 1 && ids.Count == 1 && Current(list[0]) == ids[0]) return;
            foreach (var s in list)
            {
                int at = ids.IndexOf(Current(s)); if (at < 0) at = turn++ % ids.Count - 1;
                Apply(s, ids[random && ids.Count > 1 ? (Math.Max(at, 0) + (at < 0 ? 0 : 1) + dice.Next(ids.Count - 1)) % ids.Count : (at + 1) % ids.Count]);
            }
            Switched();
        }
        void Switched() { Store.Save(); foreach (var w in walls) w.Send(true); if (settings != null) settings.Init(); }
        public void Push() { HideWidgets = streaming && StreamFlag("hide", true); SyncWalls(); foreach (var w in walls) w.Send(); if (focus != null) ShowFocus(); Extras(); }
        void Changed() { Store.Save(); Push(); if (settings != null) settings.Init(); }
        void Freeze(bool on) { frozen = on; Label(); Tick(); }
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
        static readonly string[][] Scenes = { new[] { "pier", "Sunset Pier", "mist:20" }, new[] { "peaks", "Snowy Peaks", "snow:30,mist:20" } };
        static readonly string[][] Kinds = { new[] { "sun", "Sunny" }, new[] { "mist", "Mist" }, new[] { "fog", "Fog" }, new[] { "rain", "Rain" }, new[] { "storm", "Lightning" }, new[] { "snow", "Snow" }, new[] { "petals", "Sakura petals" }, new[] { "leaves", "Autumn leaves" } };
        static Dictionary<string, object> Weather(string spec) { var d = Kinds.ToDictionary(k => k[0], k => (object)0); foreach (var p in spec.Split(',')) if (p != "") d[p.Split(':')[0]] = int.Parse(p.Split(':')[1]); return d; }
        static ToolStripMenuItem Item(string text, bool on, Action act) { var i = new ToolStripMenuItem(text) { Checked = on }; i.Click += delegate { try { act(); } catch (Exception e) { Log.Write(e); } }; return i; }
        /// <summary>What a quick change applies to: the shared look, or only the screen chosen in the menu.</summary>
        List<Dictionary<string, object>> Targets()
        {
            if (Store.Flag("sameAll", true)) return Store.Scenes(); if (trayKey == "*") return Screen.AllScreens.OrderByDescending(s => s.Primary).Select(s => Store.OwnScene(Wall.KeyOf(s))).ToList();
            var t = Screen.AllScreens.FirstOrDefault(s => Wall.KeyOf(s) == trayKey) ?? Screen.PrimaryScreen; return new List<Dictionary<string, object>> { Store.OwnScene(Wall.KeyOf(t)) };
        }
        void Each(Action<Dictionary<string, object>> f) { foreach (var s in Targets()) { f(s); Store.Sync(s); } Changed(); }
        static string NameOf(string url) { try { return Path.GetFileNameWithoutExtension(new Uri(url).LocalPath); } catch { return "My wallpaper"; } }
        void EachNew(Action<Dictionary<string, object>> f, string name) { string id = null; foreach (var s in Targets()) { f(s); if (id == null) { Store.Keep(s, name); id = Store.Get(s, "save", ""); } else s["save"] = id; } Changed(); }
        void BuildMenu()
        {
            var m = tray.ContextMenuStrip.Items; while (m.Count > 0) m[0].Dispose();
            var now = Targets()[0]; string type = Store.Get(now, "type", "scene"), id = Store.Get(now, "scene", "pier");
            var w = now.ContainsKey("weather") ? Store.Child(now, "weather") : Weather("mist:20");
            m.Add(Item("Stream mode (Ctrl+Alt+F10)", streaming, delegate { byObs = false; Stream(!streaming); })); m.Add(Item("Freeze (Ctrl+Alt+F9)", frozen, delegate { Freeze(!frozen); })); m.Add(Item("Pin the music player (Ctrl+Alt+F7)", Pinned, delegate { Pin(!Pinned); })); bool mo = Store.Get(Store.Child(Store.Config, "moon"), "on", false); m.Add(Item("Moon button", mo, delegate { Store.Child(Store.Config, "moon")["on"] = !mo; Changed(); Tick(); })); if (Sharing) m.Add(Item("Show my music on Discord", true, delegate { Store.Child(Store.Config, "discord")["on"] = false; Changed(); })); m.Add(new ToolStripSeparator());
            if (!Store.Flag("sameAll", true) && Screen.AllScreens.Length > 1)
            {
                var on = Screen.AllScreens.FirstOrDefault(s => Wall.KeyOf(s) == trayKey) ?? Screen.PrimaryScreen; var pick = new ToolStripMenuItem(trayKey == "*" ? "Changing: every screen" : "Changing: screen " + Screens.Number(on)); m.Add(pick);
                foreach (var s in Screen.AllScreens.OrderBy(Screens.Number)) { var q = Wall.KeyOf(s); pick.DropDownItems.Add(Item("Screen " + Screens.Number(s) + (s.Primary ? " (main)" : ""), trayKey != "*" && q == Wall.KeyOf(on), delegate { trayKey = q; })); }
                pick.DropDownItems.Add(Item("Every screen", trayKey == "*", delegate { trayKey = "*"; })); m.Add(new ToolStripSeparator());
            }
            var bg = new ToolStripMenuItem("Wallpaper"); m.Add(bg);
            foreach (var s in Scenes) { var q = s; bg.DropDownItems.Add(Item(q[1], type == "scene" && id == q[0] && Store.Get(now, "save", "") == "", delegate { Each(d => { d["save"] = ""; d["type"] = "scene"; d["scene"] = q[0]; d["weather"] = Weather(q[2]); }); })); }
            bg.DropDownItems.Add(new ToolStripSeparator());
            foreach (var k in new[] { "video", "image" }) { var q = k; bg.DropDownItems.Add(Item(q == "video" ? "Choose a video..." : "Choose a photo or GIF...", type == q, delegate { var u = PickFile(null, q); if (u != null) EachNew(d => { if (Store.Get(d, "type", "scene") != "scene" && Store.Get(d, "save", "") == "") Store.Keep(d, NameOf(Store.Get(d, Store.Get(d, "type", "video"), ""))); if (Store.Get(d, "type", "scene") == "scene") d["weather"] = Weather(""); d["type"] = q; d[q] = u; d["zoom"] = 100; foreach (var r in new[] { "trimStart", "trimEnd", "fit", "posX", "posY", "speed", "bright", "contrast", "sat", "hue", "blur", "dim" }) d.Remove(r); }, NameOf(u)); })); }
            var sv = new ToolStripMenuItem("Saved wallpapers"); m.Add(sv); var saved = Store.Saves(); sv.Enabled = saved.Count > 0;
            foreach (var x in saved) { var q = Store.Get(x, "id", ""); var it = Item(Store.Get(x, "name", "Wallpaper").Replace("&", "&&"), Store.Get(now, "save", "") == q, delegate { foreach (var d in Targets()) Store.Use(d, q); Changed(); }); it.Enabled = Store.Usable(x); sv.DropDownItems.Add(it); }
            m.Add(Item("Next wallpaper", false, Next)); bool cy = Store.Global.ContainsKey("cycle") && Store.Get(Store.Child(Store.Global, "cycle"), "on", false); m.Add(Item("Change by itself", cy, delegate { Store.Child(Store.Global, "cycle")["on"] = !cy; changed = DateTime.Now; Changed(); }));
            if (type != "scene") { bool en = Store.Get(Store.Child(now, "enh"), "on", false); m.Add(Item("Enhance quality", en, delegate { Each(d => Store.Child(d, "enh")["on"] = !en); })); }
            var we = new ToolStripMenuItem("Weather"); m.Add(we); we.DropDownItems.Add(Item("Clear", w.Values.All(v => Convert.ToDouble(v) == 0), delegate { Each(d => d["weather"] = Weather("")); })); we.DropDownItems.Add(new ToolStripSeparator());
            foreach (var k in Kinds) { var q = k[0]; bool on = Store.Get(w, q, 0.0) > 0; we.DropDownItems.Add(Item(k[1], on, delegate { Each(d => { if (!d.ContainsKey("weather")) d["weather"] = Weather("mist:20"); var x = Store.Child(d, "weather"); x[q] = on ? 0 : 55; if (q == "storm" && !on && Store.Get(x, "rain", 0.0) == 0) x["rain"] = 55; }); })); }
            bool gl = now.ContainsKey("glass") && Store.Get(Store.Child(now, "glass"), "on", false); m.Add(Item("Foggy window", gl, delegate { Each(d => Store.Child(d, "glass")["on"] = !gl); }));
            var wi = new ToolStripMenuItem("Widgets"); m.Add(wi);
            foreach (var k in new[] { new[] { "clock", "Clock" }, new[] { "calendar", "Calendar" }, new[] { "stats", "PC monitor" }, new[] { "viz", "Music visualizer" }, new[] { "np", "Now playing" }, new[] { "songs", "My songs" }, new[] { "todo", "To-do list" }, new[] { "focus", "Focus timer" }, new[] { "apps", "Shortcuts" } }) { var q = k[0]; bool on = now.ContainsKey(q) ? Store.Get(Store.Child(now, q), "on", q == "clock" || q == "calendar") : q == "clock" || q == "calendar"; if (q == "np" && Pinned) on = false; wi.DropDownItems.Add(Item(k[1], on, delegate { if (q == "np") Store.Child(Store.Config, "mini")["on"] = false; Each(d => Store.Child(d, q)["on"] = !on); })); }
            var fps = new ToolStripMenuItem("Frame rate"); m.Add(fps); int cur = Store.Get(Store.Global, "fps", 30);
            foreach (var f in new[] { 15, 24, 30, 60 }) { var q = f; fps.DropDownItems.Add(Item(q + " fps", cur == q, delegate { Store.Global["fps"] = q; Changed(); })); }
            m.Add(new ToolStripSeparator()); m.Add(Item("Settings...", false, OpenSettings)); bool st = Startup.On; m.Add(Item("Start with Windows", st, delegate { Startup.On = !st; if (settings != null) settings.Init(); }));
            m.Add(Item("Reload wallpaper", false, delegate { Rebuild(0); })); m.Add(new ToolStripSeparator()); m.Add(Item("Exit", false, ExitThread));
        }
        public static string PickFile(IWin32Window owner, string kind)
        {
            using (var d = new OpenFileDialog { Title = kind == "video" ? "Choose a video" : "Choose a picture", Filter = kind == "video" ? "Videos|*.mp4;*.webm;*.m4v;*.mov|All files|*.*" : kind == "char" || kind == "viz" ? "See-through pictures|*.png;*.webp;*.gif|All files|*.*" : "Pictures|*.jpg;*.jpeg;*.png;*.webp;*.gif;*.avif;*.bmp|All files|*.*" })
                            {
                if (d.ShowDialog(owner) != DialogResult.OK) return null; var u = new Uri(d.FileName).AbsoluteUri; if (Store.IsLocal(u)) return u;
                MessageBox.Show("Lunar Wall only opens files stored on this PC, for safety. Copy the file to one of your drives first.", "Lunar Wall"); return null;
            }
        }
        public static void MissingRuntime()
        {
            if (warned) return; warned = true;
            MessageBox.Show("Lunar Wall needs Microsoft Edge WebView2, which normally comes with Windows 11 but wasn't found on this PC.\n\nIt's a free download from Microsoft: search for \"WebView2 Runtime\".", "Lunar Wall");
        }
        static Icon MakeIcon()
        {
            using (var b = new Bitmap(32, 32)) using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent); MoonCard.Moon(g, new RectangleF(2, 2, 27.5f, 27.5f), MiniCard.C("#231f4a"), 2.4f);
                return Icon.FromHandle(b.GetHicon());
            }
        }
        protected override void ExitThreadCore()
        {
            second.Stop(); mouse.Stop(); tray.Visible = false; waiter.Unregister(null); if (sound != null) sound.Dispose(); if (media != null) media.Dispose(); if (mini != null) mini.Dispose(); if (moon != null) moon.Dispose(); if (discord != null) discord.Dispose(); hotkey.Dispose();
            SystemEvents.DisplaySettingsChanged -= OnDisplay; SystemEvents.SessionSwitch -= OnSession; SystemEvents.PowerModeChanged -= OnPower;
            if (settings != null) settings.Close(); foreach (var w in walls) try { w.Dispose(); } catch { }
            Native.SystemParametersInfo(20, 0, null, 1);   // ask Windows to redraw your normal wallpaper
            base.ExitThreadCore();
        }
    }

    /// <summary>Ctrl+Alt+F6 to F10, plus the "taskbar was recreated" message that means Explorer restarted.</summary>
    class Hotkey : NativeWindow, IDisposable
    {
        readonly Action press, stream, explorer, heart, pin, moon; readonly int taskbar = Native.RegisterWindowMessage("TaskbarCreated");
        public Hotkey(Action p, Action s, Action e, Action h, Action n, Action o) { pin = n; moon = o; press = p; stream = s; explorer = e; heart = h; CreateHandle(new CreateParams { ExStyle = 0x80 }); if (!Native.RegisterHotKey(Handle, 1, 0x4003, (int)Keys.F9)) Log.Write("Ctrl+Alt+F9 is used by another app"); if (!Native.RegisterHotKey(Handle, 2, 0x4003, (int)Keys.F10)) Log.Write("Ctrl+Alt+F10 is used by another app"); if (!Native.RegisterHotKey(Handle, 3, 0x4003, (int)Keys.F8)) Log.Write("Ctrl+Alt+F8 is used by another app"); if (!Native.RegisterHotKey(Handle, 4, 0x4003, (int)Keys.F7)) Log.Write("Ctrl+Alt+F7 is used by another app"); if (!Native.RegisterHotKey(Handle, 5, 0x4003, (int)Keys.F6)) Log.Write("Ctrl+Alt+F6 is used by another app"); }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) { int id = m.WParam.ToInt32(); if (id == 5) moon(); else if (id == 4) pin(); else if (id == 3) heart(); else if (id == 2) stream(); else press(); } else if (m.Msg == taskbar) explorer(); base.WndProc(ref m); }
        public void Dispose() { Native.UnregisterHotKey(Handle, 1); Native.UnregisterHotKey(Handle, 2); Native.UnregisterHotKey(Handle, 3); Native.UnregisterHotKey(Handle, 4); Native.UnregisterHotKey(Handle, 5); DestroyHandle(); }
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
        /// <summary>Can you see a game or a full-screen video on this screen? A game in a window counts too. One hidden behind your browser doesn't.</summary>
        public static bool GameOn(Rectangle s)
        {
            bool game = false; var name = new StringBuilder(64); var front = Native.GetForegroundWindow(); uint me = (uint)Process.GetCurrentProcess().Id;
            Native.EnumWindows(delegate(IntPtr h, IntPtr p)     // from the top window down
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true; long ex = Native.GetWindowLongPtr(h, -20).ToInt64(); if (h != front && (ex & (0x20 | 0x80 | 0x08000000)) != 0) return true;
                int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true; Native.RECT q; if (!Native.GetWindowRect(h, out q)) return true; uint pid; Native.GetWindowThreadProcessId(h, out pid); if (pid == me) return true;
                if (q.L < s.Right && q.R > s.Left && q.T < s.Bottom && q.B > s.Top && q.R - q.L > 200 && q.B - q.T > 150 && Games.Is(h, pid)) { game = true; return false; }
                bool max = Native.IsZoomed(h), full = q.L <= s.Left && q.T <= s.Top && q.R >= s.Right && q.B >= s.Bottom; if (!full && !(max && s.Contains((q.L + q.R) / 2, (q.T + q.B) / 2))) return true;
                name.Clear(); Native.GetClassName(h, name, 64); var c = name.ToString(); if (c == "Shell_TrayWnd" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow") return true; game = full && !max && c != "Progman" && c != "WorkerW"; return false;
            }, IntPtr.Zero);
            return game;
        }
    }

    /// <summary>Tells games from other windows without ever opening or touching the game. It uses the kind of window,
    /// and Windows' own list of games (the one behind Game Mode and the Xbox Game Bar).</summary>
    static class Games
    {
        static readonly string[] Kinds = { "UnityWndClass", "GLFW30", "SDL_app", "LWJGL", "Valve001", "RiotWindowClass", "Respawn001", "grcWindow", "sgaWindow", "POEWindowClass", "GxWindowClass", "TankWindowClass", "WINDOWSCLIENT", "YYGameMakerYY", "CryENGINE" };
        static readonly string[] Never = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "explorer", "discord", "spotify", "obs64", "code", "lunarwall", "applicationframehost", "steam", "steamwebhelper", "epicgameslauncher", "unrealeditor" };
        class Known { public uint Pid; public string Kind, Exe; }
        static readonly Dictionary<IntPtr, Known> seen = new Dictionary<IntPtr, Known>(); static HashSet<string> listed = new HashSet<string>(); static DateTime read;
        public static bool KindIs(string kind) { return kind.Contains("UnrealWindow") || Kinds.Contains(kind); }
        /// <summary>"D:\Games\Fun\Fun.exe" becomes "fun". Browsers and everyday apps never count, even if Windows listed one by mistake.</summary>
        public static string Short(string path) { var n = path.Substring(path.LastIndexOfAny(new[] { '\\', '/' }) + 1).ToLowerInvariant(); if (n.EndsWith(".exe")) n = n.Substring(0, n.Length - 4); return Never.Contains(n) ? "" : n; }
        public static bool Is(IntPtr h, uint pid)
        {
            Known k; if (!seen.TryGetValue(h, out k) || k.Pid != pid)
            {
                if (seen.Count > 300) seen.Clear(); var name = new StringBuilder(64); Native.GetClassName(h, name, 64); string exe = ""; try { using (var p = Process.GetProcessById((int)pid)) exe = p.ProcessName; } catch { }
                seen[h] = k = new Known { Pid = pid, Kind = name.ToString(), Exe = exe };
            }
            return Game(k.Kind, k.Exe);
        }
        /// <summary>The Steam and Epic windows are built like games, so names that never count are checked first.</summary>
        internal static bool Game(string kind, string exe) { var n = Short(exe); return (n != "" || exe == "") && (KindIs(kind) || n != "" && Listed().Contains(n)); }
        static HashSet<string> Listed()
        {
            if ((DateTime.UtcNow - read).TotalSeconds < 20) return listed; read = DateTime.UtcNow; var r = new HashSet<string>();
            try { using (var all = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children")) if (all != null) foreach (var n in all.GetSubKeyNames()) using (var g = all.OpenSubKey(n)) { var path = g == null ? null : g.GetValue("MatchedExeFullPath") as string; if (!string.IsNullOrEmpty(path)) { var s = Short(path); if (s != "") r.Add(s); } } }
            catch (Exception e) { Log.Write("Games: " + e.Message); }
            return listed = r;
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
        [DllImport("user32")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32")] public static extern short GetAsyncKeyState(int key);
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

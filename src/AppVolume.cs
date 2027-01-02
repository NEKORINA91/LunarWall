// The volume of only the app that plays your music, for the slider in the pinned player.
// It is the same slider Windows has in its volume mixer, so games, calls and the main volume stay as they are.
// A browser has one volume for all its tabs, so every tab in it changes together.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace LunarWall
{
    /// <summary>Works on its own thread, and only when the slider asks for something.</summary>
    class AppVolume : IDisposable
    {
        readonly object key = new object(); readonly AutoResetEvent wake = new AutoResetEvent(false); readonly Action<string, int> tell; volatile bool over; string look, app; int order = -1;      // guarded by key
        public AppVolume(Action<string, int> onRead) { tell = onRead; var t = new Thread(Run) { IsBackground = true, Name = "Music volume" }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
        /// <summary>Asks how loud this app is. The answer is -1 when it has no sound open.</summary>
        public void Look(string id) { lock (key) look = id; wake.Set(); }
        /// <summary>While the slider moves, only its newest place matters.</summary>
        public void Set(string id, int value) { lock (key) { app = id; order = Math.Max(0, Math.Min(100, value)); } wake.Set(); }
        public void Dispose() { over = true; wake.Set(); }

        void Run()
        {
            while (true)
            {
                wake.WaitOne(); if (over) return; string a, l; int v; lock (key) { a = app; v = order; order = -1; l = look; look = null; }
                try { if (v >= 0 && Each(a, v) < 0) tell(a, -1); if (l != null) tell(l, Each(l, -1)); } catch (Exception e) { Log.Write("Music volume: " + e.Message); if (l != null) tell(l, -1); }
                if (v >= 0) Thread.Sleep(25);
            }
        }

        /// <summary>Does this program belong to the player Windows named? Names are only compared, so no program is opened or touched.</summary>
        public static bool Same(string id, string program)
        {
            string i = (id ?? "").ToLowerInvariant(), p = (program ?? "").ToLowerInvariant(); if (i == "" || p == "") return false;
            if (i.EndsWith(".exe")) return i.Substring(i.LastIndexOfAny(new[] { '\\', '/' }) + 1) == p + ".exe";
            if (Regex.IsMatch(i, "^[0-9a-f]{15,16}$")) return p == "firefox";                                   // Firefox uses a number instead of its name
            if (i.Contains("microsoft.zune")) return p == "microsoft.media.player";                             // Windows' own Media Player
            if (Regex.IsMatch(i, @"^[\w-]+(\.[\w-]+)+-[0-9a-f]{8}_")) return p == "msedge";                     // a website installed as an app from Edge
            if (p != "app" && Regex.Split(i, "[^a-z0-9]+").Any(t => t == p || p.Length >= 5 && t.StartsWith(p))) return true;
            string q = Regex.Replace(p, "[^a-z0-9]", ""); return q.Length >= 7 && Regex.Replace(i, "[^a-z0-9]", "").Contains(q);
        }

        static Guid me = new Guid("7a0f2f0e-58a5-4e5c-9a35-6c1b7c1c9b92");
        /// <summary>Reads the volume, or sets it when v is 0 or more, on every output this app plays to. Returns -1 if it isn't there.</summary>
        static int Each(string id, int v)
        {
            int r = -1; bool live = false; var old = new List<object>(); IntPtr p = IntPtr.Zero;
            try
            {
                var en = new MMDeviceEnumerator(); old.Add(en); if (((IMMDeviceEnumerator)en).EnumAudioEndpoints(0, 1, out p) < 0 || p == IntPtr.Zero) return -1;       // outputs only, never the microphone
                var all = (IMMDeviceCollection)Marshal.GetObjectForIUnknown(p); old.Add(all); uint n; if (all.GetCount(out n) < 0) return -1;
                for (uint d = 0; d < n; d++)
                {
                    IMMDevice device; if (all.Item(d, out device) < 0) continue; old.Add(device); object o; var iid = typeof(IAudioSessionManager2).GUID; if (device.Activate(ref iid, 23, IntPtr.Zero, out o) < 0) continue; old.Add(o);
                    IAudioSessionEnumerator list; if (((IAudioSessionManager2)o).GetSessionEnumerator(out list) < 0) continue; old.Add(list); int count; if (list.GetCount(out count) < 0) continue;
                    for (int i = 0; i < count; i++)
                    {
                        object s; if (list.GetSession(i, out s) < 0) continue; old.Add(s); var c = (IAudioSessionControl2)s; uint pid; int state; if (c.GetProcessId(out pid) < 0 || pid == 0 || c.GetState(out state) < 0 || state == 2) continue;
                        string name; try { using (var q = Process.GetProcessById((int)pid)) name = q.ProcessName; } catch { continue; } if (!Same(id, name)) continue;
                        var volume = (ISimpleAudioVolume)s;
                        if (v >= 0) { if (volume.SetMasterVolume(v / 100f, ref me) >= 0) r = v; bool quiet; if (v > 0 && volume.GetMute(out quiet) >= 0 && quiet) volume.SetMute(false, ref me); continue; }
                        float f; bool m; if (live || volume.GetMasterVolume(out f) < 0) continue; r = volume.GetMute(out m) >= 0 && m ? 0 : (int)Math.Round(f * 100); live = state == 1;       // the one you hear right now counts
                    }
                }
                return r;
            }
            finally { old.Reverse(); foreach (var o in old) if (o != null) Marshal.ReleaseComObject(o); if (p != IntPtr.Zero) Marshal.Release(p); }
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IMMDevice d); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2 { [PreserveSig] int GetAudioSessionControl(IntPtr id, int flags, out IntPtr c); [PreserveSig] int GetSimpleAudioVolume(IntPtr id, int flags, out IntPtr v); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            [PreserveSig] int GetState(out int s); [PreserveSig] int GetDisplayName(out IntPtr s); [PreserveSig] int SetDisplayName(IntPtr s, IntPtr who); [PreserveSig] int GetIconPath(out IntPtr s); [PreserveSig] int SetIconPath(IntPtr s, IntPtr who);
            [PreserveSig] int GetGroupingParam(out Guid g); [PreserveSig] int SetGroupingParam(IntPtr g, IntPtr who); [PreserveSig] int RegisterAudioSessionNotification(IntPtr n); [PreserveSig] int UnregisterAudioSessionNotification(IntPtr n);
            [PreserveSig] int GetSessionIdentifier(out IntPtr s); [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr s); [PreserveSig] int GetProcessId(out uint pid);
        }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISimpleAudioVolume { [PreserveSig] int SetMasterVolume(float v, ref Guid who); [PreserveSig] int GetMasterVolume(out float v); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool on, ref Guid who); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool on); }
    }
}

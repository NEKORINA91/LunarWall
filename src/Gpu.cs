// Which graphics chip draws the wallpaper. Laptops often have two: a small one that saves battery and a fast one for games.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LunarWall
{
    static class Gpu
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Desc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
            public uint Vendor, Device, SubSys, Revision; public UIntPtr Video, System, Shared; public uint Low; public int High; public uint Flags;
        }
        public class Chip { public string Name; public string Id; }

        [DllImport("dxgi", ExactSpelling = true)] static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ByPreference(IntPtr self, uint index, int preference, ref Guid id, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Describe(IntPtr self, out Desc d);
        static T Method<T>(IntPtr o, int slot) where T : class { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size), typeof(T)) as T; }

        static bool looked; static Chip save, fast;
        /// <summary>Asks Windows for its battery-saving chip and its fastest one. They are the same on most desktop PCs.</summary>
        static void Look()
        {
            if (looked) return; looked = true; var f = IntPtr.Zero;
            try
            {
                var factory6 = new Guid("c1b6694f-ff09-44a9-b03c-77900a0a1d17"); if (CreateDXGIFactory1(ref factory6, out f) != 0 || f == IntPtr.Zero) return;
                save = First(f, 1); fast = First(f, 2);
            }
            catch (Exception e) { save = fast = null; Log.Write("Graphics chips: " + e.Message); }
            finally { if (f != IntPtr.Zero) Marshal.Release(f); }
        }
        static Chip First(IntPtr factory, int preference)
        {
            for (uint i = 0; i < 8; i++)
            {
                IntPtr a; var adapter1 = new Guid("29038f61-3839-4626-91fd-086879011a05");
                if (Method<ByPreference>(factory, 29)(factory, i, preference, ref adapter1, out a) != 0 || a == IntPtr.Zero) return null;     // IDXGIFactory6.EnumAdapterByGpuPreference
                try { Desc d; if (Method<Describe>(a, 10)(a, out d) == 0 && (d.Flags & 2) == 0) return new Chip { Name = (d.Name ?? "").Trim(), Id = d.High + "," + d.Low }; }   // IDXGIAdapter1.GetDesc1, skipping software ones
                finally { Marshal.Release(a); }
            }
            return null;
        }
        static bool Two { get { Look(); return save != null && fast != null && save.Id != fast.Id; } }
        /// <summary>For the settings window: the two names, or nothing when there is no choice to make.</summary>
        public static object Choices { get { return Two ? new { save = save.Name, fast = fast.Name } : null; } }
        /// <summary>The web engine draws everything on one chip, chosen when it starts.</summary>
        public static string Argument
        {
            get
            {
                var want = Store.Get(Store.Global, "gpu", "");
                if ((want == "save" || want == "fast") && Two) return "--use-adapter-luid=" + (want == "save" ? save : fast).Id;
                return "--force_low_power_gpu";
            }
        }
    }
}

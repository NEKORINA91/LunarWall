// Listens to how loud the PC's own sound output is, for the music visualizer.
// Nothing is recorded: each tiny block of sound becomes 48 bar heights and is then overwritten.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace LunarWall
{
    /// <summary>Turns sound samples into bar heights from 0 to 100, low notes first.</summary>
    class Spectrum
    {
        public const int Bars = 48; const int N = 2048;
        readonly float[] ring = new float[N]; readonly double[] re = new double[N], im = new double[N], window = new double[N]; int at; double gain = 0.6;
        public Spectrum() { for (int i = 0; i < N; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1)); }
        public void Add(float s) { ring[at] = s; at = (at + 1) % N; }
        public void Silence(int count) { for (int i = 0; i < Math.Min(count, N); i++) Add(0); }
        public int[] Read(int rate)
        {
            for (int i = 0; i < N; i++) { re[i] = ring[(at + i) % N] * window[i]; im[i] = 0; }
            Transform(); var bars = new int[Bars]; var v = new double[Bars]; double top = 0;
            for (int b = 0; b < Bars; b++)
            {
                double lo = 40 * Math.Pow(350, (double)b / Bars), hi = 40 * Math.Pow(350, (b + 1.0) / Bars);   // 40 Hz to 14 kHz
                double first = lo * N / rate, last = hi * N / rate, peak = 0;
                if (last - first < 1.5) { double mid = (first + last) / 2; int k = (int)mid; peak = Size(k) * (1 - (mid - k)) + Size(k + 1) * (mid - k); }
                else for (int k = (int)Math.Ceiling(first); k <= last && k < N / 2; k++) peak = Math.Max(peak, Size(k));
                double db = 20 * Math.Log10(peak * 4 / N + 1e-9) + b * 0.42;   // high notes are naturally quieter, so lift them a little
                v[b] = Math.Max(0, (db + 62) / 62); top = Math.Max(top, v[b]);
            }
            gain = top > gain ? gain + (top - gain) * 0.3 : Math.Max(0.35, gain - 0.0015);   // follows your volume, so quiet music still moves
            for (int b = 0; b < Bars; b++) bars[b] = (int)Math.Max(0, Math.Min(100, Math.Pow(v[b] / gain, 1.7) * 100));
            return bars;
        }
        double Size(int k) { return Math.Sqrt(re[k] * re[k] + im[k] * im[k]); }
        void Transform()
        {
            for (int i = 1, j = 0; i < N; i++) { int bit = N >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
            for (int len = 2; len <= N; len <<= 1)
            {
                double a = -2 * Math.PI / len, wr = Math.Cos(a), wi = Math.Sin(a);
                for (int i = 0; i < N; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int p = i + k, q = p + len / 2; double xr = re[q] * cr - im[q] * ci, xi = re[q] * ci + im[q] * cr;
                        re[q] = re[p] - xr; im[q] = im[p] - xi; re[p] += xr; im[p] += xi; double n = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = n;
                    }
                }
            }
        }
    }

    /// <summary>Reads the sound going to your speakers or headphones. Never opens the microphone.</summary>
    class Sound : IDisposable
    {
        readonly Action<int[]> onBars; readonly Action<string> onState; readonly Thread thread; volatile bool wanted, over; readonly ManualResetEvent wake = new ManualResetEvent(false);
        public Sound(Action<int[]> bars, Action<string> state) { onBars = bars; onState = state; thread = new Thread(Run) { IsBackground = true, Name = "Visualizer" }; thread.SetApartmentState(ApartmentState.MTA); thread.Start(); }
        public bool Wanted { set { if (wanted == value) return; wanted = value; if (value) wake.Set(); else wake.Reset(); } }
        void Run()
        {
            int fails = 0;
            while (!over)
            {
                wake.WaitOne(); if (over) return;
                try { Listen(); fails = 0; }
                catch (Exception e) { if (fails++ == 0) Log.Write("Visualizer: " + e); onState("error: " + e.Message); }
                if (!over && wanted) Thread.Sleep(Math.Min(10000, 500 + fails * 1500));   // no speakers, or the device changed: try again
            }
        }
        static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
        static string DefaultId(IMMDeviceEnumerator en) { IMMDevice d; string id; if (en.GetDefaultAudioEndpoint(0, 1, out d) < 0) return ""; try { return d.GetId(out id) < 0 ? "" : id; } finally { Marshal.ReleaseComObject(d); } }
        void Listen()
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); IMMDevice device = null; IAudioClient client = null; IAudioCaptureClient capture = null; IntPtr format = IntPtr.Zero; bool started = false;
            try
            {
                Check(en.GetDefaultAudioEndpoint(0, 1, out device)); string id; Check(device.GetId(out id));   // 0 = output only
                object o; var iid = typeof(IAudioClient).GUID; Check(device.Activate(ref iid, 23, IntPtr.Zero, out o)); client = (IAudioClient)o;
                Check(client.GetMixFormat(out format));
                int tag = (ushort)Marshal.ReadInt16(format, 0), channels = Marshal.ReadInt16(format, 2), rate = Marshal.ReadInt32(format, 4), block = Marshal.ReadInt16(format, 12), bits = Marshal.ReadInt16(format, 14);
                if (tag == 0xFFFE) tag = Marshal.ReadInt32(format, 24);   // the real kind is in the extended part
                if (!(tag == 3 && bits == 32) && !(tag == 1 && bits == 16)) throw new NotSupportedException("sound format " + tag + "/" + bits);
                Check(client.Initialize(0, 0x00020000, 2000000, 0, format, IntPtr.Zero));   // shared, listen to the output
                iid = typeof(IAudioCaptureClient).GUID; Check(client.GetService(ref iid, out o)); capture = (IAudioCaptureClient)o; Check(client.Start()); started = true; onState("listening");
                var spectrum = new Spectrum(); var data = new byte[0]; int quiet = 0, rounds = 0;
                while (wanted && !over)
                {
                    Thread.Sleep(33); bool heard = false; uint waiting; Check(capture.GetNextPacketSize(out waiting));
                    while (waiting > 0)
                    {
                        IntPtr p; uint frames, flags; ulong a, b; Check(capture.GetBuffer(out p, out frames, out flags, out a, out b)); int bytes = (int)frames * block;
                        if ((flags & 2) != 0) spectrum.Silence((int)frames);
                        else
                        {
                            if (data.Length < bytes) data = new byte[bytes]; Marshal.Copy(p, data, 0, bytes); heard = true;
                            for (int f = 0; f < frames; f++) { float s = 0; for (int c = 0; c < channels; c++) s += bits == 32 ? BitConverter.ToSingle(data, f * block + c * 4) : BitConverter.ToInt16(data, f * block + c * 2) / 32768f; spectrum.Add(s / channels); }
                        }
                        Check(capture.ReleaseBuffer(frames)); Check(capture.GetNextPacketSize(out waiting));
                    }
                    if (!heard) spectrum.Silence(rate / 30);
                    var bars = spectrum.Read(rate); bool any = false; foreach (var x in bars) if (x > 0) { any = true; break; }
                    quiet = any ? 0 : quiet + 1; if (quiet < 3) onBars(bars);   // when it's silent, send nothing
                    if (++rounds % 90 == 0 && DefaultId(en) != id) return;      // headphones plugged in, for example
                }
            }
            finally
            {
                if (started) client.Stop(); if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
                foreach (var x in new object[] { capture, client, device, en }) if (x != null) Marshal.ReleaseComObject(x);
            }
        }
        public void Dispose() { over = true; wanted = false; wake.Set(); }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr list);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr options, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int mode, int flags, long length, long period, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long normal, out long least);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong position, out ulong time);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}

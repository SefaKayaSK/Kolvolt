using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Kolvolt
{
    /// <summary>A connected PS4 pad: reads it, feeds its virtual Xbox pad and drives rumble and light bar.</summary>
    sealed class Ds4Pad : IDisposable
    {
        // Same order as the console: blue, red, green, pink.
        static readonly int[] defaultColors = { 0x2050FF, 0xFF1818, 0x18E030, 0xFF2090 };

        public readonly string Path;
        public readonly int Slot;
        public readonly bool Bluetooth;
        readonly string id; // the pad's own address, so its colour follows it

        readonly SafeFileHandle handle;
        readonly Native.HidCaps caps;
        readonly Func<VigemClient> bus;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly AutoResetEvent outputChanged = new AutoResetEvent(true);
        readonly Thread reader, writer;

        volatile PadState state;
        volatile bool closed, wantVirtual = true, virtualActive;
        volatile int color; // 0xRRGGBB
        volatile int gameRumble, testRumble; // weak << 8 | strong
        Battery battery;
        bool hasBattery;
        readonly object batteryLock = new object();

        public PadState State { get { return state; } }
        public bool Closed { get { return closed; } }
        public bool VirtualActive { get { return virtualActive; } }
        public bool WantVirtual { get { return wantVirtual; } set { wantVirtual = value; } }

        public int Color
        {
            get { return color; }
            set { color = value; Settings.SetColor(id, value); outputChanged.Set(); }
        }

        public bool TryGetBattery(out Battery b) { lock (batteryLock) { b = battery; return hasBattery; } }

        Ds4Pad(string path, int slot, SafeFileHandle handle, Native.HidCaps caps, Func<VigemClient> bus)
        {
            Path = path; Slot = slot;
            Bluetooth = IsBluetooth(path);
            this.handle = handle; this.caps = caps; this.bus = bus;
            id = ReadId();
            color = Settings.GetColor(id, defaultColors[slot]);
            reader = new Thread(ReadLoop) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Kol " + (slot + 1) };
            writer = new Thread(WriteLoop) { IsBackground = true, Name = "Kol cikis " + (slot + 1) };
            reader.Start();
            writer.Start();
        }

        string ReadId()
        {
            if (Bluetooth)
            {
                var s = new System.Text.StringBuilder(128);
                if (Native.HidD_GetSerialNumberString(handle, s, 256) && s.Length > 0) return s.ToString().ToLowerInvariant();
            }
            else
            {
                var f = new byte[Math.Max((int)caps.FeatureLen, 16)];
                f[0] = 0x12; // holds the Bluetooth address, last byte first
                if (Native.HidD_GetFeature(handle, f, f.Length) && f.Skip(1).Take(6).Any(b => b != 0))
                    return string.Concat(f.Skip(1).Take(6).Reverse().Select(b => b.ToString("x2")));
            }
            return "sira" + (Slot + 1);
        }

        static bool IsBluetooth(string path) { return path.IndexOf("{00001124-", StringComparison.OrdinalIgnoreCase) >= 0; }

        public static bool IsDs4Path(string path)
        {
            string p = path.ToLowerInvariant();
            return p.Contains("054c") && (p.Contains("pid&09cc") || p.Contains("pid&05c4") || p.Contains("pid_09cc") || p.Contains("pid_05c4") || p.Contains("pid_0ba0"));
        }

        public static Ds4Pad TryOpen(string path, int slot, Func<VigemClient> bus)
        {
            // Shared, because Windows itself opens every new pad first and exclusive access is always refused.
            var h = Native.CreateFile(path, Native.GENERIC_RW, Native.SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, Native.FLAG_OVERLAPPED, IntPtr.Zero);

            Native.HidCaps caps;
            if (h.IsInvalid || !Native.TryGetCaps(h, out caps) || caps.UsagePage != 1 || caps.Usage != 5) { h.Dispose(); return null; }
            return new Ds4Pad(path, slot, h, caps, bus);
        }

        /// <summary>Asking for the calibration data makes a Bluetooth pad switch to the long report, which carries the battery.</summary>
        void RequestFullReports()
        {
            foreach (byte id in new byte[] { 0x05, 0x02 })
            {
                var f = new byte[Math.Max((int)caps.FeatureLen, 41)];
                f[0] = id;
                if (Native.HidD_GetFeature(handle, f, f.Length)) return;
            }
        }

        void ReadLoop()
        {
            VirtualPad virt = null;
            VigemClient virtBus = null;
            try
            {
                using (var io = new IoSlot(handle, caps.InputLen))
                {
                    var buf = new byte[caps.InputLen];
                    int silent = 0, requests = 0, nextTry = 0;
                    int nextRequest = Environment.TickCount;
                    while (!stop.WaitOne(0))
                    {
                        int n;
                        var r = io.Read(buf, 1500, stop, out n);
                        if (r == IoResult.Timeout) { if (++silent == 3) return; continue; }
                        if (r != IoResult.Ok) return;
                        silent = 0;

                        PadState s;
                        if (!Ds4Protocol.TryParse(buf, n, Bluetooth, out s)) continue;
                        if (s.HasBattery) lock (batteryLock) { battery = s.Battery; hasBattery = true; }
                        else if (requests < 5 && Environment.TickCount - nextRequest >= 0)
                        {
                            requests++;
                            RequestFullReports();
                            outputChanged.Set();
                            nextRequest = Environment.TickCount + 1000;
                        }
                        state = s;

                        var current = bus();
                        if (virt != null && (!wantVirtual || current != virtBus))
                        {
                            virtualActive = false;
                            virt.Dispose();
                            virt = null;
                            SetGameRumble(0, 0);
                        }
                        if (virt == null && wantVirtual && current != null && Environment.TickCount - nextTry >= 0)
                        {
                            virt = current.Connect(SetGameRumble);
                            virtBus = current;
                            virtualActive = virt != null;
                            nextTry = Environment.TickCount + 3000;
                        }
                        if (virt != null) virt.Send(XboxReport.From(s));
                    }
                }
            }
            finally
            {
                virtualActive = false;
                if (virt != null) virt.Dispose();
                closed = true;
                stop.Set();
            }
        }

        void SetGameRumble(byte weak, byte strong) { gameRumble = weak << 8 | strong; outputChanged.Set(); }

        /// <summary>A short buzz so you can tell which pad is which.</summary>
        public void Buzz()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                testRumble = 0xB4B4; outputChanged.Set();
                Thread.Sleep(400);
                testRumble = 0; outputChanged.Set();
            });
        }

        void WriteLoop()
        {
            using (var io = new IoSlot(handle, Math.Max((int)caps.OutputLen, 78)))
            {
                var signals = new WaitHandle[] { stop, outputChanged };
                while (true)
                {
                    int rumble = gameRumble | testRumble;
                    bool ending = stop.WaitOne(0);
                    if (ending) rumble = 0;
                    int c = color;
                    io.Write(Ds4Protocol.BuildOutput(Bluetooth, caps.OutputLen, (byte)(rumble >> 8), (byte)rumble, (byte)(c >> 16), (byte)(c >> 8), (byte)c), 500);
                    if (ending) return;
                    // The pad stops a long vibration by itself, so refresh it while a game holds it.
                    WaitHandle.WaitAny(signals, rumble != 0 ? 1000 : Timeout.Infinite);
                }
            }
        }

        public void Dispose()
        {
            stop.Set();
            reader.Join();
            writer.Join();
            handle.Dispose();
        }
    }

    /// <summary>Finds pads as they come and go.</summary>
    sealed class PadManager : IDisposable
    {
        const int MaxPads = 4; // a game sees at most four Xbox pads

        readonly List<Ds4Pad> pads = new List<Ds4Pad>();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Thread scanner;
        volatile VigemClient bus;

        public bool DriverReady { get { return bus != null; } }

        public PadManager()
        {
            scanner = new Thread(Scan) { IsBackground = true, Name = "Kol arama" };
            scanner.Start();
        }

        public Ds4Pad[] Pads
        {
            get { lock (pads) return pads.Where(p => !p.Closed && p.State != null).OrderBy(p => p.Slot).ToArray(); }
        }

        void Scan()
        {
            Guid hid;
            Native.HidD_GetHidGuid(out hid);
            do
            {
                if (bus == null) bus = VigemClient.TryOpen();

                List<Ds4Pad> gone;
                lock (pads) { gone = pads.Where(p => p.Closed).ToList(); pads.RemoveAll(p => p.Closed); }
                foreach (var p in gone) p.Dispose();

                foreach (string path in Native.InterfacePaths(hid).Where(Ds4Pad.IsDs4Path))
                {
                    if (stop.WaitOne(0)) return;
                    int slot;
                    lock (pads)
                    {
                        if (pads.Count >= MaxPads || pads.Any(p => p.Path == path)) continue;
                        slot = Enumerable.Range(0, MaxPads).First(i => pads.All(p => p.Slot != i));
                    }
                    var pad = Ds4Pad.TryOpen(path, slot, delegate { return bus; });
                    if (pad != null) lock (pads) pads.Add(pad);
                }
            } while (!stop.WaitOne(1000));
        }

        public void Dispose()
        {
            stop.Set();
            scanner.Join();
            foreach (var p in pads) p.Dispose();
            pads.Clear();
            if (bus != null) bus.Dispose();
        }
    }
}

using System;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Kolvolt
{
    /// <summary>Talks to the installed ViGEmBus driver, which creates the virtual Xbox 360 pads.</summary>
    sealed class VigemClient : IDisposable
    {
        static readonly Guid BusInterface = new Guid("96E42B22-F5E9-42F8-B043-ED0F932F014F");
        const uint PlugIn = 0x2AA004, Unplug = 0x2AA008, CheckVersion = 0x2AA00C, WaitReady = 0x2AA010;
        const int MaxTargets = 16;

        readonly SafeFileHandle handle;
        internal SafeFileHandle Handle { get { return handle; } }

        VigemClient(SafeFileHandle h) { handle = h; }

        public static VigemClient TryOpen()
        {
            foreach (string path in Native.InterfacePaths(BusInterface))
            {
                var h = Native.CreateFile(path, Native.GENERIC_RW, Native.SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, Native.FLAG_OVERLAPPED, IntPtr.Zero);
                if (h.IsInvalid) { h.Dispose(); continue; }
                using (var io = new IoSlot(h, 64))
                    if (io.Ioctl(CheckVersion, Pack(8, 1), false, 2000, null) == IoResult.Ok) return new VigemClient(h);
                h.Dispose();
            }
            return null;
        }

        internal static byte[] Pack(int size, uint second)
        {
            var b = new byte[size];
            BitConverter.GetBytes(size).CopyTo(b, 0);
            BitConverter.GetBytes(second).CopyTo(b, 4);
            return b;
        }

        /// <summary>Plugs in a virtual pad, or returns null when the driver refuses.</summary>
        public VirtualPad Connect(Action<byte, byte> rumble)
        {
            using (var io = new IoSlot(handle, 64))
            {
                for (uint serial = 1; serial <= MaxTargets; serial++)
                {
                    var p = Pack(16, serial);              // target type 0 = wired Xbox 360 pad
                    BitConverter.GetBytes((ushort)0x045E).CopyTo(p, 12);
                    BitConverter.GetBytes((ushort)0x028E).CopyTo(p, 14);
                    if (io.Ioctl(PlugIn, p, true, 5000, null) != IoResult.Ok) continue; // number taken by another program
                    io.Ioctl(WaitReady, Pack(8, serial), true, 5000, null);
                    return new VirtualPad(this, serial, rumble);
                }
            }
            return null;
        }

        internal void Disconnect(uint serial)
        {
            using (var io = new IoSlot(handle, 64)) io.Ioctl(Unplug, Pack(8, serial), false, 2000, null);
        }

        public void Dispose() { handle.Dispose(); }
    }

    sealed class VirtualPad : IDisposable
    {
        const uint Notify = 0x2AE804, Submit = 0x2AA808;

        readonly VigemClient bus;
        readonly uint serial;
        readonly IoSlot io;
        readonly Action<byte, byte> rumble;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Thread listener;
        XboxReport last;
        bool sent;

        internal VirtualPad(VigemClient bus, uint serial, Action<byte, byte> rumble)
        {
            this.bus = bus; this.serial = serial; this.rumble = rumble;
            io = new IoSlot(bus.Handle, 64);
            listener = new Thread(Listen) { IsBackground = true, Name = "Titresim " + serial };
            listener.Start();
        }

        public bool Send(XboxReport r)
        {
            if (sent && r.SameAs(last)) return true;
            var b = VigemClient.Pack(20, serial);
            BitConverter.GetBytes(r.Buttons).CopyTo(b, 8);
            b[10] = r.LT; b[11] = r.RT;
            BitConverter.GetBytes(r.LX).CopyTo(b, 12);
            BitConverter.GetBytes(r.LY).CopyTo(b, 14);
            BitConverter.GetBytes(r.RX).CopyTo(b, 16);
            BitConverter.GetBytes(r.RY).CopyTo(b, 18);
            bool ok = io.Ioctl(Submit, b, false, 1000, null) == IoResult.Ok;
            if (ok) { last = r; sent = true; }
            return ok;
        }

        // The driver answers one waiting request per vibration change, oldest first, and drops changes
        // that find none waiting. Keeping several queued means a quick "stop" is never missed.
        void Listen()
        {
            const int queued = 8;
            var slots = new IoSlot[queued];
            for (int i = 0; i < queued; i++)
            {
                slots[i] = new IoSlot(bus.Handle, 64);
                slots[i].BeginIoctl(Notify, VigemClient.Pack(12, serial), true);
            }
            for (int i = 0; ; i = (i + 1) % queued)
            {
                var b = new byte[12];
                var r = slots[i].EndIoctl(b, true, Timeout.Infinite, stop);
                if (r == IoResult.Ok) rumble(b[9], b[8]);
                else if (r == IoResult.Cancelled || stop.WaitOne(200)) break;
                slots[i].BeginIoctl(Notify, VigemClient.Pack(12, serial), true);
            }
            foreach (var s in slots)
            {
                s.EndIoctl(new byte[12], true, 0, null);
                s.Dispose();
            }
        }

        public void Dispose()
        {
            stop.Set();
            listener.Join();
            bus.Disconnect(serial);
            io.Dispose();
            stop.Dispose();
        }
    }
}

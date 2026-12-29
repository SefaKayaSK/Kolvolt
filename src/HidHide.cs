using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Kolvolt
{
    /// <summary>The questions the HidHide driver answers. Separate so that the logic can be tested without the driver.</summary>
    interface IHideLink : IDisposable
    {
        byte[] Ask(uint code);
        bool Tell(uint code, byte[] data);
    }

    /// <summary>
    /// Uses the optional HidHide driver to hide the PS4 pads from everything but Kolvolt, so that a game sees only
    /// the Xbox pad. Whatever is changed in the driver is put back when Kolvolt closes, or at its next start after a crash.
    /// </summary>
    sealed class Hider
    {
        // CTL_CODE(32769, 2048 + n, METHOD_BUFFERED, FILE_READ_DATA)
        internal const uint GetAllowed = 0x80016000, SetAllowed = 0x80016004, GetHidden = 0x80016008, SetHidden = 0x8001600C,
            GetActive = 0x80016010, SetActive = 0x80016014, AddSession = 0x80016020, ClearSession = 0x80016024;
        const string SwitchedOn = "etkin"; // in the notes: the driver was off and we switched it on

        readonly Func<IHideLink> open;
        readonly string exe;                  // \Device\HarddiskVolumeN\...
        readonly Func<string[]> readNotes;
        readonly Action<string[]> writeNotes; // survives a crash

        string[] current = new string[0];
        bool allowedByUs;
        bool? session; // newer drivers forget our entries by themselves when we exit

        public Hider(Func<IHideLink> open, string exe, Func<string[]> readNotes, Action<string[]> writeNotes)
        {
            this.open = open; this.exe = exe; this.readNotes = readNotes; this.writeNotes = writeNotes;
        }

        /// <summary>Makes exactly these devices hidden by us. Returns false when the driver could not be reached.</summary>
        public bool Sync(ICollection<string> devices)
        {
            var notes = readNotes();
            if (Same(devices, current) && (devices.Count > 0 || notes.Length == 0)) return true;
            using (var link = open())
            {
                if (link == null) return false;
                if (devices.Count > 0 && !Allow(link)) return false; // or we would lock ourselves out too

                if (devices.Count > 0 && session == null) session = link.Tell(AddSession, Pack(devices));
                else if (session == true)
                {
                    link.Tell(ClearSession, new byte[0]);
                    if (devices.Count > 0 && !link.Tell(AddSession, Pack(devices))) return false;
                }

                bool switchedOn = notes.Contains(SwitchedOn);
                var active = link.Ask(GetActive);
                bool isOn = active != null && active.Length > 0 && active[0] != 0;
                if (devices.Count > 0 && !isOn) switchedOn = true;

                var ours = notes.Where(n => n != SwitchedOn).ToArray();
                var answer = link.Ask(GetHidden);
                if (answer == null) return false;
                var others = Unpack(answer).Where(d => !Has(ours, d)).ToList();
                var add = session == true ? new List<string>() : devices.Where(d => !Has(others, d)).ToList();

                writeNotes(add.Concat(switchedOn && devices.Count > 0 ? new[] { SwitchedOn } : new string[0]).ToArray());
                if ((ours.Length > 0 || add.Count > 0) && !link.Tell(SetHidden, Pack(others.Concat(add))))
                {
                    writeNotes(notes);
                    return false;
                }
                if (devices.Count > 0 && !isOn) link.Tell(SetActive, new byte[] { 1 });
                if (devices.Count == 0 && switchedOn) link.Tell(SetActive, new byte[] { 0 });
                if (devices.Count == 0 && allowedByUs) Disallow(link);
                current = devices.ToArray();
                return true;
            }
        }

        bool Allow(IHideLink link)
        {
            var answer = link.Ask(GetAllowed);
            if (answer == null) return false;
            var list = Unpack(answer);
            if (Has(list, exe)) return true;
            allowedByUs = link.Tell(SetAllowed, Pack(list.Concat(new[] { exe })));
            return allowedByUs;
        }

        void Disallow(IHideLink link)
        {
            var answer = link.Ask(GetAllowed);
            if (answer == null) return;
            link.Tell(SetAllowed, Pack(Unpack(answer).Where(p => !p.Equals(exe, StringComparison.OrdinalIgnoreCase))));
            allowedByUs = false;
        }

        static bool Has(IEnumerable<string> list, string s) { return list.Contains(s, StringComparer.OrdinalIgnoreCase); }
        static bool Same(ICollection<string> a, ICollection<string> b) { return a.Count == b.Count && a.All(x => Has(b, x)); }

        internal static byte[] Pack(IEnumerable<string> list) { return Encoding.Unicode.GetBytes(string.Concat(list.Select(s => s + "\0")) + "\0"); }
        internal static List<string> Unpack(byte[] b) { return Encoding.Unicode.GetString(b).Split('\0').Where(s => s.Length > 0).ToList(); }
    }

    /// <summary>The real driver.</summary>
    sealed class HidHideDriver : IHideLink
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] inBuf, int inLen, byte[] outBuf, int outLen, out int n, IntPtr ov);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int QueryDosDevice(string drive, StringBuilder target, int max);

        const string Device = @"\\.\HidHide";
        const uint GenericRead = 0x80000000;
        const int ErrorMoreData = 234, ErrorInsufficientBuffer = 122;

        readonly SafeFileHandle handle;
        HidHideDriver(SafeFileHandle h) { handle = h; }

        /// <summary>Only one program at a time may hold the driver, so this can fail for a moment even when it is installed.</summary>
        static SafeFileHandle Open(out int error)
        {
            var h = Native.CreateFile(Device, GenericRead, Native.SHARE_RW, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            error = h.IsInvalid ? Marshal.GetLastWin32Error() : 0;
            return h;
        }

        public static bool Installed()
        {
            int error;
            Open(out error).Dispose();
            return error != 2 && error != 3; // file or path not found
        }

        public static IHideLink TryOpen()
        {
            int error;
            var h = Open(out error);
            if (error == 0) return new HidHideDriver(h);
            h.Dispose();
            return null;
        }

        public byte[] Ask(uint code)
        {
            var b = new byte[4096];
            while (true)
            {
                int n;
                if (DeviceIoControl(handle, code, null, 0, b, b.Length, out n, IntPtr.Zero)) return b.Take(n).ToArray();
                int error = Marshal.GetLastWin32Error();
                if ((error != ErrorMoreData && error != ErrorInsufficientBuffer) || b.Length > 1 << 20) return null;
                b = new byte[Math.Max(b.Length * 4, n)];
            }
        }

        public bool Tell(uint code, byte[] data)
        {
            int n;
            return DeviceIoControl(handle, code, data, data.Length, null, 0, out n, IntPtr.Zero);
        }

        public void Dispose() { handle.Dispose(); }

        /// <summary>C:\x\y.exe the way the driver writes it: \Device\HarddiskVolume3\x\y.exe</summary>
        public static string KernelPath(string path)
        {
            var sb = new StringBuilder(1024);
            return path.Length > 2 && path[1] == ':' && QueryDosDevice(path.Substring(0, 2), sb, sb.Capacity) > 0 ? sb + path.Substring(2) : path;
        }
    }
}

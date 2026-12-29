using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Windows files come from the Windows folder only, never from a file with the same name next to Kolvolt.exe.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Kolvolt
{
    static class Native
    {
        public const uint GENERIC_RW = 0xC0000000;
        public const uint SHARE_RW = 3;
        public const uint OPEN_EXISTING = 3;
        public const uint FLAG_OVERLAPPED = 0x40000000;
        public const int ERROR_IO_PENDING = 997;

        [DllImport("kernel32.dll")]
        static extern bool SetDefaultDllDirectories(uint folders);

        /// <summary>The same rule for what .NET loads by itself. Has to run before anything else.</summary>
        public static bool TrustOnlySystemFiles()
        {
            const uint system32 = 0x800, addedByProgram = 0x400;
            return SetDefaultDllDirectories(system32 | addedByProgram);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int len, IntPtr read, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int len, IntPtr written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, int inLen, IntPtr outBuf, int outLen, IntPtr ret, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);

        [DllImport("hid.dll")]
        public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)]
        public static extern bool HidD_GetSerialNumberString(SafeFileHandle h, System.Text.StringBuilder text, int bytes);
        [DllImport("hid.dll")]
        static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")]
        static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")]
        static extern int HidP_GetCaps(IntPtr p, out HidCaps c);

        [StructLayout(LayoutKind.Sequential)]
        public struct HidCaps
        {
            public ushort Usage, UsagePage, InputLen, OutputLen, FeatureLen;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)]
            public ushort[] Rest;
        }

        public static bool TryGetCaps(SafeFileHandle h, out HidCaps caps)
        {
            caps = new HidCaps();
            IntPtr p;
            if (!HidD_GetPreparsedData(h, out p)) return false;
            try { return HidP_GetCaps(p, out caps) == 0x00110000; }
            finally { HidD_FreePreparsedData(p); }
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid cls, string id, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_ListW(ref Guid cls, string id, char[] buf, int len, int flags);

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey { public Guid Set; public int Id; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_PropertyW(string path, ref PropertyKey key, out int type, char[] buf, ref int bytes, int flags);

        /// <summary>The device's own name, for example HID\VID_054C&amp;PID_09CC\7&amp;..., or null.</summary>
        public static string InstanceId(string interfacePath)
        {
            var key = new PropertyKey { Set = new Guid("78C34FC8-104A-4ACA-9EA4-524D52996E57"), Id = 256 }; // DEVPKEY_Device_InstanceId
            var buf = new char[512];
            int type, bytes = buf.Length * 2;
            if (CM_Get_Device_Interface_PropertyW(interfacePath, ref key, out type, buf, ref bytes, 0) != 0) return null;
            return new string(buf, 0, bytes / 2).TrimEnd('\0');
        }

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, int flags, System.Text.StringBuilder path, ref int length);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);

        /// <summary>Full path of a running program, or null when Windows does not tell.</summary>
        public static string ProgramPath(int process)
        {
            IntPtr h = OpenProcess(0x1000, false, process); // may only ask for basic facts
            if (h == IntPtr.Zero) return null;
            try
            {
                var s = new System.Text.StringBuilder(1024);
                int n = s.Capacity;
                return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        /// <summary>The program whose window is in front, or null.</summary>
        public static string ForegroundProgram()
        {
            int process;
            IntPtr w = GetForegroundWindow();
            return w != IntPtr.Zero && GetWindowThreadProcessId(w, out process) != 0 ? ProgramPath(process) : null;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo { public int Size; public Rect Screen, Work; public uint Flags; }
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window, out Rect r);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassNameW(IntPtr window, System.Text.StringBuilder name, int max);
        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")]
        static extern int GetWindowLongW(IntPtr window, int index);

        /// <summary>True when the window in front covers a whole screen, as games and full screen videos do.</summary>
        public static bool FullScreenInFront() { return IsFullScreen(GetForegroundWindow()); }

        internal static bool IsFullScreen(IntPtr w)
        {
            const int style = -16, caption = 0xC00000;
            Rect r;
            var m = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (w == IntPtr.Zero || !GetWindowRect(w, out r) || !GetMonitorInfoW(MonitorFromWindow(w, 2), ref m)) return false;
            if (r.Left > m.Screen.Left || r.Top > m.Screen.Top || r.Right < m.Screen.Right || r.Bottom < m.Screen.Bottom) return false;
            var name = new System.Text.StringBuilder(64);
            GetClassNameW(w, name, name.Capacity);
            string c = name.ToString();
            if (c == "Progman" || c == "WorkerW") return false;                             // the desktop itself
            return !(IsZoomed(w) && (GetWindowLongW(w, style) & caption) == caption);         // an ordinary maximized window
        }

        [DllImport("bluetoothapis.dll", SetLastError = true)]
        static extern IntPtr BluetoothFindFirstRadio(ref int size, out IntPtr radio);
        [DllImport("bluetoothapis.dll", SetLastError = true)]
        static extern bool BluetoothFindNextRadio(IntPtr find, out IntPtr radio);
        [DllImport("bluetoothapis.dll")]
        static extern bool BluetoothFindRadioClose(IntPtr find);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, uint code, ref long address, int inLen, IntPtr outBuf, int outLen, out int n, IntPtr ov);

        /// <summary>Drops the Bluetooth connection, which makes a pad switch itself off. The address is 12 hex digits.</summary>
        public static bool DisconnectBluetooth(string address)
        {
            const uint disconnect = 0x41000C; // IOCTL_BTH_DISCONNECT_DEVICE
            long a;
            if (address.Length != 12 || !long.TryParse(address, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out a)) return false;
            int size = 4;
            IntPtr radio, find = BluetoothFindFirstRadio(ref size, out radio);
            if (find == IntPtr.Zero) return false;
            bool done = false;
            try
            {
                do
                {
                    int n;
                    if (!done) done = DeviceIoControl(radio, disconnect, ref a, 8, IntPtr.Zero, 0, out n, IntPtr.Zero);
                    CloseHandle(radio);
                } while (BluetoothFindNextRadio(find, out radio));
            }
            finally { BluetoothFindRadioClose(find); }
            return done;
        }

        /// <summary>Paths of every present device that exposes the given interface.</summary>
        public static List<string> InterfacePaths(Guid cls)
        {
            var result = new List<string>();
            int len;
            if (CM_Get_Device_Interface_List_SizeW(out len, ref cls, null, 0) != 0 || len < 2) return result;
            len += 512; // a device may arrive between the two calls
            var buf = new char[len];
            if (CM_Get_Device_Interface_ListW(ref cls, null, buf, len, 0) != 0) return result;
            foreach (string s in new string(buf).Split('\0'))
                if (s.Length > 0) result.Add(s);
            return result;
        }
    }

    enum IoResult { Ok, Timeout, Cancelled, Error }

    /// <summary>One reusable overlapped operation. Not thread safe: give each thread its own.</summary>
    sealed class IoSlot : IDisposable
    {
        readonly SafeFileHandle handle;
        readonly int size;
        readonly ManualResetEvent done = new ManualResetEvent(false);
        IntPtr buffer, overlapped;
        int startError;

        public int LastError { get; private set; }

        public IoSlot(SafeFileHandle handle, int size)
        {
            this.handle = handle;
            this.size = size;
            buffer = Marshal.AllocHGlobal(size);
            overlapped = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
        }

        void Prepare()
        {
            done.Reset();
            var ov = new NativeOverlapped();
            ov.EventHandle = done.SafeWaitHandle.DangerousGetHandle();
            Marshal.StructureToPtr(ov, overlapped, false);
        }

        void Started(bool ok) { startError = ok ? 0 : Marshal.GetLastWin32Error(); }

        IoResult Finish(int timeoutMs, WaitHandle cancel, out int n)
        {
            n = 0;
            if (startError != 0 && startError != Native.ERROR_IO_PENDING) { LastError = startError; return IoResult.Error; }
            int which = cancel == null
                ? (done.WaitOne(timeoutMs) ? 0 : WaitHandle.WaitTimeout)
                : WaitHandle.WaitAny(new WaitHandle[] { done, cancel }, timeoutMs);
            if (which != 0) Native.CancelIoEx(handle, overlapped);
            // The kernel owns the buffer until this returns, also after a cancel.
            if (Native.GetOverlappedResult(handle, overlapped, out n, true)) return IoResult.Ok;
            LastError = Marshal.GetLastWin32Error();
            return which == 0 ? IoResult.Error : which == 1 ? IoResult.Cancelled : IoResult.Timeout;
        }

        public IoResult Read(byte[] dest, int timeoutMs, WaitHandle cancel, out int n)
        {
            Prepare();
            Started(Native.ReadFile(handle, buffer, Math.Min(size, dest.Length), IntPtr.Zero, overlapped));
            var r = Finish(timeoutMs, cancel, out n);
            if (r == IoResult.Ok) Marshal.Copy(buffer, dest, 0, n);
            return r;
        }

        public IoResult Write(byte[] src, int timeoutMs)
        {
            int n;
            Prepare();
            Marshal.Copy(src, 0, buffer, src.Length);
            Started(Native.WriteFile(handle, buffer, src.Length, IntPtr.Zero, overlapped));
            return Finish(timeoutMs, null, out n);
        }

        /// <summary>Buffered ioctl. When readBack is set the answer replaces the contents of data.</summary>
        public IoResult Ioctl(uint code, byte[] data, bool readBack, int timeoutMs, WaitHandle cancel)
        {
            BeginIoctl(code, data, readBack);
            return EndIoctl(data, readBack, timeoutMs, cancel);
        }

        public void BeginIoctl(uint code, byte[] data, bool readBack)
        {
            Prepare();
            Marshal.Copy(data, 0, buffer, data.Length);
            Started(Native.DeviceIoControl(handle, code, buffer, data.Length,
                readBack ? buffer : IntPtr.Zero, readBack ? data.Length : 0, IntPtr.Zero, overlapped));
        }

        public IoResult EndIoctl(byte[] data, bool readBack, int timeoutMs, WaitHandle cancel)
        {
            int n;
            var r = Finish(timeoutMs, cancel, out n);
            if (r == IoResult.Ok && readBack) Marshal.Copy(buffer, data, 0, Math.Min(n, data.Length));
            return r;
        }

        public void Dispose()
        {
            if (buffer == IntPtr.Zero) return;
            Marshal.FreeHGlobal(buffer);
            Marshal.FreeHGlobal(overlapped);
            buffer = overlapped = IntPtr.Zero;
            done.Dispose();
        }
    }
}

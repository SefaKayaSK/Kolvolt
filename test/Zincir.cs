using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Kolvolt
{
    /// <summary>End to end: fake PS4 pads -> running Kolvolt.exe -> what a game reads through XInput.</summary>
    static class Zincir
    {
        [StructLayout(LayoutKind.Sequential)] struct XState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
        [StructLayout(LayoutKind.Sequential)] struct XVib { public ushort Left, Right; }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint i, out XState s);
        [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint i, ref XVib v);

        static int failed;
        static void Check(string name, bool ok, string detail) { Console.WriteLine((ok ? "GECTI  " : "KALDI  ") + name + "  -> " + detail); if (!ok) failed++; }
        static int[] Players() { XState st; return Enumerable.Range(0, 4).Where(i => XInputGetState((uint)i, out st) == 0).ToArray(); }
        static bool Until(int ms, Func<bool> f) { var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { if (f()) return true; Thread.Sleep(1); } return f(); }

        static uint Plug(IoSlot io)
        {
            for (uint n = 1; n <= 16; n++)
            {
                var p = VigemClient.Pack(16, n); p[8] = 2;
                BitConverter.GetBytes((ushort)0x054C).CopyTo(p, 12); BitConverter.GetBytes((ushort)0x05C4).CopyTo(p, 14);
                if (io.Ioctl(0x2AA004, p, true, 5000, null) != IoResult.Ok) continue;
                io.Ioctl(0x2AA010, VigemClient.Pack(8, n), true, 5000, null);
                return n;
            }
            return 0;
        }
        static bool Send(IoSlot io, uint n, byte lx, byte ly, int buttons, byte l2, byte r2)
        {
            var b = VigemClient.Pack(20, n);
            b[8] = lx; b[9] = ly; b[10] = 128; b[11] = 128; b[12] = (byte)buttons; b[13] = (byte)(buttons >> 8); b[15] = l2; b[16] = r2;
            return io.Ioctl(0x2AA80C, b, false, 1000, null) == IoResult.Ok;
        }

        /// <summary>Holds Cross with a slightly drifting stick and prints what the game sees each time it changes.</summary>
        static int Watch(int ms, int[] before)
        {
            using (var bus = VigemClient.TryOpen())
            using (var io = new IoSlot(bus.Handle, 64))
            {
                uint a = Plug(io);
                string last = "";
                Until(ms, delegate
                {
                    var i = Players().Except(before).ToArray();
                    if (i.Length == 0) return false;
                    Send(io, a, 150, 128, 0x28, 0, 0);
                    XState st; XInputGetState((uint)i[0], out st);
                    string now = "tus " + st.Buttons.ToString("X4") + " cubuk " + st.LX;
                    if (now != last) Console.WriteLine(last = now);
                    Thread.Sleep(20);
                    return false;
                });
                io.Ioctl(0x2AA008, VigemClient.Pack(8, a), false, 2000, null);
            }
            return 0;
        }

        static int Main(string[] args)
        {
            int hold = args.Length > 0 ? int.Parse(args[0]) : 0;
            var before = Players();
            if (args.Length > 1) return Watch(hold, before);
            using (var bus = VigemClient.TryOpen())
            using (var io = new IoSlot(bus.Handle, 64))
            {
                uint a = Plug(io), b = Plug(io);
                Check("iki sahte PS4 kolu takildi", a > 0 && b > 0, a + "," + b);
                bool up = Until(12000, () => Players().Except(before).Count() == 2);
                var mine = Players().Except(before).ToArray();
                Check("Kolvolt ikisini de Xbox kolu yapti", up, "oyuncular " + string.Join(",", mine.Select(x => x + 1)));
                if (up)
                {
                    XState st;
                    Send(io, a, 0, 128, 0x28, 0, 255);
                    Send(io, b, 128, 0, 0x88, 90, 0);
                    Thread.Sleep(200);
                    var seen = mine.Select(i => { XInputGetState((uint)i, out st); return st; }).ToArray();
                    Check("1. kolun tuslari dogru", seen.Any(s => s.Buttons == 0x1000 && s.LX == -32768 && s.LY == 0 && s.RT == 255), string.Join(" | ", seen.Select(s => s.Buttons.ToString("X4") + " " + s.LX + " " + s.LY)));
                    Check("2. kol karismiyor", seen.Any(s => s.Buttons == 0x8000 && s.LY == 32767 && s.LT == 90), "ucgen + yukari + L2");

                    int first = mine.First(i => { XInputGetState((uint)i, out st); return st.Buttons == 0x1000; });
                    double worst = 0, sum = 0; const int rounds = 60;
                    for (int i = 0; i < rounds; i++)
                    {
                        ushort want = (ushort)(i % 2 == 0 ? 0x2000 : 0x1000);
                        var sw = Stopwatch.StartNew();
                        Send(io, a, 128, 128, i % 2 == 0 ? 0x48 : 0x28, 0, 0);
                        while (sw.ElapsedMilliseconds < 500) { XInputGetState((uint)first, out st); if (st.Buttons == want) break; }
                        double ms = sw.Elapsed.TotalMilliseconds; sum += ms; worst = Math.Max(worst, ms);
                        Thread.Sleep(7);
                    }
                    Check("gecikme", worst < 50, "ortalama " + (sum / rounds).ToString("0.0") + " ms, en kotu " + worst.ToString("0.0") + " ms");

                    byte small = 0, large = 0, red = 0, green = 0, blue = 0;
                    var got = new AutoResetEvent(false); var stop = new ManualResetEvent(false);
                    var t = new Thread(delegate()
                    {
                        using (var s = new IoSlot(bus.Handle, 64))
                            while (true)
                            {
                                var n = VigemClient.Pack(16, a);
                                if (s.Ioctl(0x2AA810, n, true, Timeout.Infinite, stop) != IoResult.Ok) return;
                                small = n[8]; large = n[9]; red = n[10]; green = n[11]; blue = n[12]; got.Set();
                            }
                    });
                    t.Start(); Thread.Sleep(200);
                    var v = new XVib { Left = 0xFFFF, Right = 0x4000 };
                    XInputSetState((uint)first, ref v);
                    bool ok = Until(2500, () => large == 255 && small == 64);
                    Check("oyunun titresimi PS4 koluna gidiyor", ok, "guclu " + large + ", zayif " + small + ", isik " + red + "/" + green + "/" + blue);
                    v = new XVib(); XInputSetState((uint)first, ref v);
                    Check("titresim duruyor", Until(2500, () => large == 0 && small == 0), "guclu " + large + ", zayif " + small);
                    Send(io, a, 0, 128, 0x28 | 0x200, 0, 0);
                    Send(io, b, 128, 128, 0x08, 0, 0);
                    if (hold > 0) { Console.WriteLine("BEKLIYOR"); Thread.Sleep(hold); Console.WriteLine("1. sahte kolun isigi: " + red.ToString("X2") + green.ToString("X2") + blue.ToString("X2")); }
                    stop.Set(); t.Join();
                }
                io.Ioctl(0x2AA008, VigemClient.Pack(8, a), false, 2000, null);
                Check("tek kol cikinca digeri kaliyor", Until(6000, () => Players().Except(before).Count() == 1), Players().Except(before).Count() + " kol kaldi");
                io.Ioctl(0x2AA008, VigemClient.Pack(8, b), false, 2000, null);
                Check("ikisi de cikinca temiz", Until(6000, () => !Players().Except(before).Any()), Players().Except(before).Count() + " kol kaldi");
            }
            Console.WriteLine(failed == 0 ? "TUMU GECTI" : failed + " TEST KALDI");
            return failed;
        }
    }
}

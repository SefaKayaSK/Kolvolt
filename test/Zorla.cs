using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
namespace Kolvolt
{
    /// <summary>Stress: fake pads leave while vibrating, over and over; then many quick vibration changes in a row.</summary>
    static class Zorla
    {
        [StructLayout(LayoutKind.Sequential)] struct XVib { public ushort Left, Right; }
        [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint i, ref XVib v);
        static void Vib(ushort l, ushort r) { for (uint i = 0; i < 4; i++) { var v = new XVib { Left = l, Right = r }; XInputSetState(i, ref v); } }
        static object Field(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
        static string Stack(Thread t)
        {
            if (!t.IsAlive) return "bitti";
#pragma warning disable 618
            t.Suspend(); try { return string.Join(" < ", new StackTrace(t, false).GetFrames().Select(f => f.GetMethod().DeclaringType.Name + "." + f.GetMethod().Name).Take(8)); } catch (Exception e) { return e.Message; } finally { t.Resume(); }
#pragma warning restore 618
        }
        static void Dump(Thread scan, Ds4Pad[] pads)
        {
            Console.WriteLine("  arama: " + Stack(scan));
            foreach (var p in pads) { Console.WriteLine("  kol " + (p.Slot + 1) + " kapali=" + p.Closed + " okuyucu: " + Stack((Thread)Field(p, "reader"))); Console.WriteLine("     yazici: " + Stack((Thread)Field(p, "writer"))); }
        }
        static int Main()
        {
            var m = new PadManager(); var scan = (Thread)Field(m, "scanner");
            Thread.Sleep(2500);
            int real = m.Pads.Length, lost = 0, tried = 0; Console.WriteLine("gercek kol: " + real);
            using (var bus = VigemClient.TryOpen()) using (var io = new IoSlot(bus.Handle, 64))
            {
                var total = Stopwatch.StartNew();
                for (int round = 1; round <= 8 && total.ElapsedMilliseconds < 35000; round++)
                {
                    uint n = 5;
                    for (; n <= 16; n++)
                    {
                        var p = VigemClient.Pack(16, n); p[8] = 2; BitConverter.GetBytes((ushort)0x054C).CopyTo(p, 12); BitConverter.GetBytes((ushort)0x05C4).CopyTo(p, 14);
                        if (io.Ioctl(0x2AA004, p, true, 5000, null) == IoResult.Ok) break;
                    }
                    var sw = Stopwatch.StartNew(); Ds4Pad fake = null;
                    while (sw.ElapsedMilliseconds < 6000 && fake == null) { fake = m.Pads.FirstOrDefault(p => !p.Bluetooth && p.VirtualActive); Thread.Sleep(20); }
                    if (fake == null) { Console.WriteLine("KALDI  " + round + ". turda kol bulunamadi"); Dump(scan, m.Pads); Environment.Exit(1); }
                    Thread.Sleep(300);
                    for (int k = 0; k < 25; k++)
                    {
                        Vib(65535, 65535); Vib(20000, 0); Vib(0, 65535); Vib(0, 0); // only the last one must win
                        Thread.Sleep(30);
                        tried++; if ((int)Field(fake, "gameRumble") != 0) lost++;
                    }
                    Vib(65535, 65535); Thread.Sleep(round * 5);
                    io.Ioctl(0x2AA008, VigemClient.Pack(8, n), false, 2000, null);
                    Vib(0, 0);
                    sw.Restart(); var list = (System.Collections.Generic.List<Ds4Pad>)Field(m, "pads");
                    while (sw.ElapsedMilliseconds < 4000 && list.ToArray().Contains(fake)) Thread.Sleep(20);
                    sw.Restart(); while (sw.ElapsedMilliseconds < 3000 && (((Thread)Field(fake, "reader")).IsAlive || ((Thread)Field(fake, "writer")).IsAlive)) Thread.Sleep(20);
                    if (((Thread)Field(fake, "reader")).IsAlive || ((Thread)Field(fake, "writer")).IsAlive) { Console.WriteLine("KALDI  " + round + ". turda cikan kol birakilmadi"); Dump(scan, new[] { fake }); Environment.Exit(1); }
                }
                Console.WriteLine("GECTI  tak cikar turlari, " + total.ElapsedMilliseconds + " ms");
            }
            Console.WriteLine((lost == 0 ? "GECTI  " : "KALDI  ") + "titresim: " + lost + "/" + tried + " kez son komut kayboldu");
            var pads = m.Pads; var t = new Thread(m.Dispose) { IsBackground = true }; t.Start();
            bool ok = t.Join(4000); Console.WriteLine((ok ? "GECTI  " : "KALDI  ") + "kapanis"); if (!ok) Dump(scan, pads);
            Environment.Exit(ok && lost == 0 ? 0 : 1); return 0;
        }
    }
}

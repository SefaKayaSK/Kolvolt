using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Kolvolt
{
    static class Test
    {
        [StructLayout(LayoutKind.Sequential)] struct XState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
        [StructLayout(LayoutKind.Sequential)] struct XVib { public ushort Left, Right; }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint i, out XState s);
        [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint i, ref XVib v);

        static int failed;
        static void Check(string name, bool ok, string detail = "")
        {
            Console.WriteLine((ok ? "GECTI  " : "KALDI  ") + name + (detail == "" ? "" : "  -> " + detail));
            if (!ok) failed++;
        }

        // Captured from the user's own pads.
        const string PadA = "11-C0-00-80-80-80-80-08-00-A4-00-00-12-5E-04-2C-00-53-FF-D6-FF-E9-FE-25-20-C1-04-00-00-00-00-00-0A-00-00-01-58-83-8D-03-00-80-7F-07-00-00-00-00-00-00-00-00-00-00-00-80-00-00-00-80-00-00-00-00-80-00-00-00-80-00-00-00-00-00-BF-D5-F3-33";
        const string PadB = "11-C0-00-80-80-80-80-08-00-28-00-00-B7-53-04-C2-FF-8E-00-FC-FF-E5-FF-71-1F-2F-03-00-00-00-00-00-0A-00-00-01-52-FC-52-16-20-82-51-C1-08-00-00-00-00-00-00-00-00-00-00-80-00-00-00-80-00-00-00-00-80-00-00-00-80-00-00-00-00-00-F6-4F-E8-E3";
        static byte[] Bytes(string s) { return s.Split('-').Select(x => Convert.ToByte(x, 16)).ToArray(); }

        static int Main(string[] args)
        {
            if (args.Contains("canli")) return Live();
            Protocol();
            Languages();
            Yeni.Run((name, ok, detail) => Check(name, ok, detail));
            Guncelle.Run((name, ok, detail) => Check(name, ok, detail));
            if (!args.Contains("protokol")) Driver();
            Console.WriteLine(failed == 0 ? "TUMU GECTI" : failed + " TEST KALDI");
            return failed;
        }

        static void Protocol()
        {
            foreach (string raw in new[] { PadA, PadB })
            {
                PadState s;
                bool ok = Ds4Protocol.TryParse(Bytes(raw), 78, true, out s);
                Check("gercek paket okunuyor", ok && s.HasBattery && s.Battery.Percent == 100 && !s.Battery.Charging && s.Buttons == 0 && s.Dpad == 8);
                var bad = Bytes(raw); bad[32] = 0x78;
                Check("bozuk paket reddediliyor", !Ds4Protocol.TryParse(bad, 78, true, out s));
            }
            PadState shortState;
            Check("kisa paket: tuslar var, sarj yok", Ds4Protocol.TryParse(Bytes("01-80-80-80-80-28-00-00-00-00"), 10, true, out shortState) && !shortState.HasBattery && shortState.Buttons == Ds4Button.Cross);

            var usb = new byte[64]; usb[0] = 1; usb[1] = usb[2] = usb[3] = usb[4] = 0x80; usb[5] = 8; usb[30] = 0x1B;
            PadState u;
            Check("USB paketi, kabloda dolu", Ds4Protocol.TryParse(usb, 64, false, out u) && u.Battery.Percent == 100 && u.Battery.Full && !u.Battery.Charging);
            Check("sarj: pilde %50", Battery.Decode(0x05).Percent == 50 && !Battery.Decode(0x05).Charging);
            Check("sarj: kabloda %30 doluyor", Battery.Decode(0x13).Percent == 30 && Battery.Decode(0x13).Charging);
            Check("sarj: hata kodu", Battery.Decode(0x1F).Fault);

            var plain = new Profile();
            var x = XboxReport.From(new PadState { LX = 0, LY = 0, RX = 255, RY = 255, L2 = 10, R2 = 255, Dpad = 1, Buttons = Ds4Button.Cross | Ds4Button.Options | Ds4Button.L1 }, plain);
            Check("cubuk uclari", x.LX == -32768 && x.LY == 32767 && x.RX == 32767 && x.RY == -32767, x.LX + " " + x.LY + " " + x.RX + " " + x.RY);
            Check("tuslar", x.Buttons == (0x1000 | 0x10 | 0x100 | 1 | 8) && x.LT == 10 && x.RT == 255);
            var c = XboxReport.From(new PadState { LX = 128, LY = 128, RX = 128, RY = 128, Dpad = 8 }, plain);
            Check("orta konum sifir", c.LX == 0 && c.LY == 0 && c.RX == 0 && c.RY == 0 && c.Buttons == 0);
        }

        static void Languages()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory, xaml = string.Concat(new[] { "MainWindow" }.Select(n => System.IO.File.ReadAllText(System.IO.Path.Combine(dir, @"..\src", n + ".xaml"))));
            var used = System.Text.RegularExpressions.Regex.Matches(xaml, @"\{DynamicResource (T\.\w+)\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).Distinct().ToArray();
            var wrong = used.Except(Lang.Window.Keys).Concat(Lang.Window.Keys.Except(used)).Concat(Lang.Window.Where(t => t.Value.Length != 2 || t.Value.Any(string.IsNullOrWhiteSpace)).Select(t => t.Key)).ToArray();
            Check("penceredeki her yazinin iki dili var", used.Length > 0 && wrong.Length == 0, used.Length + " yazi" + (wrong.Length == 0 ? "" : ", sorunlu: " + string.Join(",", wrong)));

            string file = System.IO.Path.Combine(dir, "Kolvolt.ayar");
            System.IO.File.WriteAllText(file, "aabbcc=#8000FF\r\n"); // written by 1.0
            Check("eski ayar dosyasi okunuyor", Settings.GetLanguage() == null && Settings.GetColor("aabbcc", 0) == 0x8000FF);
            var culture = Thread.CurrentThread.CurrentUICulture;
            foreach (string name in new[] { "tr-TR", "en-US", "de-DE" })
            {
                Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(name);
                Lang.Load();
                Check("ilk acilis dili: " + name, Lang.English == (name != "tr-TR"));
            }
            Thread.CurrentThread.CurrentUICulture = culture;
            Lang.Choose(true);
            Check("Ingilizce secilince yazilar degisiyor", Lang.T("a", "b") == "b" && Lang.Percent(80) == "80%");
            Yeni.Tray((name, ok, detail) => Check(name, ok, detail));
            Settings.SetColor("ddeeff", 0x18E030);
            string text = System.IO.File.ReadAllText(file);
            Check("dil ve renkler birlikte saklaniyor", text.Contains("dil=en") && text.Contains("aabbcc=#8000FF") && text.Contains("ddeeff=#18E030"));
            Lang.Choose(false);
            Lang.Load();
            Check("secilen dil Windows dilinden once geliyor", !Lang.English && Lang.Percent(80) == "%80");
            Yeni.Tray((name, ok, detail) => Check(name, ok, detail));
            System.IO.File.Delete(file);
        }

        static void Driver()
        {
            Check("fare girdisi Windows'a ulasiyor", SystemMouse.Works());
            XState st;
            var before = Enumerable.Range(0, 4).Where(i => XInputGetState((uint)i, out st) == 0).ToArray();
            using (var bus = VigemClient.TryOpen())
            {
                Check("surucu aciliyor", bus != null);
                if (bus == null) return;
                int weak = -1, strong = -1;
                var got = new AutoResetEvent(false);
                var pad = bus.Connect(delegate(byte w, byte s) { weak = w; strong = s; got.Set(); });
                Check("sanal Xbox kolu takiliyor", pad != null);
                if (pad == null) return;
                int index = -1;
                for (int t = 0; t < 50 && index < 0; t++)
                {
                    index = Enumerable.Range(0, 4).Except(before).Where(i => XInputGetState((uint)i, out st) == 0).DefaultIfEmpty(-1).First();
                    if (index < 0) Thread.Sleep(100);
                }
                Check("oyunlar kolu goruyor", index >= 0, "oyuncu " + (index + 1));
                if (index >= 0)
                {
                    var r = new XboxReport { Buttons = 0x1000 | 0x200, LT = 40, RT = 200, LX = -12000, LY = 32767, RX = 5, RY = -32768 };
                    Check("rapor gonderiliyor", pad.Send(r));
                    Thread.Sleep(50);
                    XInputGetState((uint)index, out st);
                    Check("oyun ayni degerleri okuyor", st.Buttons == r.Buttons && st.LT == 40 && st.RT == 200 && st.LX == r.LX && st.LY == r.LY && st.RX == r.RX && st.RY == r.RY,
                        string.Format("{0:X4} {1} {2} {3} {4} {5} {6}", st.Buttons, st.LT, st.RT, st.LX, st.LY, st.RX, st.RY));
                    while (got.WaitOne(200)) { }
                    var v = new XVib { Left = 0xFFFF, Right = 0x8000 };
                    XInputSetState((uint)index, ref v);
                    bool heard = got.WaitOne(2000);
                    Check("titresim kola ulasiyor", heard && strong == 255 && weak == 128, "guclu " + strong + ", zayif " + weak);
                    int lost = 0;
                    for (int k = 0; k < 200; k++)
                    {
                        foreach (ushort p in new ushort[] { 65535, 20000, 40000, 0 }) { v = new XVib { Left = p, Right = p }; XInputSetState((uint)index, ref v); }
                        Thread.Sleep(20);
                        if (strong != 0 || weak != 0) lost++;
                    }
                    Check("hizli titresimde son 'dur' kaybolmuyor", lost == 0, lost + "/200 kayip");
                }
                pad.Dispose();
                bool left = false;
                for (int t = 0; t < 30 && !left; t++) { left = index < 0 || XInputGetState((uint)index, out st) != 0; if (!left) Thread.Sleep(100); }
                Check("sanal kol cikariliyor", left);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var cycle = new Thread(delegate() { for (int k = 0; k < 10; k++) { var q = bus.Connect(delegate { }); if (q != null) q.Dispose(); } }) { IsBackground = true };
                cycle.Start();
                Check("10 kez tak cikar takilmiyor", cycle.Join(20000), sw.ElapsedMilliseconds + " ms");
            }
        }

        static int Live()
        {
            using (var m = new PadManager())
            {
                Ds4Pad[] pads = null;
                for (int t = 0; t < 80; t++) { pads = m.Pads; Battery b; if (pads.Length >= 2 && pads.All(p => p.VirtualActive && p.TryGetBattery(out b))) break; Thread.Sleep(100); }
                Console.WriteLine("surucu hazir: " + m.DriverReady + ", bulunan kol: " + pads.Length);
                foreach (var p in pads)
                {
                    Battery b; bool has = p.TryGetBattery(out b);
                    Console.WriteLine("Kol " + (p.Slot + 1) + ": bluetooth=" + p.Bluetooth + " sanalXbox=" + p.VirtualActive + " sarj=" + (has ? "%" + b.Percent : "?") + " doluyor=" + b.Charging);
                }
                XState st;
                Console.WriteLine("XInput'ta gorunen: " + string.Join(",", Enumerable.Range(0, 4).Where(i => XInputGetState((uint)i, out st) == 0).Select(i => (i + 1).ToString())));
            }
            return 0;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Kolvolt
{
    /// <summary>Tests for profiles, touchpad mouse, light, idle and HidHide. None of them needs a driver or a pad.</summary>
    static class Yeni
    {
        sealed class FakeMouse : IMouse
        {
            public readonly List<string> Log = new List<string>();
            public int X, Y, Scroll;
            public void Move(int dx, int dy) { X += dx; Y += dy; }
            public void Press(bool right, bool down) { Log.Add((right ? "sag" : "sol") + (down ? "+" : "-")); }
            public void Wheel(int amount) { Scroll += amount; }
            public string Clicks { get { return string.Join(" ", Log); } }
        }

        sealed class FakeDriver : IHideLink
        {
            public List<string> Allowed = new List<string> { @"\Device\X\Oteki.exe" }, Hidden = new List<string> { @"HID\KULLANICININ" }, Session = new List<string>();
            public bool On = true, KnowsSession, Busy, RefuseAllow;
            public byte[] Ask(uint code)
            {
                if (code == Hider.GetAllowed) return Hider.Pack(Allowed);
                if (code == Hider.GetHidden) return Hider.Pack(Hidden);
                return code == Hider.GetActive ? new[] { (byte)(On ? 1 : 0) } : null;
            }
            public bool Tell(uint code, byte[] data)
            {
                if (code == Hider.SetAllowed) { if (RefuseAllow) return false; Allowed = Hider.Unpack(data); return true; }
                if (code == Hider.SetHidden) { Hidden = Hider.Unpack(data); return true; }
                if (code == Hider.SetActive) { On = data[0] != 0; return true; }
                if (code == Hider.AddSession && KnowsSession) { Session.AddRange(Hider.Unpack(data)); return true; }
                if (code == Hider.ClearSession && KnowsSession) { Session.Clear(); return true; }
                return false;
            }
            public void Dispose() { }
        }

        static PadState State(Ds4Button b = Ds4Button.None, int dpad = 8, byte lx = 128, byte ly = 128, byte l2 = 0, byte r2 = 0)
        {
            return new PadState { LX = lx, LY = ly, RX = 128, RY = 128, L2 = l2, R2 = r2, Dpad = dpad, Buttons = b };
        }
        static PadState Touch(int fingers, int x, int y, bool click = false, int id = 1)
        {
            var s = State(click ? Ds4Button.Touchpad : Ds4Button.None);
            s.HasTouch = true;
            s.Finger1 = new Finger { Down = fingers >= 1, Id = id, X = x, Y = y };
            s.Finger2 = new Finger { Down = fingers >= 2, Id = id + 1, X = x + 300, Y = y };
            return s;
        }

        public static void Run(Action<string, bool, string> check)
        {
            Mapping(check); Sticks(check); TouchPackets(check, true); TouchPackets(check, false); Mouse(check); LightAndIdle(check); Saving(check); Hiding(check); Windows(check); Safety(check);
        }

        /// <summary>Things that once let a broken file or a planted one do harm.</summary>
        static void Safety(Action<string, bool, string> check)
        {
            string bad = "";
            foreach (string from in new[] { "99", "-1", "18", "0", "Cross", "Cross,Right", "L2,PS", "" })
                foreach (string to in new[] { "A", "None", "LT,Right", "Right,Guide", "99", "-5", "Q", "" })
                    try
                    {
                        var p = Profile.Parse("profil:x.exe|X", from + ":" + to);
                        if (p.Map.Any(m => !Enum.IsDefined(typeof(XboxOutput), m))) bad += " [" + from + ":" + to + "]";
                        XboxReport.From(State((Ds4Button)0x3FFF0, 1, 128, 128, 255, 255), p);
                    }
                    catch (Exception e) { bad += " [" + from + ":" + to + " " + e.GetType().Name + "]"; }
            check("guvenlik: bozuk tus satiri uygulamayi dusurmuyor", bad == "", bad);
            check("guvenlik: dogru satir hala okunuyor", Profile.Parse("profil:genel", "Cross:B;L2:None").Map[0] == XboxOutput.B, "");
            check("guvenlik: kol adresi ayar satirini bozamiyor", Ds4Pad.CleanId("a=b|c\r\nd") == "a_b_c__d" && Ds4Pad.CleanId("a1b2c3d4e5f6") == "a1b2c3d4e5f6", "");

            var rule = (System.Runtime.InteropServices.DefaultDllImportSearchPathsAttribute)Attribute.GetCustomAttribute(typeof(Native).Assembly, typeof(System.Runtime.InteropServices.DefaultDllImportSearchPathsAttribute));
            check("guvenlik: DLL'ler yalnizca Windows klasorunden", rule != null && rule.Paths == System.Runtime.InteropServices.DllImportSearchPath.System32 && Native.TrustOnlySystemFiles(), "");
        }

        /// <summary>Runs in the language of the moment: the English text is the longer one.</summary>
        public static void Tray(Action<string, bool, string> check)
        {
            var pads = new List<KeyValuePair<int, string>>();
            string longest = "";
            for (int i = 1; i <= 4; i++)
            {
                pads.Add(new KeyValuePair<int, string>(i, Lang.Percent(100)));
                string t = Lang.Tray(pads);
                if (t.Length > longest.Length) longest = t;
            }
            check("tepsi yazisi dort kolda da sigiyor (" + (Lang.English ? "en" : "tr") + ")", longest.Length <= 63 && Lang.Tray(pads).Contains("4"), longest);
        }

        static void Mapping(Action<string, bool, string> check)
        {
            var p = new Profile();
            p.Map[(int)PadInput.Cross] = XboxOutput.B; p.Map[(int)PadInput.Circle] = XboxOutput.RT; p.Map[(int)PadInput.L2] = XboxOutput.X;
            p.Map[(int)PadInput.Up] = XboxOutput.Y; p.Map[(int)PadInput.R1] = XboxOutput.None; p.Map[(int)PadInput.R3] = XboxOutput.Left;
            var r = XboxReport.From(State(Ds4Button.Cross | Ds4Button.R1), p);
            check("harita: tus baska tusa gidiyor, kapatilan susuyor", r.Buttons == 0x2000, r.Buttons.ToString("X4"));
            r = XboxReport.From(State(Ds4Button.Circle, 7), p);
            check("harita: tus tetige, yon tusa gidiyor", r.RT == 255 && r.Buttons == (0x8000 | 4), r.Buttons.ToString("X4") + " " + r.RT);
            check("harita: tetik tusa, hafif dokunus sayilmiyor", XboxReport.From(State(l2: 200), p).Buttons == 0x4000 && XboxReport.From(State(l2: 10), p).Buttons == 0 && XboxReport.From(State(l2: 200), p).LT == 0, "");
            check("harita: tus yone gidiyor", XboxReport.From(State(Ds4Button.R3), p).Buttons == 4, "");
            p.ResetMap();
            var plain = new Profile();
            check("harita: varsayilana donuyor", p.Map.SequenceEqual(plain.Map), "");
            var want = new[] { 1, 9, 8, 10, 2, 6, 4, 5, 0 };
            check("harita: yon tuslari sekiz yonde dogru", Enumerable.Range(0, 9).All(d => XboxReport.From(State(dpad: d), plain).Buttons == want[d]), "");
            check("dokunmatik basis Back, fare kipinde degil", XboxReport.From(State(Ds4Button.Touchpad), new Profile { Touch = TouchMode.Off }).Buttons == 0x20 && XboxReport.From(State(Ds4Button.Touchpad), new Profile { Touch = TouchMode.Always }).Buttons == 0, "");
        }

        static void Sticks(Action<string, bool, string> check)
        {
            var off = new Profile(); var on = new Profile { LeftDeadZone = 20 };
            check("cubuk: kayma yok sayiliyor", XboxReport.From(State(lx: 140, ly: 118), on).LX == 0 && XboxReport.From(State(lx: 140, ly: 118), on).LY == 0 && XboxReport.From(State(lx: 140), off).LX != 0, "");
            bool rising = true; int before = 0, first = 0, jump = 0;
            for (int x = 128; x <= 255; x++) { int v = XboxReport.From(State(lx: (byte)x), on).LX; if (v < before) rising = false; jump = Math.Max(jump, v - before); if (first == 0) first = v; before = v; }
            check("cubuk: sinirdan sonra sicramadan artiyor", rising && first < 700 && jump < 700, "ilk " + first + ", en buyuk adim " + jump);
            var a = XboxReport.From(State(lx: 0, ly: 0), on); var b = XboxReport.From(State(lx: 0, ly: 0), off);
            check("cubuk: uclar ayni kaliyor", before == 32767 && a.LX == b.LX && a.LY == b.LY && XboxReport.From(State(ly: 255), on).LY == -32767, "");
            check("cubuk: sag cubuk etkilenmiyor", XboxReport.From(new PadState { LX = 128, LY = 128, RX = 140, RY = 128, Dpad = 8 }, on).RX != 0, "");
        }

        static void TouchPackets(Action<string, bool, string> check, bool bluetooth)
        {
            var b = new byte[bluetooth ? 78 : 64];
            int o = bluetooth ? 3 : 1;
            b[0] = (byte)(bluetooth ? 0x11 : 1); b[o] = b[o + 1] = b[o + 2] = b[o + 3] = 128; b[o + 4] = 8;
            b[o + 32] = 2; // an older reading, then the newest
            new byte[] { 0x07, 1, 0, 0, 0x80, 0, 0, 0 }.CopyTo(b, o + 34);
            new byte[] { 0x07, 0x8D, 0x23, 0x1C, 0x88, 0, 0, 0 }.CopyTo(b, o + 43);
            if (bluetooth) BitConverter.GetBytes(Ds4Protocol.Crc(0xA1, b, 74)).CopyTo(b, 74);
            PadState s;
            bool ok = Ds4Protocol.TryParse(b, b.Length, bluetooth, out s);
            check("dokunma okunuyor, " + (bluetooth ? "Bluetooth" : "USB"), ok && s.HasTouch && s.Finger1.Down && s.Finger1.Id == 7 && s.Finger1.X == 0x38D && s.Finger1.Y == 0x1C2 && !s.Finger2.Down, ok ? s.Finger1.X + "," + s.Finger1.Y : "okunamadi");
        }

        static void Mouse(Action<string, bool, string> check)
        {
            var m = new FakeMouse(); var t = new TouchMouse(m);
            for (int i = 0; i <= 50; i++) t.Process(Touch(1, 500 + i * 4, 300 + i * 2), 100, i * 8);
            t.Process(Touch(0, 0, 0), 100, 420);
            check("fare: parmak imleci goturuyor, tiklama yok", m.X > 140 && m.X <= 160 && m.Y > 65 && m.Y <= 80 && m.Clicks == "", m.X + "," + m.Y);
            t.Process(Touch(1, 1500, 100, id: 5), 100, 1000);
            check("fare: parmagi baska yere koymak imleci atlatmiyor", m.X <= 160, "");
            t.Process(Touch(0, 0, 0), 100, 1100);
            check("fare: kisa dokunus sol tik", m.Clicks == "sol+ sol-", m.Clicks);

            m = new FakeMouse(); t = new TouchMouse(m);
            t.Process(Touch(1, 500, 300), 100, 0); t.Process(Touch(2, 500, 300), 100, 20); t.Process(Touch(1, 500, 300), 100, 90); t.Process(Touch(0, 0, 0), 100, 100);
            check("fare: iki parmakla dokunus sag tik", m.Clicks == "sag+ sag-", m.Clicks);

            m = new FakeMouse(); t = new TouchMouse(m);
            for (int i = 0; i <= 50; i++) t.Process(Touch(2, 500, 300 + i * 4), 100, i * 8);
            t.Process(Touch(0, 0, 0), 100, 500);
            check("fare: iki parmak kaydiriyor", m.Scroll > 200 && m.X == 0 && m.Clicks == "", m.Scroll.ToString());

            m = new FakeMouse(); t = new TouchMouse(m);
            t.Process(Touch(1, 500, 300), 100, 0);
            for (int i = 0; i <= 20; i++) t.Process(Touch(1, 500 + i * 5, 300, true), 100, 10 + i);
            bool dragging = m.Clicks == "sol+" && m.X > 60;
            t.Process(Touch(1, 600, 300), 100, 50); t.Process(Touch(0, 0, 0), 100, 60);
            check("fare: basili surukleme, fazladan tik yok", dragging && m.Clicks == "sol+ sol-", m.Clicks);

            t.Process(Touch(1, 500, 300, true), 100, 100); t.Release(); t.Release();
            check("fare: kol giderse tus basili kalmiyor", m.Clicks == "sol+ sol- sol+ sol-", m.Clicks);
            m = new FakeMouse(); t = new TouchMouse(m);
            for (int i = 0; i <= 50; i++) t.Process(Touch(1, 500 + i * 4, 300), 200, i * 8);
            check("fare: hiz ayari", m.X > 280 && m.X <= 320, m.X.ToString());
        }

        static void LightAndIdle(Action<string, bool, string> check)
        {
            check("isik: doluyken yesil, yarida sari, bitince kirmizi", Ds4Pad.BatteryColor(100) == 0x00FF00 && Ds4Pad.BatteryColor(50) == 0xFFFF00 && Ds4Pad.BatteryColor(0) == 0xFF0000, "");
            var drift = State(lx: 170);
            check("bosta: kaymis ama duran cubuk kullanim sayilmiyor", !Ds4Pad.Used(State(lx: 173), drift), "");
            check("bosta: hareket, tus, tetik ve dokunus sayiliyor", Ds4Pad.Used(State(lx: 190), drift) && Ds4Pad.Used(State(Ds4Button.PS), State()) && Ds4Pad.Used(State(r2: 40), State()) && Ds4Pad.Used(State(dpad: 0), State()) && Ds4Pad.Used(Touch(1, 5, 5), State()), "");
            check("bosta: bozuk adresle bir sey kapatilmiyor", !Native.DisconnectBluetooth("sira1") && !Native.DisconnectBluetooth(""), "");
        }

        static void Saving(Action<string, bool, string> check)
        {
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Kolvolt.ayar");
            Settings.IdleMinutes = 15; Settings.Hide = true; Settings.SetBatteryLight("aabbcc");
            check("fare: basta masaustunde acik", Profiles.General.TouchMouse, "");
            Profiles.OnDesktop = false;
            check("fare: tam ekran oyunda kendiliginden Back tusu", !Profiles.General.TouchMouse && XboxReport.From(State(Ds4Button.Touchpad), Profiles.General).Buttons == 0x20, "");
            check("fare: yeni oyun kapali basliyor", !Profiles.Add("yeni.exe", "Yeni").TouchMouse, "");
            Profiles.OnDesktop = true;
            check("fare: oyun pencerede calissa da kapali", !Profiles.Find("yeni.exe").TouchMouse, "");
            Profiles.General.Touch = TouchMode.Always; Profiles.General.LeftDeadZone = 12;
            var game = Profiles.Add("Oyun=1.exe", "Bir | Oyun");
            game.Map[(int)PadInput.Cross] = XboxOutput.B; game.TouchSpeed = 150; game.Touch = TouchMode.Off;
            Profiles.Save();
            check("oyun: genel ayarin kopyasiyla basliyor", game.LeftDeadZone == 12, "");
            Profiles.Follow("OYUN 1.EXE"); bool inGame = Profiles.Active == game;
            Profiles.Follow(null); bool kept = Profiles.Active == game;
            Profiles.Follow("baska.exe");
            check("oyun: one gelince ayari gecerli, cikinca genel", inGame && kept && Profiles.Active == Profiles.General, "");

            foreach (var f in new[] { "loaded", "hide" }) Private(f).SetValue(null, false); // as if started again
            Private("idleMinutes").SetValue(null, 0); Private("batteryLights").SetValue(null, new HashSet<string>()); Private("profiles").SetValue(null, new List<Profile>());
            File.AppendAllText(file, "profil:bozuk.exe|Bozuk=sol:999;Cross:Yok;Cross:3;;sacma\r\nanlamsiz satir\r\n");
            Profiles.Load();
            var again = Profiles.Find("oyun 1.exe"); var bad = Profiles.Find("bozuk.exe");
            check("ayarlar: yeniden acinca hepsi yerinde", Settings.IdleMinutes == 15 && Settings.Hide && Settings.GetBatteryLight("aabbcc") && Profiles.General.TouchMouse && Profiles.General.LeftDeadZone == 12
                && again != null && again.Map[0] == XboxOutput.B && again.TouchSpeed == 150 && !again.TouchMouse && again.LeftDeadZone == 12, "");
            check("ayarlar: bozuk satir zarar vermiyor", bad != null && bad.LeftDeadZone == Profile.MaxDeadZone && bad.Map.SequenceEqual(new Profile().Map), "");
            Settings.SetColor("aabbcc", 0x123456);
            check("isik: elle renk secince sarj rengi kapaniyor", !Settings.GetBatteryLight("aabbcc"), "");
            Profiles.Follow("oyun 1.exe"); Profiles.Remove(again);
            check("oyun: silinince genel ayara donuyor", Profiles.Active == Profiles.General && Profiles.Find("oyun 1.exe") == null, "");
            Settings.Hide = false; Settings.IdleMinutes = 0;
            File.Delete(file);
        }
        static FieldInfo Private(string name) { return typeof(Settings).GetField(name, BindingFlags.NonPublic | BindingFlags.Static); }

        static void Hiding(Action<string, bool, string> check)
        {
            const string me = @"\Device\X\Kolvolt.exe", user = @"HID\KULLANICININ";
            var pads = new[] { @"HID\KOL1", @"HID\KOL2" }; var none = new string[0];

            var d = new FakeDriver { On = false }; var notes = none;
            var h = new Hider(() => d.Busy ? null : d, me, () => notes, n => notes = n);
            bool ok = h.Sync(pads);
            check("gizle: kollar gizli, Kolvolt goruyor, kullanicininki duruyor", ok && d.On && d.Allowed.Contains(me) && d.Allowed.Count == 2 && d.Hidden.SequenceEqual(new[] { user }.Concat(pads)), string.Join(",", d.Hidden));
            h.Sync(new[] { pads[0] });
            check("gizle: cikarilan kol gorunur oluyor", d.Hidden.SequenceEqual(new[] { user, pads[0] }), "");
            h.Sync(none);
            check("gizle: kapaninca her sey eski haline donuyor", !d.On && d.Hidden.SequenceEqual(new[] { user }) && d.Allowed.Count == 1 && notes.Length == 0, "");

            h.Sync(pads); // then a crash: a new start knows only the notes
            var after = new Hider(() => d, me, () => notes, n => notes = n);
            after.Sync(none);
            check("gizle: cokmeden sonraki acilista kollar geri geliyor", !d.On && d.Hidden.SequenceEqual(new[] { user }) && notes.Length == 0, "");

            d = new FakeDriver { Hidden = new List<string> { pads[0].ToLowerInvariant() } }; notes = none;
            h = new Hider(() => d, me, () => notes, n => notes = n);
            h.Sync(pads); h.Sync(none);
            check("gizle: kullanicinin kendi gizledigi kol gizli kaliyor", d.On && d.Hidden.Count == 1 && d.Hidden[0] == pads[0].ToLowerInvariant(), "");

            d = new FakeDriver { KnowsSession = true }; notes = none;
            h = new Hider(() => d, me, () => notes, n => notes = n);
            h.Sync(pads); bool s1 = d.Session.Count == 2 && d.Hidden.Count == 1 && notes.Length == 0;
            h.Sync(new[] { pads[1] }); bool s2 = d.Session.SequenceEqual(new[] { pads[1] });
            h.Sync(none);
            check("gizle: yeni surucude oturumluk liste kullaniliyor", s1 && s2 && d.Session.Count == 0, "");

            d = new FakeDriver { RefuseAllow = true }; notes = none;
            check("gizle: Kolvolt'a izin verilemezse hicbir sey gizlenmiyor", !new Hider(() => d, me, () => notes, n => notes = n).Sync(pads) && d.Hidden.Count == 1, "");
            d = new FakeDriver { Busy = true }; h = new Hider(() => d.Busy ? null : d, me, () => notes, n => notes = n);
            bool wait = !h.Sync(pads); d.Busy = false;
            check("gizle: surucu mesgulse sonra tamamlaniyor", wait && h.Sync(pads) && d.Hidden.Count == 3, "");
        }

        static void Windows(Action<string, bool, string> check)
        {
            string self = Assembly.GetExecutingAssembly().Location;
            string found = Native.ProgramPath(System.Diagnostics.Process.GetCurrentProcess().Id);
            check("Windows: program yolu bulunuyor", string.Equals(found, self, StringComparison.OrdinalIgnoreCase), "");
            check("Windows: surucu yolu bicimi", HidHideDriver.KernelPath(self).StartsWith(@"\Device\") && HidHideDriver.KernelPath(self).EndsWith("Test.exe"), "");
            Guid hid; Native.HidD_GetHidGuid(out hid);
            var ids = Native.InterfacePaths(hid).Select(Native.InstanceId).ToArray();
            check("Windows: olmayan pencere tam ekran sayilmiyor", !Native.IsFullScreen(IntPtr.Zero), "");
            check("Windows: aygit adlari okunuyor", ids.All(i => i != null && i.Contains("\\") && !i.Contains("#")), ids.Length + " aygit");
        }
    }
}

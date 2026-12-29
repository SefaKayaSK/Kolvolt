using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Kolvolt")]
[assembly: AssemblyDescription("Shows PS4 controller battery and presents it to games as an Xbox controller")]
[assembly: AssemblyVersion("1.2.0.0")]

namespace Kolvolt
{
    sealed class Command : ICommand
    {
        readonly Action run;
        public Command(Action run) { this.run = run; }
        public bool CanExecute(object p) { return true; }
        public void Execute(object p) { run(); }
        public event EventHandler CanExecuteChanged { add { } remove { } }
    }

    sealed class Swatch
    {
        public string Name { get; set; }
        public Brush Fill { get; set; }
        public Brush Ring { get; set; }
        public ICommand Pick { get; set; }
    }

    /// <summary>What one card shows.</summary>
    sealed class PadView : INotifyPropertyChanged
    {
        const int LowPercent = 20;
        static readonly Brush Off = Frozen(0x3B, 0x42, 0x4B), Normal = Frozen(0xE9, 0xEC, 0xEF), Charge = Frozen(0x4F, 0xC9, 0x7B),
            Amber = Frozen(0xF2, 0xB8, 0x4B), Red = Frozen(0xF0, 0x5D, 0x5E);

        static readonly KeyValuePair<Ds4Button, string>[] names =
        {
            Pair(Ds4Button.Cross, "✕"), Pair(Ds4Button.Circle, "○"), Pair(Ds4Button.Square, "□"), Pair(Ds4Button.Triangle, "△"),
            Pair(Ds4Button.L1, "L1"), Pair(Ds4Button.R1, "R1"), Pair(Ds4Button.L2, "L2"), Pair(Ds4Button.R2, "R2"),
            Pair(Ds4Button.L3, "L3"), Pair(Ds4Button.R3, "R3"), Pair(Ds4Button.Share, "Share"), Pair(Ds4Button.Options, "Options"),
            Pair(Ds4Button.PS, "PS"), Pair(Ds4Button.Touchpad, null)
        };
        static readonly string[] dpad = { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };

        static KeyValuePair<Ds4Button, string> Pair(Ds4Button b, string s) { return new KeyValuePair<Ds4Button, string>(b, s); }
        static Brush Frozen(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }

        public readonly Ds4Pad Pad;
        readonly Dictionary<string, object> values = new Dictionary<string, object>();
        string cellKey;
        bool warnedLow;

        public event PropertyChangedEventHandler PropertyChanged;

        public PadView(Ds4Pad pad)
        {
            Pad = pad;
            CustomColor = new Command(PickCustom);
            ShowColor();
            Buzz = new Command(pad.Buzz);
            TurnOff = new Command(pad.TurnOff);
        }

        public string Name { get { return Lang.T("Kol ", "Controller ") + (Pad.Slot + 1); } }
        public string Connection { get { return Pad.Bluetooth ? "Bluetooth" : Lang.T("USB kablo", "USB cable"); } }
        public Brush LightBar { get; private set; }
        public ICommand Buzz { get; private set; }
        public ICommand TurnOff { get; private set; }
        public Visibility TurnOffVisible { get { return Pad.Bluetooth ? Visibility.Visible : Visibility.Collapsed; } }
        public ICommand CustomColor { get; private set; }
        public Swatch[] Swatches { get; private set; }

        static readonly Tone[] palette =
        {
            new Tone("Mavi", "Blue", 0x2050FF), new Tone("Mor", "Purple", 0x8000FF), new Tone("Pembe", "Pink", 0xFF2090), new Tone("Kırmızı", "Red", 0xFF1818),
            new Tone("Turuncu", "Orange", 0xFF6000), new Tone("Yeşil", "Green", 0x18E030), new Tone("Turkuaz", "Turquoise", 0x00D0D0), new Tone("Beyaz", "White", 0xFFFFFF)
        };
        sealed class Tone
        {
            public readonly string Tr, En;
            public readonly int Rgb;
            public Tone(string tr, string en, int rgb) { Tr = tr; En = en; Rgb = rgb; }
        }
        static Brush FromRgb(int c) { return Frozen((byte)(c >> 16), (byte)(c >> 8), (byte)c); }

        static readonly Brush batteryFill = MakeBatteryFill();
        static Brush MakeBatteryFill()
        {
            var b = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Color.FromRgb(0xFF, 0x30, 0x20), 0.15), new GradientStop(Color.FromRgb(0xFF, 0xD0, 0x20), 0.5), new GradientStop(Color.FromRgb(0x20, 0xE0, 0x40), 0.85)
            }, 0);
            b.Freeze();
            return b;
        }
        int shownLight;

        void SetColor(int rgb) { Pad.Color = rgb; ShowColor(); }

        void ShowColor()
        {
            bool battery = Pad.BatteryLight;
            int now = battery ? -1 : Pad.Color;
            shownLight = Pad.LightNow;
            LightBar = FromRgb(shownLight);
            Swatches = new[] { new Swatch
            {
                Name = Lang.T("Şarja göre: doluyken yeşil, azaldıkça sarı ve kırmızı", "Follow the battery: green when full, then yellow and red"),
                Fill = batteryFill, Ring = battery ? Normal : Brushes.Transparent,
                Pick = new Command(delegate { Pad.FollowBattery(); ShowColor(); })
            } }.Concat(palette.Select(p => new Swatch
            {
                Name = Lang.T(p.Tr, p.En), Fill = FromRgb(p.Rgb), Ring = p.Rgb == now ? Normal : Brushes.Transparent,
                Pick = new Command(delegate { SetColor(p.Rgb); })
            })).ToArray();
            Raise("LightBar");
            Raise("Swatches");
        }

        /// <summary>Shows the texts that do not refresh by themselves in the new language.</summary>
        public void LanguageChanged() { Raise("Name"); Raise("Connection"); ShowColor(); }

        void PickCustom()
        {
            int now = Pad.Color;
            using (var d = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(now >> 16, now >> 8 & 255, now & 255) })
                if (d.ShowDialog() == Forms.DialogResult.OK) SetColor(d.Color.ToArgb() & 0xFFFFFF);
        }

        public string Percent { get { return Get("Percent"); } }
        public string BatteryNote { get { return Get("BatteryNote"); } }
        public string XboxNote { get { return Get("XboxNote"); } }
        public string Pressed { get { return Get("Pressed"); } }
        public Brush[] Cells { get; private set; }

        public bool XboxMode
        {
            get { return Pad.WantVirtual; }
            set { Pad.WantVirtual = value; }
        }

        string Get(string name) { object v; return values.TryGetValue(name, out v) ? (string)v : ""; }
        void Set(string name, string v)
        {
            if (values.ContainsKey(name) && Equals(values[name], v)) return;
            values[name] = v;
            Raise(name);
        }
        void Raise(string name) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name)); }

        // The live drawing sits on the left when two controllers share the page, and on top when there is only one.
        readonly PadPicture picture = new PadPicture(false);
        bool alone;
        public PadPicture Picture { get { return picture; } }
        public Dock PictureSide { get { return alone ? Dock.Top : Dock.Left; } }
        public double PictureWidth { get { return alone ? 400 : 270; } }
        public Thickness PictureMargin { get { return alone ? new Thickness(0, 0, 0, 14) : new Thickness(0, 0, 24, 0); } }
        public bool Alone
        {
            set
            {
                if (alone == value) return;
                alone = value;
                Raise("PictureSide"); Raise("PictureWidth"); Raise("PictureMargin");
            }
        }
        public void Draw(double seconds) { picture.Show(Pad.State, Look.FromRgb(Pad.LightNow), seconds); }

        /// <summary>Returns true once, when the battery has just become low.</summary>
        public bool Refresh(bool driverReady)
        {
            if (Pad.LightNow != shownLight) ShowColor();
            Battery b;
            bool known = Pad.TryGetBattery(out b) && !b.Fault;
            Set("Percent", known ? Lang.Percent(b.Percent) : "—");
            Set("BatteryNote", !known ? (b.Fault ? Lang.T("Kol şarj hatası bildiriyor", "Controller reports a charging error") : Lang.T("Şarj bilgisi bekleniyor", "Waiting for battery info"))
                : b.Full ? Lang.T("Doldu, kablo takılı", "Full, plugged in") : b.Charging ? Lang.T("Şarj oluyor", "Charging")
                : b.Percent <= LowPercent ? Lang.T("Şarjı azaldı", "Battery is low") : Lang.T("Pilden çalışıyor", "On battery"));

            int lit = !known ? 0 : Math.Max(1, b.Percent / 10);
            Brush fill = b.Charging || b.Full ? Charge : b.Percent <= 10 ? Red : b.Percent <= LowPercent ? Amber : Normal;
            string key = lit + "/" + fill;
            if (key != cellKey)
            {
                cellKey = key;
                Cells = Enumerable.Range(0, 10).Select(i => i < lit ? fill : Off).ToArray();
                Raise("Cells");
            }

            bool on = Pad.VirtualActive;
            Set("XboxNote", !Pad.WantVirtual ? Lang.T("Kapalı: oyunlar bunu PS4 kolu olarak görür", "Off: games see this as a PS4 controller")
                : on ? Lang.T("Açık: oyunlar bunu Xbox 360 kolu olarak görüyor", "On: games see this as an Xbox 360 controller")
                : driverReady ? Lang.T("Hazırlanıyor", "Getting ready") : Lang.T("Sürücü olmadığı için çalışmıyor", "Not working because the driver is missing"));
            Set("Pressed", Describe(Pad.State));

            bool low = known && !b.Charging && !b.Full && b.Percent <= LowPercent;
            bool alert = low && !warnedLow;
            if (low) warnedLow = true;
            else if (known && (b.Charging || b.Percent > LowPercent + 10)) warnedLow = false;
            return alert;
        }

        static string Describe(PadState s)
        {
            var parts = names.Where(n => (s.Buttons & n.Key) != 0).Select(n => n.Value ?? Lang.T("Dokunmatik yüzey", "Touchpad")).ToList();
            if (s.Dpad < 8) parts.Insert(0, dpad[s.Dpad]);
            if (Away(s.LX, s.LY)) parts.Add(Lang.T("Sol çubuk", "Left stick"));
            if (Away(s.RX, s.RY)) parts.Add(Lang.T("Sağ çubuk", "Right stick"));
            return parts.Count == 0 ? Lang.T("Denemek için bir tuşa bas", "Press a button to test") : Lang.T("Basılan: ", "Pressed: ") + string.Join("  ", parts);
        }
        static bool Away(byte x, byte y) { return Math.Abs(x - 128) > 30 || Math.Abs(y - 128) > 30; }
    }

    static class Program
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        public const string HidePage = "https://github.com/nefarius/HidHide/releases";
        const string DriverPage = "https://github.com/nefarius/ViGEmBus/releases";

        static readonly ObservableCollection<PadView> views = new ObservableCollection<PadView>();

        [STAThread]
        static void Main()
        {
            Native.TrustOnlySystemFiles();
            Start();
        }

        // Separate, so that nothing of the window system is loaded before the line above has run.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Start()
        {
            bool first, renew = false;
            var updater = new Updater();
            using (new Mutex(true, "Kolvolt.TekKopya", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "Kolvolt.Goster"))
            {
                if (!first) { show.Set(); return; }
                Lang.Load();
                Profiles.Load();
                using (updater)
                using (var pads = new PadManager()) renew = Run(pads, show, updater);
            }
            // Down here, because the new one gives up while it still finds this one.
            if (renew) updater.StartNew();
        }

        static System.IO.Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

        /// <summary>Loads a window and gives it what all windows share.</summary>
        public static Window LoadWindow(string name)
        {
            Window window;
            using (var s = Resource(name)) window = (Window)XamlReader.Load(s);
            using (var s = Resource("kolvolt.ico")) window.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            window.MaxHeight = SystemParameters.WorkArea.Height - 20;
            // Windows grow downwards as their contents grow: move them up instead of letting them slide off the screen.
            window.SizeChanged += delegate
            {
                Rect area = SystemParameters.WorkArea;
                if (area.Contains(new Point(window.Left + 50, window.Top)) && window.Top + window.ActualHeight > area.Bottom)
                    window.Top = Math.Max(area.Top, area.Bottom - window.ActualHeight);
            };
            window.SourceInitialized += delegate
            {
                int on = 1;
                DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref on, 4); // dark title bar
            };
            return window;
        }

        public static void OpenPage(Window owner, string address)
        {
            try { System.Diagnostics.Process.Start(address); }
            catch (Win32Exception) { MessageBox.Show(owner, Lang.T("Tarayıcı açılamadı. Adres:\n", "Could not open the browser. Address:\n") + address, "Kolvolt"); }
        }

        /// <summary>True if the user has put a new version in place and it should be started.</summary>
        static bool Run(PadManager pads, EventWaitHandle show, Updater updater)
        {
            bool renew = false;
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            using (var s = Resource("Theme.xaml")) app.Resources = (ResourceDictionary)XamlReader.Load(s);
            Window window = LoadWindow("MainWindow.xaml");

            var empty = (UIElement)window.FindName("Empty");
            var driverNote = (UIElement)window.FindName("DriverNote");
            ((ItemsControl)window.FindName("PadList")).ItemsSource = views;
            driverNote.Visibility = Visibility.Collapsed;
            ((Button)window.FindName("DriverLink")).Click += delegate { OpenPage(window, DriverPage); };
            var gameNow = (TextBlock)window.FindName("GameNow");
            var view = new MainView(window, views, updater);
            var tray = new Forms.NotifyIcon { Text = "Kolvolt", Visible = true };
            using (var s = Resource("kolvolt.ico")) tray.Icon = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize);
            Action open = delegate
            {
                window.Show();
                window.WindowState = WindowState.Normal;
                window.Activate();
            };
            var menu = new Forms.ContextMenuStrip();
            var openItem = menu.Items.Add("", null, delegate { open(); });
            var exitItem = menu.Items.Add("", null, delegate { window.Close(); });
            Action relabel = delegate
            {
                foreach (var t in Lang.Window) app.Resources[t.Key] = t.Value[Lang.English ? 1 : 0];
                openItem.Text = Lang.T("Aç", "Open");
                exitItem.Text = Lang.T("Çık", "Exit");
                foreach (var v in views) v.LanguageChanged();
                view.LanguageChanged();
            };
            relabel();
            var turkish = (RadioButton)window.FindName("LangTr");
            var english = (RadioButton)window.FindName("LangEn");
            (Lang.English ? english : turkish).IsChecked = true;
            turkish.Checked += delegate { Lang.Choose(false); relabel(); };
            english.Checked += delegate { Lang.Choose(true); relabel(); };
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object o, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Left) open(); };
            window.StateChanged += delegate { if (window.WindowState == WindowState.Minimized) window.Hide(); };

            var wait = ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke(open); }, null, Timeout.Infinite, false);

            string self = Assembly.GetExecutingAssembly().Location;
            int beat = 0;
            var started = Environment.TickCount;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += delegate
            {
                if (beat++ % 5 == 0)
                {
                    // Kolvolt itself in front changes nothing, so that you can see what the game was using.
                    string front = Native.ForegroundProgram();
                    if (front != null && !front.Equals(self, StringComparison.OrdinalIgnoreCase)) Profiles.Follow(System.IO.Path.GetFileName(front));
                    Profiles.OnDesktop = !Native.FullScreenInFront();
                    string title = Profiles.Active.Title == null ? "" : Lang.T("Etkin: ", "Active: ") + Profiles.Active.Title;
                    if (gameNow.Text != title) gameNow.Text = title;
                    gameNow.Visibility = title == "" ? Visibility.Collapsed : Visibility.Visible;
                }
                var now = pads.Pads;
                for (int i = views.Count - 1; i >= 0; i--) if (!now.Contains(views[i].Pad)) views.RemoveAt(i);
                foreach (var p in now)
                {
                    if (views.Any(v => v.Pad == p)) continue;
                    int at = views.TakeWhile(v => v.Pad.Slot < p.Slot).Count();
                    views.Insert(at, new PadView(p));
                }
                foreach (var v in views)
                    if (v.Refresh(pads.DriverReady))
                        tray.ShowBalloonTip(5000, v.Name + Lang.T(" şarjı azaldı", " battery is low"),
                            v.Percent + Lang.T(" kaldı. Kabloyu takmanın zamanı geldi.", " left. Time to plug in the cable."), Forms.ToolTipIcon.Warning);

                view.Arrange();
                view.ShowUpdate();
                if (updater.Step == UpdateStep.Ready && !renew) { renew = true; window.Close(); return; }
                empty.Visibility = views.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                driverNote.Visibility = pads.DriverReady || Environment.TickCount - started < 3000 ? Visibility.Collapsed : Visibility.Visible;
                string tip = Lang.Tray(views.Select(v => new KeyValuePair<int, string>(v.Pad.Slot + 1, v.Percent)).ToList());
                if (tray.Text != tip) tray.Text = tip;
            };
            timer.Start();
            updater.Begin();

            app.Run(window);

            timer.Stop();
            wait.Unregister(null);
            tray.Visible = false;
            tray.Dispose();
            return renew;
        }
    }
}

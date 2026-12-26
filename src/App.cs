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
[assembly: AssemblyDescription("PS4 kollarının şarjını gösterir ve oyunlara Xbox kolu olarak tanıtır")]
[assembly: AssemblyVersion("1.0.0.0")]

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
            Pair(Ds4Button.PS, "PS"), Pair(Ds4Button.Touchpad, "Dokunmatik yüzey")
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
            Name = "Kol " + (pad.Slot + 1);
            Connection = pad.Bluetooth ? "Bluetooth" : "USB kablo";
            CustomColor = new Command(PickCustom);
            ShowColor();
            Buzz = new Command(pad.Buzz);
        }

        public string Name { get; private set; }
        public string Connection { get; private set; }
        public Brush LightBar { get; private set; }
        public ICommand Buzz { get; private set; }
        public ICommand CustomColor { get; private set; }
        public Swatch[] Swatches { get; private set; }

        static readonly KeyValuePair<string, int>[] palette =
        {
            Tone("Mavi", 0x2050FF), Tone("Mor", 0x8000FF), Tone("Pembe", 0xFF2090), Tone("Kırmızı", 0xFF1818),
            Tone("Turuncu", 0xFF6000), Tone("Yeşil", 0x18E030), Tone("Turkuaz", 0x00D0D0), Tone("Beyaz", 0xFFFFFF)
        };
        static KeyValuePair<string, int> Tone(string name, int rgb) { return new KeyValuePair<string, int>(name, rgb); }
        static Brush FromRgb(int c) { return Frozen((byte)(c >> 16), (byte)(c >> 8), (byte)c); }

        void SetColor(int rgb) { Pad.Color = rgb; ShowColor(); }

        void ShowColor()
        {
            int now = Pad.Color;
            LightBar = FromRgb(now);
            Swatches = palette.Select(p => new Swatch
            {
                Name = p.Key, Fill = FromRgb(p.Value), Ring = p.Value == now ? Normal : Brushes.Transparent,
                Pick = new Command(delegate { SetColor(p.Value); })
            }).ToArray();
            Raise("LightBar");
            Raise("Swatches");
        }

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

        /// <summary>Returns true once, when the battery has just become low.</summary>
        public bool Refresh(bool driverReady)
        {
            Battery b;
            bool known = Pad.TryGetBattery(out b) && !b.Fault;
            Set("Percent", known ? "%" + b.Percent : "—");
            Set("BatteryNote", !known ? (b.Fault ? "Kol şarj hatası bildiriyor" : "Şarj bilgisi bekleniyor")
                : b.Full ? "Doldu, kablo takılı" : b.Charging ? "Şarj oluyor" : b.Percent <= LowPercent ? "Şarjı azaldı" : "Pilden çalışıyor");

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
            Set("XboxNote", !Pad.WantVirtual ? "Kapalı: oyunlar bunu PS4 kolu olarak görür" : on ? "Açık: oyunlar bunu Xbox 360 kolu olarak görüyor"
                : driverReady ? "Hazırlanıyor" : "Sürücü olmadığı için çalışmıyor");
            Set("Pressed", Describe(Pad.State));

            bool low = known && !b.Charging && !b.Full && b.Percent <= LowPercent;
            bool alert = low && !warnedLow;
            if (low) warnedLow = true;
            else if (known && (b.Charging || b.Percent > LowPercent + 10)) warnedLow = false;
            return alert;
        }

        static string Describe(PadState s)
        {
            var parts = names.Where(n => (s.Buttons & n.Key) != 0).Select(n => n.Value).ToList();
            if (s.Dpad < 8) parts.Insert(0, dpad[s.Dpad]);
            if (Away(s.LX, s.LY)) parts.Add("Sol çubuk");
            if (Away(s.RX, s.RY)) parts.Add("Sağ çubuk");
            return parts.Count == 0 ? "Denemek için bir tuşa bas" : "Basılan: " + string.Join("  ", parts);
        }
        static bool Away(byte x, byte y) { return Math.Abs(x - 128) > 30 || Math.Abs(y - 128) > 30; }
    }

    static class Program
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        const string DriverPage = "https://github.com/nefarius/ViGEmBus/releases";

        static readonly ObservableCollection<PadView> views = new ObservableCollection<PadView>();

        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "Kolvolt.TekKopya", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "Kolvolt.Goster"))
            {
                if (!first) { show.Set(); return; }
                using (var pads = new PadManager()) Run(pads, show);
            }
        }

        static System.IO.Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

        static void Run(PadManager pads, EventWaitHandle show)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            Window window;
            using (var s = Resource("MainWindow.xaml")) window = (Window)XamlReader.Load(s);
            using (var s = Resource("kolvolt.ico")) window.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

            var empty = (UIElement)window.FindName("Empty");
            var driverNote = (UIElement)window.FindName("DriverNote");
            ((ItemsControl)window.FindName("PadList")).ItemsSource = views;
            driverNote.Visibility = Visibility.Collapsed;
            ((Button)window.FindName("DriverLink")).Click += delegate
            {
                try { System.Diagnostics.Process.Start(DriverPage); }
                catch (Win32Exception) { MessageBox.Show(window, "Tarayıcı açılamadı. Adres:\n" + DriverPage, "Kolvolt"); }
            };
            window.MaxHeight = SystemParameters.WorkArea.Height - 20;

            window.SourceInitialized += delegate
            {
                int on = 1;
                DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref on, 4); // dark title bar
            };

            var tray = new Forms.NotifyIcon { Text = "Kolvolt", Visible = true };
            using (var s = Resource("kolvolt.ico")) tray.Icon = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize);
            Action open = delegate
            {
                window.Show();
                window.WindowState = WindowState.Normal;
                window.Activate();
            };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Aç", null, delegate { open(); });
            menu.Items.Add("Çık", null, delegate { window.Close(); });
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object o, Forms.MouseEventArgs e) { if (e.Button == Forms.MouseButtons.Left) open(); };
            window.StateChanged += delegate { if (window.WindowState == WindowState.Minimized) window.Hide(); };

            var wait = ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke(open); }, null, Timeout.Infinite, false);

            var started = Environment.TickCount;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += delegate
            {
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
                        tray.ShowBalloonTip(5000, v.Name + " şarjı azaldı", v.Percent + " kaldı. Kabloyu takmanın zamanı geldi.", Forms.ToolTipIcon.Warning);

                empty.Visibility = views.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                driverNote.Visibility = pads.DriverReady || Environment.TickCount - started < 3000 ? Visibility.Collapsed : Visibility.Visible;
                string tip = views.Count == 0 ? "Kolvolt: bağlı kol yok" : string.Join(", ", views.Select(v => v.Name + " " + v.Percent));
                if (tray.Text != tip) tray.Text = tip;
            };
            timer.Start();

            app.Run(window);

            timer.Stop();
            wait.Unregister(null);
            tray.Visible = false;
            tray.Dispose();
        }
    }
}

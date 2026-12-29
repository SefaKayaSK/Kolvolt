using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Kolvolt
{
    /// <summary>
    /// The inside of the window: small while no controller is connected, then larger with a menu on the left.
    /// Every setting applies and is saved at once.
    /// </summary>
    sealed class MainView
    {
        const double SmallWidth = 430, WideWidth = 920, WideHeight = 716, GrowSeconds = 0.28;
        const int StayWideMs = 3000; // a controller that drops for a moment must not make the window jump

        static readonly int[] idleChoices = { 0, 5, 10, 15, 30, 60 };
        static readonly string[] pageNames = { "Pads", "Map", "Sticks", "Touch", "General" };

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);

        readonly Window window;
        readonly IList<PadView> views;
        readonly Updater updater;
        readonly DispatcherTimer frames;
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastFrame;
        Ds4Pad watched;      // the controller used last; the settings pages show this one
        Profile edited = Profiles.General;
        bool filling;        // the controls are being set by us, not by the user
        bool wide;
        int lastPad = Environment.TickCount - StayWideMs;
        string page = "Pads";

        readonly ComboBox games, idle, touch;
        readonly ToggleButton hide;
        readonly Slider speed, deadLeft, deadRight;
        readonly MapView map;
        readonly StickView leftView = new StickView(), rightView = new StickView();
        readonly TouchView touchView = new TouchView();

        T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        public MainView(Window window, IList<PadView> views, Updater updater)
        {
            this.window = window; this.views = views; this.updater = updater;
            games = Get<ComboBox>("Games"); idle = Get<ComboBox>("Idle");
            touch = Get<ComboBox>("Touch"); hide = Get<ToggleButton>("Hide");
            speed = Get<Slider>("Speed"); deadLeft = Get<Slider>("DeadLeft"); deadRight = Get<Slider>("DeadRight");
            map = new MapView(window, (from, to) => Change(() => edited.Map[(int)from] = to));
            Get<ContentControl>("MapHost").Content = map;
            Get<ContentControl>("LeftView").Content = leftView;
            Get<ContentControl>("RightView").Content = rightView;
            Get<ContentControl>("TouchHost").Content = touchView;

            foreach (string n in pageNames)
            {
                string name = n;
                Get<RadioButton>("Nav" + name).Checked += delegate { Go(name); };
            }
            Get<Button>("OpenSettings").Click += delegate { Get<RadioButton>("NavGeneral").IsChecked = true; };

            games.SelectionChanged += delegate
            {
                if (filling || games.SelectedIndex < 0) return;
                edited = games.SelectedIndex == 0 ? Profiles.General : Profiles.Games[games.SelectedIndex - 1];
                Fill();
            };
            Get<Button>("AddGame").Click += delegate { ChooseGame(); };
            Get<Button>("RemoveGame").Click += delegate { Profiles.Remove(edited); edited = Profiles.General; Fill(); };

            touch.SelectionChanged += delegate { if (touch.SelectedIndex >= 0) Change(() => edited.Touch = TouchChoices()[touch.SelectedIndex]); };
            speed.ValueChanged += delegate { Change(() => edited.TouchSpeed = (int)speed.Value); };
            deadLeft.ValueChanged += delegate { Change(() => edited.LeftDeadZone = (int)deadLeft.Value); };
            deadRight.ValueChanged += delegate { Change(() => edited.RightDeadZone = (int)deadRight.Value); };
            Get<Button>("ResetMap").Click += delegate { Change(edited.ResetMap); };

            idle.SelectionChanged += delegate { if (!filling && idle.SelectedIndex >= 0) Settings.IdleMinutes = idleChoices[idle.SelectedIndex]; };
            // Checked instead of Click: screen readers switch without a click.
            RoutedEventHandler hideSet = delegate { if (!filling) Settings.Hide = hide.IsChecked == true; };
            hide.Checked += hideSet; hide.Unchecked += hideSet;
            Get<Button>("HideGet").Click += delegate { Program.OpenPage(window, Program.HidePage); };

            Get<Button>("UpdateNow").Click += delegate
            {
                if (updater.Step == UpdateStep.Locked) Program.OpenPage(window, Updater.Page + "/latest");
                else updater.LoadInBackground();
            };

            frames = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            frames.Tick += delegate { Frame(); };
            window.IsVisibleChanged += delegate { frames.IsEnabled = window.IsVisible; };
        }

        /// <summary>Changes the page. The settings pages open with whatever applies at the moment.</summary>
        void Go(string name)
        {
            if (name != "Pads" && name != "General" && (page == "Pads" || page == "General")) { edited = Profiles.Active; Fill(); }
            page = name;
            foreach (string n in pageNames) Get<UIElement>("Page" + n).Visibility = n == name ? Visibility.Visible : Visibility.Collapsed;
            Get<UIElement>("GameBar").Visibility = name == "Pads" || name == "General" ? Visibility.Collapsed : Visibility.Visible;
            Get<ScrollViewer>("Scroll").ScrollToTop();
            ShowHide();
            FadeIn();
        }

        void FadeIn()
        {
            if (!Look.Animated) return;
            var pages = Get<UIElement>("Pages");
            var time = TimeSpan.FromSeconds(0.18);
            var move = new TranslateTransform();
            pages.RenderTransform = move;
            pages.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, time));
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, time) { EasingFunction = new CubicEase() });
        }

        /// <summary>Ten times a second: picks the size of the window and the layout of the cards.</summary>
        public void Arrange()
        {
            if (views.Count > 0) lastPad = Environment.TickCount;
            foreach (var v in views) v.Alone = views.Count == 1;
            if (!window.IsVisible || window.WindowState != WindowState.Normal) return;
            bool want = page != "Pads" || Environment.TickCount - lastPad < StayWideMs;
            if (want != wide) Resize(want);
        }

        /// <summary>Says that there is a new version, and how far it has come.</summary>
        public void ShowUpdate()
        {
            var step = updater.Step;
            Get<UIElement>("UpdateBox").Visibility = step == UpdateStep.None ? Visibility.Collapsed : Visibility.Visible;
            if (step == UpdateStep.None) return;
            bool busy = step == UpdateStep.Loading || step == UpdateStep.Ready;
            Get<TextBlock>("UpdateText").Text =
                step == UpdateStep.Found ? Lang.T("Kolvolt " + updater.NewVersion + " çıktı", "Kolvolt " + updater.NewVersion + " is out")
                : step == UpdateStep.Loading ? Lang.T("İndiriliyor: ", "Downloading: ") + Lang.Percent(updater.Percent)
                : step == UpdateStep.Ready ? Lang.T("Yeniden açılıyor", "Restarting")
                : step == UpdateStep.Locked ? Lang.T("Kolvolt bu klasöre yazamıyor. Yeni sürümü sayfasından indir.", "Kolvolt cannot write to this folder. Download the new version from its page.")
                : Lang.T("Güncellenemedi, bir şey değişmedi. İnternetini kontrol edip tekrar dene.", "Could not update, nothing was changed. Check your internet connection and try again.");
            var button = Get<Button>("UpdateNow");
            button.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
            button.Content = step == UpdateStep.Found ? Lang.T("Güncelle", "Update") : step == UpdateStep.Locked ? Lang.T("Sayfayı aç", "Open page") : Lang.T("Tekrar dene", "Try again");
        }

        void Resize(bool toWide)
        {
            wide = toWide;
            var row = Get<StackPanel>("LangRow");
            ((Panel)row.Parent).Children.Remove(row);
            Get<Panel>(toWide ? "SideFoot" : "SmallFoot").Children.Add(row);
            var update = Get<Border>("UpdateBox");
            ((Panel)update.Parent).Children.Remove(update);
            Get<Panel>(toWide ? "SideFoot" : "SmallUpdate").Children.Insert(0, update);
            Get<UIElement>("Side").Visibility = toWide ? Visibility.Visible : Visibility.Collapsed;
            Get<UIElement>("SmallFoot").Visibility = toWide ? Visibility.Collapsed : Visibility.Visible;

            var h = new WindowInteropHelper(window).Handle;
            Matrix toScreen = PresentationSource.FromVisual(window).CompositionTarget.TransformToDevice;
            var area = System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
            double x = window.Left * toScreen.M11, y = window.Top * toScreen.M22, w = window.ActualWidth * toScreen.M11, tall = window.ActualHeight * toScreen.M22;
            if (!toWide)
            {
                window.SizeToContent = SizeToContent.Height;
                window.Width = SmallWidth;
                window.UpdateLayout();
                double nw = SmallWidth * toScreen.M11, nh = window.ActualHeight * toScreen.M22;
                Place(h, x + (w - nw) / 2, y + (tall - nh) / 2, nw, nh);
                FadeIn();
                return;
            }
            window.SizeToContent = SizeToContent.Manual;
            double toW = Math.Min(WideWidth * toScreen.M11, area.Width), toH = Math.Min(WideHeight * toScreen.M22, area.Height);
            double toX = Math.Max(area.Left, Math.Min(x + (w - toW) / 2, area.Right - toW)), toY = Math.Max(area.Top, Math.Min(y + (tall - toH) / 2, area.Bottom - toH));
            FadeIn();
            if (!Look.Animated) { Place(h, toX, toY, toW, toH); return; }
            double start = clock.Elapsed.TotalSeconds;
            var step = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(10) };
            step.Tick += delegate
            {
                double t = Math.Min(1, (clock.Elapsed.TotalSeconds - start) / GrowSeconds), e = 1 - Math.Pow(1 - t, 3);
                if (!wide) { step.Stop(); return; }
                Place(h, x + (toX - x) * e, y + (toY - y) * e, w + (toW - w) * e, tall + (toH - tall) * e);
                if (t >= 1) step.Stop();
            };
            step.Start();
        }

        static void Place(IntPtr h, double x, double y, double w, double tall)
        {
            const uint noZOrder = 4, noActivate = 0x10;
            SetWindowPos(h, IntPtr.Zero, (int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(w), (int)Math.Round(tall), noZOrder | noActivate);
        }

        /// <summary>Draws the controllers as they are now. Nothing is redrawn while nothing changes.</summary>
        void Frame()
        {
            double now = clock.Elapsed.TotalSeconds, seconds = now - lastFrame;
            // Behind a full screen game nobody sees this.
            if (!window.IsActive && (!Profiles.OnDesktop || seconds < 0.045)) return;
            lastFrame = now;
            if (page == "Pads") { foreach (var v in views) v.Draw(seconds); return; }
            if (page == "General") return;

            var busy = views.FirstOrDefault(v => Busy(v.Pad.State));
            if (busy != null) watched = busy.Pad;
            if (views.All(v => v.Pad != watched)) watched = views.Count == 0 ? null : views[0].Pad;
            var s = watched == null ? null : watched.State;
            Color light = watched == null ? Look.Edge : Look.FromRgb(watched.LightNow);
            if (page == "Map") map.Show(s, light, seconds);
            else if (page == "Touch") touchView.Show(s, light);
            else
            {
                var at = s ?? new PadState { LX = 128, LY = 128, RX = 128, RY = 128 };
                leftView.Show(at.LX, at.LY, edited.LeftDeadZone, s != null);
                rightView.Show(at.RX, at.RY, edited.RightDeadZone, s != null);
                Get<TextBlock>("LeftNow").Text = s == null ? Lang.T("Kol bağlı değil", "No controller") : Far(s.LX, s.LY);
                Get<TextBlock>("RightNow").Text = s == null ? Lang.T("Kol bağlı değil", "No controller") : Far(s.RX, s.RY);
            }
        }

        static bool Busy(PadState s)
        {
            return s.Buttons != Ds4Button.None || s.Dpad < 8 || (s.HasTouch && s.Finger1.Down) || XboxReport.Distance(s.LX, s.LY) > 0.4 || XboxReport.Distance(s.RX, s.RY) > 0.4;
        }

        void Change(Action set)
        {
            if (filling) return;
            set();
            Profiles.Save();
            ShowNumbers();
        }

        TouchMode[] TouchChoices()
        {
            return edited.Exe == null ? new[] { TouchMode.Desktop, TouchMode.Always, TouchMode.Off } : new[] { TouchMode.Off, TouchMode.Always };
        }
        string TouchName(TouchMode m)
        {
            return m == TouchMode.Off ? Lang.T("Kapalı", "Off") : m == TouchMode.Desktop ? Lang.T("Masaüstünde", "On the desktop") : edited.Exe == null ? Lang.T("Her yerde", "Everywhere") : Lang.T("Açık", "On");
        }

        /// <summary>Puts the edited settings on screen.</summary>
        void Fill()
        {
            filling = true;
            games.ItemsSource = new[] { Lang.T("Genel (diğer her şey)", "General (everything else)") }.Concat(Profiles.Games.Select(g => g.Title)).ToArray();
            games.SelectedIndex = Profiles.Games.IndexOf(edited) + 1;
            Get<Button>("RemoveGame").Visibility = edited.Exe == null ? Visibility.Collapsed : Visibility.Visible;
            Get<Button>("RemoveGame").ToolTip = edited.Exe;

            touch.ItemsSource = TouchChoices().Select(TouchName).ToArray();
            touch.SelectedIndex = Math.Max(0, Array.IndexOf(TouchChoices(), edited.Touch));
            speed.Value = edited.TouchSpeed;
            deadLeft.Value = edited.LeftDeadZone;
            deadRight.Value = edited.RightDeadZone;
            idle.ItemsSource = idleChoices.Select(m => m == 0 ? Lang.T("Hiçbir zaman", "Never") : m + Lang.T(" dakika sonra", " minutes")).ToArray();
            idle.SelectedIndex = Array.IndexOf(idleChoices, idleChoices.OrderBy(m => Math.Abs(m - Settings.IdleMinutes)).First());
            hide.IsChecked = Settings.Hide;
            filling = false;
            ShowNumbers();
        }

        void ShowNumbers()
        {
            Get<TextBlock>("SpeedText").Text = Lang.Percent(edited.TouchSpeed);
            Get<TextBlock>("DeadLeftText").Text = Lang.Percent(edited.LeftDeadZone);
            Get<TextBlock>("DeadRightText").Text = Lang.Percent(edited.RightDeadZone);
            Get<UIElement>("SpeedRow").Visibility = edited.Touch != TouchMode.Off ? Visibility.Visible : Visibility.Collapsed;
            map.Fill(edited);
        }

        public void LanguageChanged() { Fill(); ShowHide(); }

        void ShowHide()
        {
            bool missing = !HidHideDriver.Installed();
            var note = Get<TextBlock>("HideNote");
            note.Text = missing ? Lang.T("Bunun için ücretsiz HidHide sürücüsü gerekiyor. Kurduktan sonra bilgisayarı yeniden başlat.", "This needs the free HidHide driver. Restart the computer after installing it.") : "";
            note.Visibility = Get<UIElement>("HideGet").Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
        }

        static string Far(byte x, byte y)
        {
            return Lang.T("Ortadan uzaklık: ", "Distance from center: ") + Lang.Percent((int)Math.Round(Math.Min(1, XboxReport.Distance(x, y)) * 100));
        }

        /// <summary>Offers the programs that have a window open now; a game that is not running can be picked as a file.</summary>
        void ChooseGame()
        {
            var menu = new ContextMenu { Style = (Style)window.FindResource("Menu") };
            var entry = (Style)window.FindResource("MenuEntry");
            int me = Process.GetCurrentProcess().Id;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    if (p.Id == me || p.MainWindowHandle == IntPtr.Zero || string.IsNullOrWhiteSpace(p.MainWindowTitle)) continue;
                    string path = Native.ProgramPath(p.Id);
                    if (path == null || !seen.Add(path)) continue;
                    AddEntry(menu, entry, Title(path), () => Pick(path));
                }
            AddEntry(menu, entry, Lang.T("Listede yok, dosyadan seç...", "Not in the list, pick a file..."), PickFile);
            menu.PlacementTarget = Get<Button>("AddGame");
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        static void AddEntry(ContextMenu menu, Style style, string text, Action run)
        {
            var item = new MenuItem { Header = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis }, Style = style };
            AutomationProperties.SetName(item, text);
            item.Click += delegate { run(); };
            menu.Items.Add(item);
        }

        /// <summary>The name a program gives itself, or its file name.</summary>
        static string Title(string path)
        {
            string name = null;
            try { name = FileVersionInfo.GetVersionInfo(path).FileDescription; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(path) : name.Trim();
        }

        void PickFile()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = Lang.T("Programlar", "Programs") + "|*.exe", CheckFileExists = true };
            if (d.ShowDialog(window) == true) Pick(d.FileName);
        }

        void Pick(string path)
        {
            edited = Profiles.Add(Path.GetFileName(path), Title(path));
            Fill();
        }
    }
}

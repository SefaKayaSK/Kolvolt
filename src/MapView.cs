using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Kolvolt
{
    /// <summary>The controller with a tag for every button. Click a tag or the button itself to give it another job.</summary>
    sealed class MapView : Canvas
    {
        const double W = 640, H = 396, TagW = 132, TagH = 32, Scale = 0.86, PadX = (W - PadPicture.W * Scale) / 2, PadY = 70, FirstRow = 14, RowStep = 45;

        static readonly string[] inputNames = { "✕", "○", "□", "△", "L1", "R1", "L2", "R2", "L3", "R3", "Share", "Options", "PS", null, "↑", "↓", "←", "→" };
        static readonly string[] outputNames = { null, "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "LS", "RS", "Back", "Start", "Guide", "↑", "↓", "←", "→" };

        // From top to bottom, in the order that keeps the lines from crossing.
        static readonly PadInput[] left = { PadInput.L2, PadInput.L1, PadInput.Share, PadInput.Up, PadInput.Left, PadInput.Down, PadInput.Right, PadInput.L3 };
        static readonly PadInput[] right = { PadInput.R2, PadInput.R1, PadInput.Options, PadInput.Triangle, PadInput.Circle, PadInput.Cross, PadInput.Square, PadInput.R3 };

        static readonly Color idleLine = Color.FromRgb(0x5A, 0x64, 0x70), idleBorder = Color.FromRgb(0x34, 0x3A, 0x42), changed = Color.FromRgb(0xF2, 0xB8, 0x4B);

        sealed class Chip
        {
            public Button Button;
            public TextBlock From, To;
            public readonly SolidColorBrush Border = new SolidColorBrush(idleBorder), Line = new SolidColorBrush(idleLine), Ink = new SolidColorBrush(Look.Text);
            public bool Hot, Changed;
        }

        readonly Dictionary<PadInput, Chip> tags = new Dictionary<PadInput, Chip>();
        readonly PadPicture picture = new PadPicture(true);
        readonly FrameworkElement resources;
        readonly Action<PadInput, XboxOutput> choose;
        Profile shown = Profiles.General;

        public MapView(FrameworkElement resources, Action<PadInput, XboxOutput> choose)
        {
            this.resources = resources; this.choose = choose;
            Width = W; Height = H;
            picture.RenderTransform = new ScaleTransform(Scale, Scale);
            SetLeft(picture, PadX); SetTop(picture, PadY);
            Children.Add(picture);
            picture.Clicked += Open;
            picture.Hovered += Heat;

            // The order here is also the order of the Tab key.
            AddTag(PadInput.Touchpad, (W - 190) / 2, 0, 190);
            for (int i = 0; i < left.Length; i++) AddTag(left[i], 0, FirstRow + i * RowStep, TagW);
            for (int i = 0; i < right.Length; i++) AddTag(right[i], W - TagW, FirstRow + i * RowStep, TagW);
            AddTag(PadInput.PS, (W - TagW) / 2, H - TagH - 10, TagW);
        }

        static string Direction(string arrow) { return Lang.T("Yön ", "D-pad ") + arrow; }
        static string InputName(PadInput i) { return inputNames[(int)i] == null ? Lang.T("Dokunmatik", "Touchpad") : i >= PadInput.Up ? Direction(inputNames[(int)i]) : inputNames[(int)i]; }
        static string OutputName(XboxOutput o) { return outputNames[(int)o] == null ? Lang.T("Yok", "None") : o >= XboxOutput.Up ? Direction(outputNames[(int)o]) : outputNames[(int)o]; }

        void AddTag(PadInput input, double x, double y, double width)
        {
            var t = new Chip { From = new TextBlock(), To = new TextBlock { FontWeight = FontWeights.SemiBold } };
            t.From.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            t.To.Foreground = t.Ink;
            var arrow = new TextBlock { Text = "›", Margin = new Thickness(6, 0, 6, 0), HorizontalAlignment = HorizontalAlignment.Right };
            arrow.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            DockPanel.SetDock(t.From, Dock.Left);
            DockPanel.SetDock(t.To, Dock.Right);
            var row = new DockPanel();
            row.Children.Add(t.From); row.Children.Add(t.To); row.Children.Add(arrow);
            t.Button = new Button { Style = (Style)resources.FindResource("Chip"), Width = width, Height = TagH, Content = row, BorderBrush = t.Border };
            SetLeft(t.Button, x); SetTop(t.Button, y);
            t.Button.Click += delegate { Open(input); };
            t.Button.MouseEnter += delegate { Heat(input, true); };
            t.Button.MouseLeave += delegate { Heat(input, false); };
            t.Button.GotKeyboardFocus += delegate { Heat(input, true); };
            t.Button.LostKeyboardFocus += delegate { Heat(input, false); };
            tags[input] = t;

            Point end = picture.Anchor(input);
            end = new Point(PadX + end.X * Scale, PadY + end.Y * Scale);
            var line = new Polyline { Stroke = t.Line, StrokeThickness = 1.2, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false };
            if (input == PadInput.Touchpad) line.Points.Add(new Point(end.X, y + TagH));
            else if (input == PadInput.PS) line.Points.Add(new Point(end.X, y));
            else
            {
                bool onLeft = x < W / 2;
                double edge = onLeft ? TagW : W - TagW, middle = y + TagH / 2;
                line.Points.Add(new Point(edge, middle));
                line.Points.Add(new Point(edge + (onLeft ? 10 : -10), middle));
                // These two sit on the far side of their group: go around it.
                if (input == PadInput.Right || input == PadInput.Square) line.Points.Add(new Point(end.X, PadY + 160 * Scale));
            }
            line.Points.Add(end);
            Children.Add(line);
            var dot = new Ellipse { Width = 5, Height = 5, Fill = t.Line, IsHitTestVisible = false };
            SetLeft(dot, end.X - 2.5); SetTop(dot, end.Y - 2.5);
            Children.Add(dot);
            Children.Add(t.Button);
        }

        void Heat(PadInput input, bool on) { tags[input].Hot = on; picture.SetHot(input, on); }

        void Open(PadInput input)
        {
            var t = tags[input];
            if (!t.Button.IsEnabled) return;
            var menu = new ContextMenu { Style = (Style)resources.FindResource("Menu"), PlacementTarget = t.Button, Placement = PlacementMode.Bottom, MinWidth = t.Button.Width };
            foreach (XboxOutput o in Enum.GetValues(typeof(XboxOutput)))
            {
                var to = o;
                bool now = shown.Map[(int)input] == o;
                var item = new MenuItem { Style = (Style)resources.FindResource("MenuEntry"), IsChecked = now, Header = new TextBlock { Text = OutputName(o), FontWeight = now ? FontWeights.SemiBold : FontWeights.Normal } };
                AutomationProperties.SetName(item, OutputName(o));
                item.Click += delegate { choose(input, to); Fill(shown); picture.Flash(input); };
                menu.Items.Add(item);
            }
            picture.Pulse = input;
            menu.Closed += delegate { if (picture.Pulse == input) picture.Pulse = null; };
            menu.IsOpen = true;
        }

        /// <summary>Puts a set of settings on the tags.</summary>
        public void Fill(Profile p)
        {
            shown = p;
            foreach (var pair in tags)
            {
                var t = pair.Value;
                var to = p.Map[(int)pair.Key];
                bool mouse = pair.Key == PadInput.Touchpad && p.Touch == TouchMode.Always; // a press is a mouse click then
                t.From.Text = inputNames[(int)pair.Key] ?? InputName(pair.Key); // an arrow is enough here, the line shows the rest
                t.To.Text = mouse ? Lang.T("Fare", "Mouse") : OutputName(to);
                t.Changed = to != Profile.Standard(pair.Key) && !mouse;
                t.Ink.Color = t.Changed ? changed : Look.Text;
                t.Button.IsEnabled = !mouse;
                AutomationProperties.SetName(t.Button, InputName(pair.Key) + ": " + t.To.Text);
            }
        }

        public void Show(PadState s, Color light, double seconds)
        {
            picture.Show(s, light, seconds);
            Color lit = Look.Lit(light);
            foreach (var pair in tags)
            {
                var t = pair.Value;
                double level = picture.Level(pair.Key);
                Look.Set(t.Line, Look.Mix(t.Hot ? Look.Text : idleLine, lit, level));
                Look.Set(t.Border, Look.Mix(t.Hot ? idleLine : idleBorder, lit, level));
            }
        }
    }
}

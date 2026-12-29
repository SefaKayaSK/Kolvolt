using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Kolvolt
{
    /// <summary>Shared colours and the choice to keep things still when Windows animations are switched off.</summary>
    static class Look
    {
        public static readonly Color Body = Color.FromRgb(0x2A, 0x30, 0x37), Edge = Color.FromRgb(0x47, 0x4F, 0x59), Part = Color.FromRgb(0x3E, 0x46, 0x50),
            Ink = Color.FromRgb(0xC4, 0xCA, 0xD1), Dark = Color.FromRgb(0x15, 0x18, 0x1C), Text = Color.FromRgb(0xE9, 0xEC, 0xEF);

        public static bool Animated { get { return SystemParameters.ClientAreaAnimation; } }

        public static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }
        public static Color FromRgb(int c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }

        /// <summary>The light bar colour as used for pressed buttons. Very dark colours would hardly show on the dark body.</summary>
        public static Color Lit(Color light) { return Mix(light, Colors.White, 0.15); }

        public static void Set(SolidColorBrush b, Color c) { if (b.Color != c) b.Color = c; }

        /// <summary>Text that stays readable on the given colour.</summary>
        public static Color InkOn(Color c) { return c.R * 0.3 + c.G * 0.59 + c.B * 0.11 > 140 ? Dark : Colors.White; }
    }

    /// <summary>A drawn controller that shows live what the real one is doing. All coordinates are in a 400 x 262 space.</summary>
    sealed class PadPicture : Canvas
    {
        public const double W = 400, H = 262;
        const double FadeSeconds = 0.2, StickTravel = 9;

        sealed class Part
        {
            public readonly SolidColorBrush Fill = new SolidColorBrush(Look.Part), Ink = new SolidColorBrush(Look.Ink);
            public readonly ScaleTransform Press = new ScaleTransform(1, 1);
            public double Level;     // 0 to 1, falls slowly after release
            public bool Hot;         // the mouse is over it or over its label
            public Point Anchor;     // where a label line ends
        }

        readonly Dictionary<PadInput, Part> parts = new Dictionary<PadInput, Part>();
        readonly TranslateTransform leftStick = new TranslateTransform(), rightStick = new TranslateTransform();
        readonly SolidColorBrush light = new SolidColorBrush(Look.Edge);
        readonly Ellipse[] fingers = new Ellipse[2];
        readonly bool clickable;

        public event Action<PadInput> Clicked;
        public event Action<PadInput, bool> Hovered;

        public PadPicture(bool clickable)
        {
            this.clickable = clickable;
            Width = W; Height = H;
            IsHitTestVisible = clickable;
            UseLayoutRounding = false; SnapsToDevicePixels = false; // it is shown scaled
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            Trigger(PadInput.L2, PadInput.L1, "L2", "L1", false);
            Trigger(PadInput.R2, PadInput.R1, "R2", "R1", true);
            Children.Add(new Path
            {
                Data = Geometry.Parse("M 96,50 C 68,46 50,60 41,90 L 13,192 C 3,230 20,254 45,252 C 66,250 78,230 95,206 C 104,194 116,190 132,190 L 268,190 C 284,190 296,194 305,206 C 322,230 334,250 355,252 C 380,254 397,230 387,192 L 359,90 C 350,60 332,46 304,50 Z"),
                Fill = new SolidColorBrush(Look.Body), Stroke = new SolidColorBrush(Look.Edge), StrokeThickness = 1.5
            });

            var pad = Add(PadInput.Touchpad, new Rectangle { Width = 136, Height = 62, RadiusX = 8, RadiusY = 8 }, 132, 46, new Point(200, 46));
            AddFixed(new Rectangle { Width = 92, Height = 4, RadiusX = 2, RadiusY = 2, Fill = light }, 154, 51);
            for (int i = 0; i < 2; i++)
            {
                fingers[i] = new Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush(Look.Text), Visibility = Visibility.Collapsed };
                AddFixed(fingers[i], 0, 0);
            }

            Add(PadInput.Share, new Rectangle { Width = 9, Height = 19, RadiusX = 4.5, RadiusY = 4.5 }, 114, 60, new Point(114, 69));
            Add(PadInput.Options, new Rectangle { Width = 9, Height = 19, RadiusX = 4.5, RadiusY = 4.5 }, 277, 60, new Point(286, 69));

            // Direction pad: four arms that point at the middle
            foreach (var arm in new[]
            {
                new { Input = PadInput.Up, Angle = 0.0, Anchor = new Point(82, 85) }, new { Input = PadInput.Right, Angle = 90.0, Anchor = new Point(101, 121) },
                new { Input = PadInput.Down, Angle = 180.0, Anchor = new Point(82, 141) }, new { Input = PadInput.Left, Angle = 270.0, Anchor = new Point(54, 113) }
            })
            {
                var g = Geometry.Parse("M 73,87 Q 73,84 76,84 L 88,84 Q 91,84 91,87 L 91,101 L 82,110 L 73,101 Z").Clone();
                g.Transform = new RotateTransform(arm.Angle, 82, 113);
                Add(arm.Input, new Path { Data = g }, 0, 0, arm.Anchor, new Point(82, 113));
                var a = Geometry.Parse("M 78.5,94 L 82,89.5 L 85.5,94 Z").Clone();
                a.Transform = new RotateTransform(arm.Angle, 82, 113);
                AddFixed(new Path { Data = a, Fill = parts[arm.Input].Ink }, 0, 0);
            }

            Face(PadInput.Triangle, 318, 86, "M -5,3.8 L 0,-5 L 5,3.8 Z");
            Face(PadInput.Circle, 345, 113, null);
            Face(PadInput.Cross, 318, 140, "M -4.2,-4.2 L 4.2,4.2 M 4.2,-4.2 L -4.2,4.2");
            Face(PadInput.Square, 291, 113, "M -4.2,-4.2 L 4.2,-4.2 L 4.2,4.2 L -4.2,4.2 Z");

            Add(PadInput.PS, new Ellipse { Width = 20, Height = 20 }, 190, 146, new Point(200, 166));
            Label("PS", PadInput.PS, 200, 156, 8.5);

            Stick(PadInput.L3, 145, 160, leftStick);
            Stick(PadInput.R3, 255, 160, rightStick);
        }

        void AddFixed(UIElement e, double x, double y) { SetLeft(e, x); SetTop(e, y); e.IsHitTestVisible = false; Children.Add(e); }

        Part Add(PadInput input, Shape shape, double x, double y, Point anchor, Point? middle = null)
        {
            var p = new Part { Anchor = anchor };
            parts[input] = p;
            shape.Fill = p.Fill;
            shape.Stroke = new SolidColorBrush(Look.Edge);
            shape.StrokeThickness = 1;
            if (middle == null) shape.RenderTransformOrigin = new Point(0.5, 0.5);
            else { p.Press.CenterX = middle.Value.X; p.Press.CenterY = middle.Value.Y; }
            shape.RenderTransform = p.Press;
            SetLeft(shape, x); SetTop(shape, y);
            if (clickable)
            {
                shape.Cursor = System.Windows.Input.Cursors.Hand;
                shape.MouseEnter += delegate { if (Hovered != null) Hovered(input, true); };
                shape.MouseLeave += delegate { if (Hovered != null) Hovered(input, false); };
                shape.MouseLeftButtonUp += delegate { if (Clicked != null) Clicked(input); };
            }
            Children.Add(shape);
            return p;
        }

        void Label(string text, PadInput input, double x, double y, double size)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, Foreground = parts[input].Ink, Width = 40, TextAlignment = TextAlignment.Center };
            AddFixed(t, x - 20, y - size * 0.72);
        }

        void Trigger(PadInput trigger, PadInput bumper, string triggerText, string bumperText, bool right)
        {
            Func<double, double> x = v => right ? W - v : v;
            var t = Geometry.Parse("M 72,28 C 72,12 80,2 92,2 L 104,2 C 114,2 120,10 121,28 Z").Clone();
            var b = Geometry.Parse("M 64,46 C 66,36 72,32 82,32 L 116,32 C 122,32 126,36 126,44 L 126,56 L 64,56 Z").Clone();
            if (right) t.Transform = b.Transform = new ScaleTransform(-1, 1, W / 2, 0);
            Add(trigger, new Path { Data = t }, 0, 0, new Point(x(75), 15), new Point(x(96), 28));
            Add(bumper, new Path { Data = b }, 0, 0, new Point(x(68), 39), new Point(x(95), 50));
            Label(triggerText, trigger, x(97), 16, 10);
            Label(bumperText, bumper, x(97), 40, 10);
        }

        void Face(PadInput input, double x, double y, string glyph)
        {
            Add(input, new Ellipse { Width = 25, Height = 25 }, x - 12.5, y - 12.5, Beside(input, x, y));
            Shape g = glyph == null ? (Shape)new Ellipse { Width = 10.5, Height = 10.5 } : new Path { Data = Geometry.Parse(glyph) };
            g.Stroke = parts[input].Ink;
            g.StrokeThickness = 1.6;
            AddFixed(g, glyph == null ? x - 5.25 : x, glyph == null ? y - 5.25 : y);
        }
        static Point Beside(PadInput i, double x, double y)
        {
            return i == PadInput.Triangle ? new Point(x + 6, y - 11) : i == PadInput.Cross ? new Point(x + 6, y + 11) : i == PadInput.Circle ? new Point(x + 12.5, y) : new Point(x, y + 12.5);
        }

        void Stick(PadInput input, double x, double y, TranslateTransform move)
        {
            AddFixed(new Ellipse { Width = 56, Height = 56, Fill = new SolidColorBrush(Look.Dark), Stroke = new SolidColorBrush(Look.Edge), StrokeThickness = 1.5 }, x - 28, y - 28);
            var cap = new Ellipse { Width = 38, Height = 38 };
            Add(input, cap, x - 19, y - 19, new Point(x + (x < W / 2 ? -20 : 20), y + 20));
            var both = new TransformGroup();
            both.Children.Add(parts[input].Press);
            both.Children.Add(move);
            cap.RenderTransform = both;
            AddFixed(new Ellipse { Width = 26, Height = 26, Stroke = parts[input].Ink, StrokeThickness = 1, Opacity = 0.35, RenderTransform = move }, x - 13, y - 13);
        }

        /// <summary>Where a label line should end.</summary>
        public Point Anchor(PadInput input) { return parts[input].Anchor; }

        /// <summary>How brightly a part is lit, for labels that follow it.</summary>
        public double Level(PadInput input) { return Math.Min(1, parts[input].Level); }

        /// <summary>Lights a part up for a moment.</summary>
        public void Flash(PadInput input) { if (Look.Animated) parts[input].Level = 3; }

        /// <summary>The part that glows on and off because the user is choosing its job.</summary>
        public PadInput? Pulse;
        double time;

        public void SetHot(PadInput input, bool on) { parts[input].Hot = on; }

        /// <summary>Called for every frame. A null state shows a resting controller.</summary>
        public void Show(PadState s, Color lightColor, double seconds)
        {
            Look.Set(light, s == null ? Look.Edge : lightColor);
            time += seconds;
            Color lit = Look.Lit(lightColor), ink = Look.InkOn(lit);
            foreach (var pair in parts)
            {
                var p = pair.Value;
                double now = s == null ? 0 : XboxReport.Level(s, pair.Key) / 255.0;
                p.Level = now >= p.Level || !Look.Animated ? now : Math.Max(now, p.Level - seconds / FadeSeconds);
                double level = Math.Min(1, p.Level);
                if (Pulse == pair.Key) level = Math.Max(level, Look.Animated ? 0.5 - 0.35 * Math.Cos(time * 5) : 0.6);
                Look.Set(p.Fill, Look.Mix(p.Hot ? Color.FromRgb(0x5A, 0x64, 0x70) : Look.Part, lit, level));
                Look.Set(p.Ink, Look.Mix(Look.Ink, ink, level));
                double scale = 1 - (pair.Key == PadInput.Touchpad ? 0.02 : 0.07) * level;
                if (p.Press.ScaleX != scale) p.Press.ScaleX = p.Press.ScaleY = scale;
            }
            if (s == null) { Move(leftStick, 128, 128); Move(rightStick, 128, 128); }
            else { Move(leftStick, s.LX, s.LY); Move(rightStick, s.RX, s.RY); }
            if (s == null) fingers[0].Visibility = fingers[1].Visibility = Visibility.Collapsed;
            else if (s.HasTouch) { Finger(fingers[0], s.Finger1); Finger(fingers[1], s.Finger2); }
        }

        static void Move(TranslateTransform t, byte x, byte y)
        {
            double dx = (x - 128) / 127.0, dy = (y - 128) / 127.0, far = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            dx *= StickTravel / far; dy *= StickTravel / far;
            if (t.X != dx) t.X = dx;
            if (t.Y != dy) t.Y = dy;
        }

        static void Finger(Ellipse e, Finger f)
        {
            e.Visibility = f.Down ? Visibility.Visible : Visibility.Collapsed;
            if (!f.Down) return;
            SetLeft(e, 132 + Math.Min(1, f.X / 1920.0) * 122);
            SetTop(e, 46 + Math.Min(1, f.Y / 942.0) * 48);
        }
    }

    /// <summary>The touchpad seen from above, with the fingers on it.</summary>
    sealed class TouchView : Canvas
    {
        const double PadW = 300, PadH = 147, Dot = 22;
        readonly Ellipse[] fingers = new Ellipse[2];
        readonly SolidColorBrush edge = new SolidColorBrush(Look.Edge);

        public TouchView()
        {
            Width = PadW; Height = PadH;
            Children.Add(new Rectangle { Width = PadW, Height = PadH, RadiusX = 12, RadiusY = 12, Fill = new SolidColorBrush(Look.Dark), Stroke = edge, StrokeThickness = 1.5 });
            for (int i = 0; i < 2; i++)
            {
                fingers[i] = new Ellipse { Width = Dot, Height = Dot, Fill = new SolidColorBrush(Look.Text), Visibility = Visibility.Collapsed };
                Children.Add(fingers[i]);
            }
        }

        public void Show(PadState s, Color light)
        {
            Look.Set(edge, s != null && (s.Buttons & Ds4Button.Touchpad) != 0 ? Look.Lit(light) : Look.Edge);
            if (s != null && !s.HasTouch) return;
            for (int i = 0; i < 2; i++)
            {
                Finger f = s == null ? new Finger() : i == 0 ? s.Finger1 : s.Finger2;
                fingers[i].Visibility = f.Down ? Visibility.Visible : Visibility.Collapsed;
                SetLeft(fingers[i], Math.Min(1, f.X / 1920.0) * (PadW - Dot));
                SetTop(fingers[i], Math.Min(1, f.Y / 942.0) * (PadH - Dot));
            }
        }
    }

    /// <summary>One stick seen from above, with the ignored middle.</summary>
    sealed class StickView : Canvas
    {
        const double Size = 132, R = Size / 2, Dot = 14;
        readonly Ellipse dead = new Ellipse { Fill = new SolidColorBrush(Color.FromArgb(0x50, 0xF2, 0xB8, 0x4B)), Stroke = new SolidColorBrush(Color.FromRgb(0xF2, 0xB8, 0x4B)), StrokeThickness = 1 };
        readonly Ellipse dot = new Ellipse { Width = Dot, Height = Dot, Fill = new SolidColorBrush(Look.Text) };

        public StickView()
        {
            Width = Height = Size;
            Children.Add(new Ellipse { Width = Size, Height = Size, Fill = new SolidColorBrush(Look.Dark), Stroke = new SolidColorBrush(Look.Edge), StrokeThickness = 1.5 });
            Children.Add(new Line { X1 = R, X2 = R, Y1 = 8, Y2 = Size - 8, Stroke = new SolidColorBrush(Look.Body), StrokeThickness = 1 });
            Children.Add(new Line { Y1 = R, Y2 = R, X1 = 8, X2 = Size - 8, Stroke = new SolidColorBrush(Look.Body), StrokeThickness = 1 });
            Children.Add(dead);
            Children.Add(dot);
        }

        public void Show(byte x, byte y, int deadPercent, bool connected)
        {
            const double reach = R - Dot / 2;
            double d = deadPercent / 100.0 * reach * 2;
            if (dead.Width != d) { dead.Width = dead.Height = d; SetLeft(dead, R - d / 2); SetTop(dead, R - d / 2); }
            dead.Visibility = deadPercent > 0 ? Visibility.Visible : Visibility.Collapsed;
            double dx = (x - 128) / 127.0, dy = (y - 128) / 127.0, far = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            SetLeft(dot, R + dx / far * reach - Dot / 2);
            SetTop(dot, R + dy / far * reach - Dot / 2);
            dot.Opacity = connected ? 1 : 0.3;
        }
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Kolvolt
{
    /// <summary>Checks the drawn controller without opening a window: every part can be clicked and lights up.</summary>
    static class Gorsel
    {
        static int failed;
        static void Check(string name, bool ok, string detail) { Console.WriteLine((ok ? "GECTI  " : "KALDI  ") + name + (detail == "" ? "" : "  -> " + detail)); if (!ok) failed++; }

        static PadState State(PadInput i)
        {
            var s = new PadState { LX = 128, LY = 128, RX = 128, RY = 128, Dpad = 8 };
            var b = new[] { Ds4Button.Cross, Ds4Button.Circle, Ds4Button.Square, Ds4Button.Triangle, Ds4Button.L1, Ds4Button.R1, Ds4Button.None, Ds4Button.None, Ds4Button.L3, Ds4Button.R3, Ds4Button.Share, Ds4Button.Options, Ds4Button.PS, Ds4Button.Touchpad };
            if (i == PadInput.L2) s.L2 = 255; else if (i == PadInput.R2) s.R2 = 255;
            else if (i >= PadInput.Up) s.Dpad = i == PadInput.Up ? 0 : i == PadInput.Right ? 2 : i == PadInput.Down ? 4 : 6;
            else s.Buttons = b[(int)i];
            return s;
        }

        [STAThread]
        static int Main()
        {
            // The middle of every part in the drawing's own coordinates, off its letters and marks where there is room.
            var at = new[] { P(318, 140), P(345, 113), P(291, 113), P(318, 86), P(97, 40), P(303, 40), P(97, 16), P(303, 16), P(145, 160), P(255, 160), P(118, 70), P(281, 70), P(200, 156), P(200, 80), P(82, 92), P(82, 134), P(61, 113), P(103, 113) };
            var inputs = (PadInput[])Enum.GetValues(typeof(PadInput));

            var picture = new PadPicture(true);
            PadInput? clicked = null;
            picture.Clicked += i => clicked = i;
            picture.Measure(new Size(400, 262)); picture.Arrange(new Rect(0, 0, 400, 262)); picture.UpdateLayout();
            var wrong = inputs.Where(i =>
            {
                clicked = null;
                // InputHitTest needs a window; this follows the same rule about what a click passes through.
                UIElement hit = null;
                VisualTreeHelper.HitTest(picture,
                    v => v is UIElement && v != picture && !((UIElement)v).IsHitTestVisible ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue,
                    r => { hit = r.VisualHit as UIElement; return HitTestResultBehavior.Stop; }, new PointHitTestParameters(at[(int)i]));
                if (hit != null) hit.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                return clicked != i;
            }).ToArray();
            Check("koldaki her tusa tiklanabiliyor", wrong.Length == 0, string.Join(" ", wrong));

            wrong = inputs.Where(i =>
            {
                picture.Show(null, Colors.Red, 5);
                picture.Show(State(i), Colors.Red, 0.016);
                return inputs.Any(o => picture.Level(o) > 0.5 != (o == i));
            }).ToArray();
            Check("basilan tus, yalnizca o tus yaniyor", wrong.Length == 0, string.Join(" ", wrong));
            picture.Show(State(PadInput.Cross), Colors.Red, 0.016);
            picture.Show(null, Colors.Red, 1);
            Check("birakinca sonuyor", inputs.All(i => picture.Level(i) == 0), "");

            ResourceDictionary theme;
            using (var s = System.IO.File.OpenRead(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\src\Theme.xaml"))) theme = (ResourceDictionary)XamlReader.Load(s);
            var map = new MapView(new ContentControl { Resources = theme }, delegate { });
            var p = new Profile();
            map.Fill(p);
            map.Measure(new Size(640, 396)); map.Arrange(new Rect(0, 0, 640, 396)); map.UpdateLayout();
            var tags = map.Children.OfType<Button>().ToArray();
            var spots = tags.Select(b => new Rect(Canvas.GetLeft(b), Canvas.GetTop(b), b.Width, b.Height)).ToArray();
            bool apart = !spots.Where((a, i) => spots.Skip(i + 1).Any(b => a.IntersectsWith(b))).Any() && spots.All(r => new Rect(0, 0, 640, 396).Contains(r));
            Check("etiketler: hepsi var, ust uste binmiyor", tags.Length == inputs.Length && apart, tags.Length.ToString());
            Func<string[]> names = () => tags.Select(b => System.Windows.Automation.AutomationProperties.GetName(b)).ToArray();
            p.Map[(int)PadInput.R1] = XboxOutput.Y; map.Fill(p);
            Check("etiketler: degisen tus yaziyor", names().Contains("R1: Y"), "");
            p.Touch = TouchMode.Always; map.Fill(p);
            Check("etiketler: fareyken dokunmatik degistirilemiyor", tags.Count(b => !b.IsEnabled) == 1, "");
            p.Touch = TouchMode.Off;
            foreach (bool english in new[] { false, true })
            {
                typeof(Lang).GetProperty("English").SetValue(null, english, null);
                var tight = new System.Collections.Generic.List<string>();
                foreach (XboxOutput o in Enum.GetValues(typeof(XboxOutput)))
                {
                    for (int i = 0; i < p.Map.Length; i++) p.Map[i] = o;
                    map.Fill(p);
                    foreach (var b in tags)
                    {
                        double need = 22; // padding and border
                        foreach (UIElement part in ((DockPanel)b.Content).Children) { part.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); need += part.DesiredSize.Width; }
                        if (need > b.Width) tight.Add(System.Windows.Automation.AutomationProperties.GetName(b));
                    }
                }
                Check("etiketler: yazilar sigiyor, " + (english ? "Ingilizce" : "Turkce"), tight.Count == 0, string.Join(", ", tight.Take(5)));
            }
            Console.WriteLine(failed == 0 ? "TUMU GECTI" : failed + " TEST KALDI");
            return failed;
        }
        static Point P(double x, double y) { return new Point(x, y); }
    }
}

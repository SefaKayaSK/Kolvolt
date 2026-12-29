using System;
using System.Runtime.InteropServices;

namespace Kolvolt
{
    struct Finger { public bool Down; public int Id, X, Y; }

    interface IMouse
    {
        void Move(int dx, int dy);
        void Press(bool right, bool down);
        void Wheel(int amount);
    }

    /// <summary>Sends mouse input to Windows.</summary>
    sealed class SystemMouse : IMouse
    {
        [StructLayout(LayoutKind.Sequential)] struct MouseInput { public int X, Y, Data; public uint Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] struct Input { public int Type; public MouseInput Mouse; } // type 0 = mouse
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint count, Input[] inputs, int size);

        static bool Send(uint flags, int x, int y, int data)
        {
            var i = new Input { Mouse = new MouseInput { X = x, Y = y, Data = data, Flags = flags } };
            return SendInput(1, new[] { i }, Marshal.SizeOf(typeof(Input))) == 1;
        }

        internal static bool Works() { return Send(1, 0, 0, 0); }
        public void Move(int dx, int dy) { Send(1, dx, dy, 0); }
        public void Press(bool right, bool down) { Send(right ? (down ? 8u : 16u) : (down ? 2u : 4u), 0, 0, 0); }
        public void Wheel(int amount) { Send(0x800, 0, 0, amount); }
    }

    /// <summary>
    /// Turns the touchpad into a mouse: one finger moves, two fingers scroll, a tap or a press clicks,
    /// and doing it with two fingers is a right click.
    /// </summary>
    sealed class TouchMouse
    {
        const int TapMs = 220, TapSlack = 30, StartSlack = 6;
        const double PixelsPerUnit = 0.8, WheelPerUnit = 1.2;

        readonly IMouse mouse;
        Finger a, b;               // as last reported
        int fingers, mostFingers;  // now, and since the first one came down
        int startX, startY, startTime, travelled;
        bool moving, pressed, held, heldRight;
        double restX, restY, restWheel;

        public TouchMouse(IMouse mouse) { this.mouse = mouse; }

        public void Process(PadState s, int speed, int now)
        {
            if (s.HasTouch) Track(s.Finger1, s.Finger2, speed / 100.0, now);

            bool click = (s.Buttons & Ds4Button.Touchpad) != 0;
            if (click && !held)
            {
                held = pressed = true;
                heldRight = fingers >= 2;
                mouse.Press(heldRight, true);
            }
            else if (!click) LetGo();
        }

        void Track(Finger na, Finger nb, double speed, int now)
        {
            // Finger one may lift first, which leaves only the second slot filled.
            Finger main = na.Down ? na : nb, before = a.Down ? a : b;
            int count = (na.Down ? 1 : 0) + (nb.Down ? 1 : 0);

            if (count > 0 && fingers == 0)
            {
                startX = main.X; startY = main.Y; startTime = now;
                travelled = mostFingers = 0;
                moving = pressed = false;
                restX = restY = restWheel = 0;
            }
            else if (count > 0 && count == fingers && main.Id == before.Id)
            {
                int dx = main.X - before.X, dy = main.Y - before.Y;
                travelled = Math.Max(travelled, Math.Abs(main.X - startX) + Math.Abs(main.Y - startY));
                if (travelled > StartSlack) moving = true;
                if (moving && count == 1)
                {
                    restX += dx * PixelsPerUnit * speed; restY += dy * PixelsPerUnit * speed;
                    int mx = (int)restX, my = (int)restY;
                    restX -= mx; restY -= my;
                    if (mx != 0 || my != 0) mouse.Move(mx, my);
                }
                else if (moving)
                {
                    restWheel += dy * WheelPerUnit * speed; // like a touch screen: the page follows the fingers
                    int w = (int)restWheel;
                    restWheel -= w;
                    if (w != 0) mouse.Wheel(w);
                }
            }
            else if (count == 0 && fingers > 0 && !pressed && !held && travelled <= TapSlack && now - startTime <= TapMs)
            {
                bool right = mostFingers >= 2;
                mouse.Press(right, true);
                mouse.Press(right, false);
            }
            mostFingers = Math.Max(mostFingers, count);
            fingers = count;
            a = na; b = nb;
        }

        void LetGo()
        {
            if (!held) return;
            held = false;
            mouse.Press(heldRight, false);
        }

        /// <summary>For when the pad leaves or the mode is switched off: never leaves a button stuck.</summary>
        public void Release()
        {
            LetGo();
            fingers = 0;
            a = b = new Finger();
        }
    }
}

using System;

namespace Kolvolt
{
    [Flags]
    enum Ds4Button
    {
        None = 0,
        Square = 0x10, Cross = 0x20, Circle = 0x40, Triangle = 0x80,
        L1 = 0x100, R1 = 0x200, L2 = 0x400, R2 = 0x800,
        Share = 0x1000, Options = 0x2000, L3 = 0x4000, R3 = 0x8000,
        PS = 0x10000, Touchpad = 0x20000
    }

    sealed class PadState
    {
        public byte LX, LY, RX, RY, L2, R2;
        public int Dpad;             // 0 = up, clockwise to 7; 8 = released
        public Ds4Button Buttons;
        public bool HasBattery;      // false for the short Bluetooth report
        public Battery Battery;
        public bool HasTouch;        // false when the report brings no news from the touchpad
        public Finger Finger1, Finger2;
    }

    struct Battery
    {
        public int Percent;          // the pad reports in steps of 10
        public bool Charging, Full, Fault;

        /// <summary>Low four bits are the level, bit 4 says a cable is plugged in.</summary>
        public static Battery Decode(byte status)
        {
            int level = status & 0x0F;
            bool cable = (status & 0x10) != 0;
            var b = new Battery();
            if (cable && level > 11) { b.Fault = true; return b; }
            b.Percent = level == 0 ? 5 : Math.Min(level, 10) * 10;
            b.Full = cable && level == 11;
            b.Charging = cable && !b.Full;
            return b;
        }
    }

    static class Ds4Protocol
    {
        const int BtLength = 78, BtCrcAt = 74;

        public static bool IsFullReport(byte[] r, bool bluetooth) { return !bluetooth || r[0] == 0x11; }

        public static bool TryParse(byte[] r, int length, bool bluetooth, out PadState state)
        {
            state = null;
            int o; bool full;
            if (!bluetooth && r[0] == 0x01 && length >= 64) { o = 1; full = true; }
            else if (bluetooth && r[0] == 0x11 && length >= BtLength)
            {
                // These pads send a scrambled packet right after switching modes; the checksum catches it.
                if (Crc(0xA1, r, BtCrcAt) != BitConverter.ToUInt32(r, BtCrcAt)) return false;
                o = 3; full = true;
            }
            else if (bluetooth && r[0] == 0x01 && length >= 10) { o = 1; full = false; }
            else return false;

            var s = new PadState();
            s.LX = r[o]; s.LY = r[o + 1]; s.RX = r[o + 2]; s.RY = r[o + 3];
            s.Dpad = Math.Min(r[o + 4] & 0x0F, 8);
            s.Buttons = (Ds4Button)((r[o + 4] & 0xF0) | r[o + 5] << 8 | (r[o + 6] & 0x03) << 16);
            s.L2 = r[o + 7]; s.R2 = r[o + 8];
            if (full)
            {
                s.HasBattery = true;
                s.Battery = Battery.Decode(r[o + 29]);
                int touches = r[o + 32]; // several readings may come together, the newest last
                if (touches >= 1 && touches <= (bluetooth ? 4 : 3))
                {
                    int t = o + 34 + 9 * (touches - 1);
                    s.HasTouch = true;
                    s.Finger1 = ReadFinger(r, t);
                    s.Finger2 = ReadFinger(r, t + 4);
                }
            }
            state = s;
            return true;
        }

        static Finger ReadFinger(byte[] r, int at)
        {
            return new Finger { Down = (r[at] & 0x80) == 0, Id = r[at] & 0x7F, X = r[at + 1] | (r[at + 2] & 0x0F) << 8, Y = r[at + 2] >> 4 | r[at + 3] << 4 };
        }

        public static byte[] BuildOutput(bool bluetooth, int reportLength, byte weak, byte strong, byte red, byte green, byte blue)
        {
            var b = new byte[Math.Max(reportLength, bluetooth ? BtLength : 32)];
            int o;
            if (bluetooth) { b[0] = 0x11; b[1] = 0xC0; o = 3; }
            else { b[0] = 0x05; o = 1; }
            b[o] = 0x07; // motors, light bar colour, light bar blink
            b[o + 3] = weak; b[o + 4] = strong;
            b[o + 5] = red; b[o + 6] = green; b[o + 7] = blue;
            if (bluetooth) BitConverter.GetBytes(Crc(0xA2, b, BtCrcAt)).CopyTo(b, BtCrcAt);
            return b;
        }

        static readonly uint[] table = MakeTable();
        static uint[] MakeTable()
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320 : c >> 1;
                t[i] = c;
            }
            return t;
        }

        /// <summary>CRC-32 over the Bluetooth transaction byte followed by the report.</summary>
        public static uint Crc(byte seed, byte[] data, int count)
        {
            uint c = table[(0xFFFFFFFF ^ seed) & 0xFF] ^ 0x00FFFFFF;
            for (int i = 0; i < count; i++) c = table[(c ^ data[i]) & 0xFF] ^ (c >> 8);
            return ~c;
        }
    }

    struct XboxReport
    {
        public ushort Buttons;
        public byte LT, RT;
        public short LX, LY, RX, RY;

        const ushort Up = 1, Down = 2, Left = 4, Right = 8, Start = 0x10, Back = 0x20, LS = 0x40, RS = 0x80,
            LB = 0x100, RB = 0x200, Guide = 0x400, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;

        // By XboxOutput. The triggers are not buttons and stay 0.
        static readonly ushort[] bits = { 0, A, B, X, Y, LB, RB, 0, 0, LS, RS, Back, Start, Guide, Up, Down, Left, Right };

        // By PadInput. The triggers and the four directions are read separately.
        static readonly Ds4Button[] buttons =
        {
            Ds4Button.Cross, Ds4Button.Circle, Ds4Button.Square, Ds4Button.Triangle, Ds4Button.L1, Ds4Button.R1, Ds4Button.None, Ds4Button.None,
            Ds4Button.L3, Ds4Button.R3, Ds4Button.Share, Ds4Button.Options, Ds4Button.PS, Ds4Button.Touchpad
        };

        const int TriggerAsButton = 30; // how far a trigger must go to count as a press

        /// <summary>How hard an input is pressed, 0 to 255.</summary>
        public static int Level(PadState s, PadInput input)
        {
            switch (input)
            {
                case PadInput.L2: return s.L2;
                case PadInput.R2: return s.R2;
                case PadInput.Up: return s.Dpad == 7 || s.Dpad <= 1 ? 255 : 0;
                case PadInput.Right: return s.Dpad >= 1 && s.Dpad <= 3 ? 255 : 0;
                case PadInput.Down: return s.Dpad >= 3 && s.Dpad <= 5 ? 255 : 0;
                case PadInput.Left: return s.Dpad >= 5 && s.Dpad <= 7 ? 255 : 0;
                default: return (s.Buttons & buttons[(int)input]) != 0 ? 255 : 0;
            }
        }

        public static XboxReport From(PadState s, Profile p)
        {
            var r = new XboxReport();
            for (int i = 0; i < p.Map.Length; i++)
            {
                if (i == (int)PadInput.Touchpad && p.TouchMouse) continue;
                int level = Level(s, (PadInput)i);
                if (level == 0) continue;
                var to = p.Map[i];
                if (to == XboxOutput.LT) r.LT = (byte)Math.Max(r.LT, level);
                else if (to == XboxOutput.RT) r.RT = (byte)Math.Max(r.RT, level);
                else if (level >= TriggerAsButton) r.Buttons |= bits[(int)to];
            }
            Stick(s.LX, s.LY, p.LeftDeadZone, out r.LX, out r.LY);
            Stick(s.RX, s.RY, p.RightDeadZone, out r.RX, out r.RY);
            return r;
        }

        /// <summary>Ignores small movements around the centre, then ramps up from zero so that nothing jumps at the edge.</summary>
        static void Stick(byte x, byte y, int deadZone, out short outX, out short outY)
        {
            outX = Axis(x); outY = Flip(y);
            if (deadZone <= 0) return;
            double far = Distance(x, y), dead = deadZone / 100.0;
            if (far >= 1) return;
            double scale = far <= dead ? 0 : (far - dead) / (1 - dead) / far;
            outX = (short)(outX * scale); outY = (short)(outY * scale);
        }

        /// <summary>How far a stick is from its centre: 0 to 1, a little more in the corners.</summary>
        public static double Distance(byte x, byte y) { double a = (x - 128) / 127.0, b = (y - 128) / 127.0; return Math.Sqrt(a * a + b * b); }

        static short Axis(byte v) { int d = v - 128; return (short)(d >= 0 ? d * 32767 / 127 : d * 256); }
        static short Flip(byte v) { return (short)Math.Min(32767, -(int)Axis(v)); } // Xbox counts up as positive

        public bool SameAs(XboxReport o)
        {
            return Buttons == o.Buttons && LT == o.LT && RT == o.RT && LX == o.LX && LY == o.LY && RX == o.RX && RY == o.RY;
        }
    }
}

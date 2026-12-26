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
            if (full) { s.HasBattery = true; s.Battery = Battery.Decode(r[o + 29]); }
            state = s;
            return true;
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

        static readonly ushort[] dpad = { Up, Up | Right, Right, Right | Down, Down, Down | Left, Left, Left | Up, 0 };

        static readonly int[,] map =
        {
            { (int)Ds4Button.Cross, A }, { (int)Ds4Button.Circle, B }, { (int)Ds4Button.Square, X }, { (int)Ds4Button.Triangle, Y },
            { (int)Ds4Button.L1, LB }, { (int)Ds4Button.R1, RB }, { (int)Ds4Button.L3, LS }, { (int)Ds4Button.R3, RS },
            { (int)Ds4Button.Share, Back }, { (int)Ds4Button.Touchpad, Back }, { (int)Ds4Button.Options, Start }, { (int)Ds4Button.PS, Guide }
        };

        public static XboxReport From(PadState s)
        {
            int buttons = dpad[s.Dpad];
            for (int i = 0; i < map.GetLength(0); i++)
                if (((int)s.Buttons & map[i, 0]) != 0) buttons |= map[i, 1];
            return new XboxReport
            {
                Buttons = (ushort)buttons, LT = s.L2, RT = s.R2,
                LX = Axis(s.LX), LY = Flip(s.LY), RX = Axis(s.RX), RY = Flip(s.RY)
            };
        }

        static short Axis(byte v) { int d = v - 128; return (short)(d >= 0 ? d * 32767 / 127 : d * 256); }
        static short Flip(byte v) { return (short)Math.Min(32767, -(int)Axis(v)); } // Xbox counts up as positive

        public bool SameAs(XboxReport o)
        {
            return Buttons == o.Buttons && LT == o.LT && RT == o.RT && LX == o.LX && LY == o.LY && RX == o.RX && RY == o.RY;
        }
    }
}

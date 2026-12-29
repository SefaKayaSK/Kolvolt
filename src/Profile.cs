using System;
using System.Collections.Generic;
using System.Linq;

namespace Kolvolt
{
    /// <summary>Everything on the PS4 pad that can be given another job.</summary>
    enum PadInput { Cross, Circle, Square, Triangle, L1, R1, L2, R2, L3, R3, Share, Options, PS, Touchpad, Up, Down, Left, Right }

    /// <summary>What it can become on the virtual Xbox pad.</summary>
    enum XboxOutput { None, A, B, X, Y, LB, RB, LT, RT, LS, RS, Back, Start, Guide, Up, Down, Left, Right }

    /// <summary>When the touchpad is a mouse. Desktop: whenever no full screen program is in front.</summary>
    enum TouchMode { Off, Desktop, Always }

    /// <summary>
    /// How the pads behave, either in general or in one game. The window changes the fields while the pad
    /// threads read them; every field is a single value, so a reader sees the old or the new one.
    /// </summary>
    sealed class Profile
    {
        public const int MaxDeadZone = 40;

        static readonly XboxOutput[] standard =
        {
            XboxOutput.A, XboxOutput.B, XboxOutput.X, XboxOutput.Y, XboxOutput.LB, XboxOutput.RB, XboxOutput.LT, XboxOutput.RT, XboxOutput.LS, XboxOutput.RS,
            XboxOutput.Back, XboxOutput.Start, XboxOutput.Guide, XboxOutput.Back, XboxOutput.Up, XboxOutput.Down, XboxOutput.Left, XboxOutput.Right
        };

        public readonly string Exe;   // "game.exe", or null for the general settings
        public readonly string Title;
        public readonly XboxOutput[] Map = (XboxOutput[])standard.Clone();
        public int LeftDeadZone, RightDeadZone; // percent
        public TouchMode Touch;
        public int TouchSpeed = 100;            // percent

        public Profile() : this(null, null) { }
        public Profile(string exe, string title) { Exe = exe; Title = title; Touch = UsualTouch; }

        TouchMode UsualTouch { get { return Exe == null ? TouchMode.Desktop : TouchMode.Off; } }

        /// <summary>Whether the touchpad is a mouse at this moment.</summary>
        public bool TouchMouse { get { return Touch == TouchMode.Always || (Touch == TouchMode.Desktop && Profiles.OnDesktop); } }

        /// <summary>What an input does unless the user changes it.</summary>
        public static XboxOutput Standard(PadInput input) { return standard[(int)input]; }

        public void ResetMap() { standard.CopyTo(Map, 0); }

        public void CopyFrom(Profile p)
        {
            p.Map.CopyTo(Map, 0);
            LeftDeadZone = p.LeftDeadZone; RightDeadZone = p.RightDeadZone;
            Touch = p.Touch == TouchMode.Desktop && Exe != null ? TouchMode.Off : p.Touch; // a game is not the desktop
            TouchSpeed = p.TouchSpeed;
        }

        const string Prefix = "profil:";
        public static bool IsKey(string key) { return key.StartsWith(Prefix, StringComparison.Ordinal); }

        /// <summary>One line of the settings file. Only what differs from the standard is written.</summary>
        public string ToLine()
        {
            var parts = new List<string>();
            if (LeftDeadZone != 0) parts.Add("sol:" + LeftDeadZone);
            if (RightDeadZone != 0) parts.Add("sag:" + RightDeadZone);
            if (Touch != UsualTouch) parts.Add("fare:" + (Touch == TouchMode.Always ? "1" : Touch == TouchMode.Off ? "0" : "2"));
            if (TouchSpeed != 100) parts.Add("hiz:" + TouchSpeed);
            for (int i = 0; i < Map.Length; i++) if (Map[i] != standard[i]) parts.Add((PadInput)i + ":" + Map[i]);
            return Prefix + (Exe == null ? "genel" : Exe + "|" + Title) + "=" + string.Join(";", parts);
        }

        public static Profile Parse(string key, string value)
        {
            var name = key.Substring(Prefix.Length).Split(new[] { '|' }, 2);
            var p = name.Length == 2 ? new Profile(name[0], name[1]) : new Profile();
            foreach (string part in value.Split(';'))
            {
                var kv = part.Split(':');
                if (kv.Length != 2) continue;
                int n; PadInput from; XboxOutput to;
                bool number = int.TryParse(kv[1], out n);
                if (kv[0] == "sol" && number) p.LeftDeadZone = Limit(n, 0, MaxDeadZone);
                else if (kv[0] == "sag" && number) p.RightDeadZone = Limit(n, 0, MaxDeadZone);
                else if (kv[0] == "fare") p.Touch = kv[1] == "1" ? TouchMode.Always : kv[1] == "2" ? TouchMode.Desktop : TouchMode.Off;
                else if (kv[0] == "hiz" && number) p.TouchSpeed = Limit(n, 25, 300);
                else if (!number && Known(kv[0], out from) && Known(kv[1], out to)) p.Map[(int)from] = to;
            }
            return p;
        }

        /// <summary>Only a name from the list. Enum.TryParse alone also takes numbers and mixtures that mean nothing here.</summary>
        static bool Known<T>(string name, out T value) where T : struct { return Enum.TryParse(name, out value) && Enum.IsDefined(typeof(T), name); }

        static int Limit(int v, int min, int max) { return Math.Max(min, Math.Min(max, v)); }
    }

    /// <summary>The general settings, one set per game, and which of them applies now.</summary>
    static class Profiles
    {
        static readonly List<Profile> games = new List<Profile>(); // window thread only
        static volatile Profile active = new Profile();
        static volatile bool onDesktop = true;

        /// <summary>False while a program fills the whole screen.</summary>
        public static bool OnDesktop { get { return onDesktop; } set { onDesktop = value; } }

        public static Profile General { get; private set; }
        public static IList<Profile> Games { get { return games; } }
        public static Profile Active { get { return active; } }

        static Profiles() { General = active; }

        public static void Load()
        {
            var saved = Settings.GetProfiles();
            games.Clear();
            games.AddRange(saved.Where(p => p.Exe != null));
            General = saved.FirstOrDefault(p => p.Exe == null) ?? new Profile();
            active = General;
        }

        public static void Save() { Settings.SetProfiles(new[] { General }.Concat(games)); }

        public static Profile Find(string exe) { return games.FirstOrDefault(p => string.Equals(p.Exe, exe, StringComparison.OrdinalIgnoreCase)); }

        /// <summary>A new game starts with a copy of the general settings.</summary>
        public static Profile Add(string exe, string title)
        {
            var p = Find(exe);
            if (p != null) return p;
            title = string.IsNullOrWhiteSpace(title) ? System.IO.Path.GetFileNameWithoutExtension(exe) : title;
            p = new Profile(Clean(exe), Clean(title));
            p.CopyFrom(General);
            games.Add(p);
            Save();
            return p;
        }

        static string Clean(string s) { return s.Replace('=', ' ').Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim(); }

        public static void Remove(Profile p)
        {
            if (!games.Remove(p)) return;
            if (active == p) active = General;
            Save();
        }

        /// <summary>Called with the program in front; null keeps things as they are.</summary>
        public static void Follow(string exe) { if (exe != null) active = Find(exe) ?? General; }
    }
}

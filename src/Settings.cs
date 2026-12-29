using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Kolvolt
{
    /// <summary>Everything the user has chosen, kept in Kolvolt.ayar next to the program.</summary>
    static class Settings
    {
        static readonly object gate = new object();
        static readonly string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Kolvolt.ayar");

        static bool loaded;
        static readonly Dictionary<string, int> colors = new Dictionary<string, int>();
        static HashSet<string> batteryLights = new HashSet<string>(); // pads whose light follows the battery
        static string language;                                       // "tr", "en" or null when the user has not picked one
        static int idleMinutes;                                       // 0 = never
        static bool hide;
        static string[] hideNotes = new string[0];
        static List<Profile> profiles = new List<Profile>();

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            string[] lines;
            try { lines = File.ReadAllLines(file); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (string line in lines)
            {
                int at = line.LastIndexOf('=');
                if (at < 1) continue;
                string key = line.Substring(0, at).Trim(), value = line.Substring(at + 1).Trim();
                int n;
                if (key == "dil") language = value == "tr" ? "tr" : "en";
                else if (key == "bosta") { if (int.TryParse(value, out n) && n >= 0 && n <= 240) idleMinutes = n; }
                else if (key == "gizle") hide = value == "1";
                else if (key == "gizlenen") hideNotes = Split(value);
                else if (key == "sarjrengi") batteryLights = new HashSet<string>(Split(value));
                else if (Profile.IsKey(key)) profiles.Add(Profile.Parse(key, value));
                else if (int.TryParse(value.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n)) colors[key] = n & 0xFFFFFF;
            }
        }

        static string[] Split(string s) { return s.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries); }

        static void Save()
        {
            var lines = new List<string>();
            if (language != null) lines.Add("dil=" + language);
            if (idleMinutes != 0) lines.Add("bosta=" + idleMinutes);
            if (hide) lines.Add("gizle=1");
            if (hideNotes.Length > 0) lines.Add("gizlenen=" + string.Join("|", hideNotes));
            if (batteryLights.Count > 0) lines.Add("sarjrengi=" + string.Join("|", batteryLights));
            lines.AddRange(colors.Select(c => c.Key + "=#" + c.Value.ToString("X6")));
            lines.AddRange(profiles.Select(p => p.ToLine()));
            try
            {
                // Written aside first, so that a power cut cannot leave half a file.
                string draft = file + ".yeni";
                File.WriteAllLines(draft, lines);
                if (File.Exists(file)) File.Replace(draft, file, null);
                else File.Move(draft, file);
            }
            catch (IOException) { }                  // read-only folder: the choice still applies until exit
            catch (UnauthorizedAccessException) { }
        }

        static T Read<T>(Func<T> get) { lock (gate) { Load(); return get(); } }
        static void Write(Action set) { lock (gate) { Load(); set(); Save(); } }

        public static int GetColor(string id, int fallback) { return Read(delegate { int c; return colors.TryGetValue(id, out c) ? c : fallback; }); }
        public static void SetColor(string id, int rgb) { Write(delegate { colors[id] = rgb; batteryLights.Remove(id); }); }

        public static bool GetBatteryLight(string id) { return Read(() => batteryLights.Contains(id)); }
        public static void SetBatteryLight(string id) { Write(delegate { batteryLights.Add(id); }); }

        public static string GetLanguage() { return Read(() => language); }
        public static void SetLanguage(string code) { Write(delegate { language = code; }); }

        public static int IdleMinutes { get { return Read(() => idleMinutes); } set { Write(delegate { idleMinutes = value; }); } }
        public static bool Hide { get { return Read(() => hide); } set { Write(delegate { hide = value; }); } }

        public static string[] GetHideNotes() { return Read(() => hideNotes); }
        public static void SetHideNotes(string[] notes) { if (!GetHideNotes().SequenceEqual(notes)) Write(delegate { hideNotes = notes; }); }

        public static List<Profile> GetProfiles() { return Read(() => profiles.ToList()); }
        public static void SetProfiles(IEnumerable<Profile> list) { Write(delegate { profiles = list.ToList(); }); }
    }
}

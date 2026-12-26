using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Kolvolt
{
    /// <summary>Remembers each pad's light colour in Kolvolt.ayar, next to the program.</summary>
    static class Settings
    {
        static readonly object gate = new object();
        static readonly string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Kolvolt.ayar");
        static Dictionary<string, int> colors;

        static Dictionary<string, int> Load()
        {
            if (colors != null) return colors;
            colors = new Dictionary<string, int>();
            try
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    var p = line.Split('=');
                    int rgb;
                    if (p.Length == 2 && int.TryParse(p[1].Trim().TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                        colors[p[0].Trim()] = rgb & 0xFFFFFF;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return colors;
        }

        public static int GetColor(string id, int fallback)
        {
            lock (gate) { int c; return Load().TryGetValue(id, out c) ? c : fallback; }
        }

        public static void SetColor(string id, int rgb)
        {
            lock (gate)
            {
                Load()[id] = rgb;
                try { File.WriteAllLines(file, colors.Select(c => c.Key + "=#" + c.Value.ToString("X6"))); }
                catch (IOException) { }                  // read-only folder: the colour still applies until exit
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}

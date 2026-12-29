using System;
using System.Globalization;
using System.IO;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace Meadow
{
    /// <summary>settings.txt next to the mod. It is written the first time, so players can find it.</summary>
    class Settings
    {
        public bool Grass = true, Flowers = true, Vines = true, Water = true, Caves = true, Desert = true, Snow = true;
        /// <summary>1 is the normal number of plants.</summary>
        public float Amount = 1;
        /// <summary>In blocks.</summary>
        public float Distance = 72;
        /// <summary>0 stands still.</summary>
        public float Wind = 1;

        const string FileName = "settings.txt";
        const string Default =
            "# Meadow. Changes apply after Mods > Reload mods, or the next start.\r\n" +
            "grass = on\r\n" +
            "flowers = on\r\n" +
            "vines = on\r\n" +
            "# Reeds and lily pads at the lakes of the New Worlds mod.\r\n" +
            "lake plants = on\r\n" +
            "cave plants = on\r\n" +
            "desert plants = on\r\n" +
            "snow plants = on\r\n" +
            "# 0.25 to 1.5. If the game runs slowly, lower these two first.\r\n" +
            "amount = 1\r\n" +
            "# How far away plants are drawn, 24 to 128 blocks.\r\n" +
            "distance = 72\r\n" +
            "# 0 to 2.\r\n" +
            "wind = 1\r\n";

        public static Settings Load(string folder)
        {
            Settings s = new Settings();
            try
            {
                string path = Path.Combine(folder, FileName);
                if (!File.Exists(path)) { File.WriteAllText(path, Default); return s; }
                foreach (string line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 1 || line.TrimStart().StartsWith("#")) continue;
                    string value = line.Substring(eq + 1).Trim().ToLowerInvariant();
                    bool on = value != "off";
                    switch (line.Substring(0, eq).Trim().ToLowerInvariant())
                    {
                        case "grass": s.Grass = on; break;
                        case "flowers": s.Flowers = on; break;
                        case "vines": s.Vines = on; break;
                        case "lake plants": s.Water = on; break;
                        case "cave plants": s.Caves = on; break;
                        case "desert plants": s.Desert = on; break;
                        case "snow plants": s.Snow = on; break;
                        case "amount": s.Amount = Number(value, s.Amount, 0.25f, 1.5f); break;
                        case "distance": s.Distance = Number(value, s.Distance, 24, 128); break;
                        case "wind": s.Wind = Number(value, s.Wind, 0, 2); break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Could not use " + FileName + " of Meadow, so it runs with the normal settings", ex);
            }
            return s;
        }

        static float Number(string text, float normal, float low, float high)
        {
            float f;
            return float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && !float.IsNaN(f)
                ? MathHelper.Clamp(f, low, high) : normal;
        }
    }
}

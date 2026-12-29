using System;
using System.IO;
using CMZLoader;

namespace BiomeSkies
{
    /// <summary>settings.txt next to the mod. It is written the first time, so players can find it.</summary>
    class Settings
    {
        /// <summary>Width of the sky picture. 2048 is about as sharp as a 1080p screen.</summary>
        public int Size = 2048;
        /// <summary>Far ground fades into the color of the sky instead of the game's dark fog.</summary>
        public bool Fog = true;

        const string FileName = "settings.txt";
        const string Default =
            "# Biome Skies. Changes apply after Mods > Reload mods, or the next start.\r\n" +
            "# high, medium or low. Lower is faster and blurrier.\r\n" +
            "sky detail = high\r\n" +
            "# Far ground fades into the color of the sky. Off keeps the game's own dark fog.\r\n" +
            "matching fog = on\r\n";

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
                    switch (line.Substring(0, eq).Trim().ToLowerInvariant())
                    {
                        case "sky detail": s.Size = value == "low" ? 1024 : value == "medium" ? 1536 : 2048; break;
                        case "matching fog": s.Fog = value != "off"; break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Could not use " + FileName + " of Biome Skies, so it runs with the normal settings", ex);
            }
            return s;
        }
    }
}

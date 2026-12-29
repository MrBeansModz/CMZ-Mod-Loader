using System;
using System.Globalization;
using System.IO;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace NewWorlds
{
    /// <summary>settings.txt next to the mod. It is written the first time, so players can find it.</summary>
    class Settings
    {
        public bool NewLand = true;
        public bool Reflections = true;
        /// <summary>1 is the full screen size.</summary>
        public float ReflectionDetail = 0.5f;

        const string FileName = "settings.txt";
        const string Default =
            "# New Worlds. Changes apply after Mods > Reload mods, or the next start.\r\n" +
            "# off: worlds you create from now on get the game's own land. Worlds that have the new land keep it.\r\n" +
            "new land = on\r\n" +
            "# Water mirrors the world. Turn this off if the game runs slowly near water.\r\n" +
            "reflections = on\r\n" +
            "# 0.25 to 1. Lower is faster and blurrier.\r\n" +
            "reflection detail = 0.5\r\n";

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
                        case "new land": s.NewLand = value != "off"; break;
                        case "reflections": s.Reflections = value != "off"; break;
                        case "reflection detail":
                            float f;
                            if (float.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && !float.IsNaN(f))
                                s.ReflectionDetail = MathHelper.Clamp(f, 0.25f, 1f);
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Could not use " + FileName + " of New Worlds, so it runs with the normal settings", ex);
            }
            return s;
        }
    }
}

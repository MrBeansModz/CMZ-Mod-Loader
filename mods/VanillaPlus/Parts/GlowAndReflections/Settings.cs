using System;
using System.Globalization;
using System.IO;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace GlowAndReflections
{
    /// <summary>settings.txt next to the mod. It is written the first time, so players can find it.</summary>
    class Settings
    {
        public bool Glow = true;
        public bool Reflections = true;
        public bool Shading = true;
        public bool Fog = true;
        public float GlowStrength = 1f;
        public float ReflectionStrength = 1f;
        public float ShadingStrength = 1f;
        public float FogStrength = 1f;
        /// <summary>1 is the full screen size. Half looks the same on ice and costs a quarter.</summary>
        public float ReflectionDetail = 0.5f;

        /// <summary>How many flat surfaces have a picture of their own. Each one draws the world once more.</summary>
        public int ReflectingSurfaces = 3;

        const string FileName = "settings.txt";
        const string Default =
            "# Glow and Reflections. Changes apply after Mods > Reload mods, or the next start.\r\n" +
            "glow = on\r\n" +
            "reflections = on\r\n" +
            "# Soft shading in corners (ambient occlusion)\r\n" +
            "shading = on\r\n" +
            "# Fog that sun and lamps light up (volumetric fog)\r\n" +
            "fog = on\r\n" +
            "# 0 to 1.5 for shading, 0 to 3 for fog, 0 to 2 for the others. 1 is normal\r\n" +
            "glow strength = 1\r\n" +
            "reflection strength = 1\r\n" +
            "shading strength = 1\r\n" +
            "fog strength = 1\r\n" +
            "# 0.25 to 1. Lower is faster and blurrier.\r\n" +
            "reflection detail = 0.5\r\n" +
            "# 1 to 6. How many different floors and walls can reflect at once. Lower is faster.\r\n" +
            "reflecting surfaces = 3\r\n";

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
                        case "glow": s.Glow = value != "off"; break;
                        case "reflections": s.Reflections = value != "off"; break;
                        case "shading": s.Shading = value != "off"; break;
                        case "fog": s.Fog = value != "off"; break;
                        case "shading strength": s.ShadingStrength = Number(value, s.ShadingStrength, 0f, 1.5f); break;
                        case "fog strength": s.FogStrength = Number(value, s.FogStrength, 0f, 3f); break;
                        case "glow strength": s.GlowStrength = Number(value, s.GlowStrength, 0f, 2f); break;
                        case "reflection strength": s.ReflectionStrength = Number(value, s.ReflectionStrength, 0f, 2f); break;
                        case "reflection detail": s.ReflectionDetail = Number(value, s.ReflectionDetail, 0.25f, 1f); break;
                        case "reflecting surfaces": s.ReflectingSurfaces = (int)Math.Round(Number(value, s.ReflectingSurfaces, 1f, 6f)); break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Could not use " + FileName + " of Glow and Reflections, so it runs with the normal settings", ex);
            }
            return s;
        }

        static float Number(string text, float fallback, float min, float max)
        {
            float f;
            if (!float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f) || float.IsNaN(f)) return fallback;
            return MathHelper.Clamp(f, min, max);
        }
    }
}

using System;
using System.Globalization;
using System.IO;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace RenderDistance
{
    /// <summary>This mod's own settings. They live in settings.txt next to the mod and are changed in the Graphics screen.</summary>
    class Settings
    {
        /// <summary>In blocks. 0: only the blocks that the game loads.</summary>
        public int Distance = 320;
        /// <summary>1 is normal, less is clearer air.</summary>
        public float Haze = 1f;
        /// <summary>Degrees from the bottom to the top of the screen. 73 is the game's own.</summary>
        public int View = 73;
        public bool VSync = true;
        /// <summary>The shader of Realistic Blocks.</summary>
        public bool Depth = true;

        public static readonly int[] Distances = { 0, 256, 320, 384, 512 };

        const string Default =
            "# Render Distance and Graphics. The Graphics screen in the game's menu changes all of this.\r\n" +
            "# 0, 256, 320, 384 or 512 blocks. 0 shows only the land that the game itself loads.\r\n" +
            "render distance = 320\r\n" +
            "# 0.5 to 1.5. Less is clearer, but the end of the land can show.\r\n" +
            "distance fog = 1\r\n" +
            "# 55 to 100 degrees\r\n" +
            "field of view = 73\r\n" +
            "vsync = on\r\n" +
            "# Real depth in the blocks of the Realistic Blocks mod\r\n" +
            "block depth = on\r\n";

        public static string PathIn(string folder) { return Path.Combine(folder, "settings.txt"); }

        public static Settings Load(string folder)
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(PathIn(folder))) File.WriteAllText(PathIn(folder), Default);
                SettingsFile file = new SettingsFile(PathIn(folder));
                s.Distance = Nearest(Number(file.Get("render distance"), s.Distance, 0, 512));
                s.Haze = Number(file.Get("distance fog"), s.Haze, 0.5f, 1.5f);
                s.View = (int)Number(file.Get("field of view"), s.View, 55, 100);
                s.VSync = file.Get("vsync") != "off";
                s.Depth = file.Get("block depth") != "off";
            }
            catch (Exception ex) { Log.Error("Could not read the settings of Render Distance, so it runs with the normal ones", ex); }
            return s;
        }

        static int Nearest(float value)
        {
            int best = 0;
            foreach (int d in Distances) if (Math.Abs(d - value) < Math.Abs(best - value)) best = d;
            return best;
        }

        public static float Number(string text, float normal, float low, float high)
        {
            float f;
            return text != null && float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && !float.IsNaN(f)
                ? MathHelper.Clamp(f, low, high) : normal;
        }
    }

    /// <summary>A mod's settings.txt. Changing a value keeps the comments and everything else in it.</summary>
    class SettingsFile
    {
        readonly string _path;
        readonly System.Collections.Generic.List<string> _lines;

        public SettingsFile(string path)
        {
            _path = path;
            _lines = new System.Collections.Generic.List<string>(File.Exists(path) ? File.ReadAllLines(path) : new string[0]);
        }

        public int Count { get { return _lines.Count; } }

        /// <summary>The name in a line like "name = value", or null.</summary>
        public string NameAt(int line)
        {
            string text = _lines[line];
            int eq = text.IndexOf('=');
            return eq < 1 || text.TrimStart().StartsWith("#") ? null : text.Substring(0, eq).Trim().ToLowerInvariant();
        }

        public string ValueAt(int line) { return _lines[line].Substring(_lines[line].IndexOf('=') + 1).Trim().ToLowerInvariant(); }

        public string Get(string name)
        {
            string value = null;
            // The last one counts, as in the mods themselves.
            for (int i = 0; i < _lines.Count; i++) if (NameAt(i) == name) value = ValueAt(i);
            return value;
        }

        public void Set(string name, string value)
        {
            bool found = false;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (NameAt(i) != name) continue;
                _lines[i] = _lines[i].Substring(0, _lines[i].IndexOf('=') + 1) + " " + value;
                found = true;
            }
            if (!found) _lines.Add(name + " = " + value);
        }

        /// <summary>Writes a new file first, so that a crash cannot leave half of one.</summary>
        public void Save()
        {
            string fresh = _path + ".new";
            File.WriteAllLines(fresh, _lines.ToArray());
            if (File.Exists(_path)) File.Replace(fresh, _path, null);
            else File.Move(fresh, _path);
        }
    }
}

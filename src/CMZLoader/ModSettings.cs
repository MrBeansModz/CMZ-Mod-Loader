using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace CMZLoader
{
    /// <summary>
    /// One setting. Its value changes while the game runs when the player changes it in the Mods menu, so read it when it is
    /// needed instead of keeping a copy.
    /// </summary>
    public abstract class ModSetting
    {
        /// <summary>What the player sees, and the name in settings.txt.</summary>
        public string Name { get; internal set; }
        /// <summary>One line that says what it does.</summary>
        public string Help { get; internal set; }
        /// <summary>For settings that are only read at the start. The Mods menu says that they need a reload.</summary>
        public bool NeedsReload;
        /// <summary>After the player has changed it in the Mods menu.</summary>
        public event Action Changed;

        internal ModInfo Mod;

        /// <summary>As it is written in settings.txt.</summary>
        internal abstract string Text { get; }
        internal abstract bool Read(string text);
        /// <summary>The next or the one before, for a click or the arrow keys.</summary>
        internal abstract void Step(int by);

        internal void TellChanged()
        {
            if (Changed == null) return;
            foreach (Action a in Changed.GetInvocationList())
                try { a(); }
                catch (Exception ex) { Log.Error("[" + Mod.Id + "] The setting " + Name + " could not be applied", ex); }
        }

        public override string ToString() { return Text; }
    }

    public sealed class SwitchSetting : ModSetting
    {
        public bool On { get; private set; }
        internal SwitchSetting(bool on) { On = on; }
        public static implicit operator bool(SwitchSetting s) { return s.On; }

        internal override string Text { get { return On ? "on" : "off"; } }
        internal override void Step(int by) { On = !On; }

        internal override bool Read(string text)
        {
            switch (text.ToLowerInvariant())
            {
                case "on": case "yes": case "true": case "1": On = true; return true;
                case "off": case "no": case "false": case "0": On = false; return true;
            }
            return false;
        }
    }

    public sealed class NumberSetting : ModSetting
    {
        public float Value { get; private set; }
        public readonly float Lowest, Highest, StepSize;
        internal NumberSetting(float value, float lowest, float highest, float step) { Lowest = lowest; Highest = highest; StepSize = step; Value = value; }
        public static implicit operator float(NumberSetting s) { return s.Value; }

        internal override string Text { get { return Value.ToString("0.####", CultureInfo.InvariantCulture); } }

        internal override void Step(int by)
        {
            // From the lowest one, so that small errors do not add up.
            double steps = Math.Round((Value - Lowest) / StepSize) + by;
            Value = (float)Math.Max(Lowest, Math.Min(Highest, Lowest + steps * StepSize));
        }

        internal override bool Read(string text)
        {
            float v;
            if (!float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v)) return false;
            Value = Math.Max(Lowest, Math.Min(Highest, v));
            return true;
        }
    }

    public sealed class ChoiceSetting : ModSetting
    {
        public string Value { get; private set; }
        public readonly IList<string> Choices;
        internal ChoiceSetting(string value, string[] choices) { Value = value; Choices = Array.AsReadOnly((string[])choices.Clone()); }
        public static implicit operator string(ChoiceSetting s) { return s.Value; }

        internal override string Text { get { return Value; } }
        internal override void Step(int by) { Value = Choices[(Choices.IndexOf(Value) + by + Choices.Count) % Choices.Count]; }

        internal override bool Read(string text)
        {
            foreach (string c in Choices)
                if (string.Equals(c, text, StringComparison.OrdinalIgnoreCase)) { Value = c; return true; }
            return false;
        }
    }

    /// <summary>
    /// Settings of a mod. They are kept in settings.txt in its folder and shown in the Mods menu. Add them in Load(); the value
    /// that the player chose is there at once.
    /// </summary>
    public sealed class ModSettings
    {
        const string FileName = "settings.txt";

        readonly ModInfo _mod;
        readonly List<ModSetting> _all = new List<ModSetting>();
        List<string> _lines;
        bool _unreadable;

        internal ModSettings(ModInfo mod) { _mod = mod; }

        public SwitchSetting Switch(string name, bool normal, string help) { return Add(new SwitchSetting(normal), name, help); }

        public NumberSetting Number(string name, float normal, float lowest, float highest, float step, string help)
        {
            if (!(lowest < highest) || !(step > 0) || !(normal >= lowest && normal <= highest)) throw new ArgumentException("The setting " + name + " needs lowest < highest, a step above 0, and a normal value between them.");
            return Add(new NumberSetting(normal, lowest, highest, step), name, help);
        }

        public ChoiceSetting Choice(string name, string normal, string help, params string[] choices)
        {
            if (choices == null || choices.Length < 2 || Array.IndexOf(choices, normal) < 0) throw new ArgumentException("The setting " + name + " needs two or more choices, and the normal one must be among them.");
            return Add(new ChoiceSetting(normal, choices), name, help);
        }

        internal IList<ModSetting> All { get { return _all; } }

        T Add<T>(T setting, string name, string help) where T : ModSetting
        {
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(new char[] { '=', '#', '\r', '\n' }) >= 0 || name != name.Trim())
                throw new ArgumentException("A setting needs a name without = and #.");
            if (_all.Exists(delegate(ModSetting s) { return Same(s.Name, name); })) throw new ArgumentException("There are two settings called " + name + ".");
            setting.Name = name;
            setting.Help = (help ?? "").Replace("\r", "").Replace('\n', ' ');
            setting.Mod = _mod;
            _all.Add(setting);

            LoadLines();
            int at = LineOf(name);
            string text = at < 0 ? null : _lines[at].Substring(_lines[at].IndexOf('=') + 1).Trim();
            if (text != null && !setting.Read(text)) Log.Warn("[" + _mod.Id + "] settings.txt: \"" + text + "\" does not fit " + name + ". " + setting.Text + " is used.");
            return setting;
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        string FilePath { get { return Path.Combine(_mod.Folder, FileName); } }

        void LoadLines()
        {
            if (_lines != null) return;
            _lines = new List<string>();
            try { if (File.Exists(FilePath)) _lines.AddRange(File.ReadAllLines(FilePath)); }
            catch (Exception ex)
            {
                _unreadable = true;
                Log.Error("[" + _mod.Id + "] settings.txt could not be read", ex);
            }
        }

        int LineOf(string name)
        {
            return _lines.FindIndex(delegate(string line)
            {
                int eq = line.IndexOf('=');
                return eq > 0 && !line.TrimStart().StartsWith("#") && Same(line.Substring(0, eq).Trim(), name);
            });
        }

        /// <summary>Adds the settings that are not in the file yet. Everything else in it stays, also what the player wrote.</summary>
        internal void SaveNew()
        {
            if (_all.Count > 0 && _all.Exists(delegate(ModSetting s) { return LineOf(s.Name) < 0; })) Save();
        }

        internal void Save()
        {
            if (_unreadable) throw new IOException("settings.txt could not be read before, so it is not written over.");
            foreach (ModSetting s in _all)
            {
                string line = s.Name + " = " + s.Text;
                int at = LineOf(s.Name);
                if (at >= 0) { _lines[at] = line; continue; }
                if (s.Help.Length > 0) _lines.Add("# " + s.Help);
                _lines.Add(line);
            }
            File.WriteAllLines(FilePath, _lines.ToArray());
        }

        // ---- for the Mods menu ----

        internal static ModSettings Of(ModInfo mod)
        {
            foreach (ModApi api in ModApi.Running)
                if (Same(api.Mod.Info.Id, mod.Id)) return api.Settings;
            return null;
        }

        /// <summary>True for a running mod that has settings to show.</summary>
        internal static bool Has(ModInfo mod)
        {
            ModSettings s = Of(mod);
            return s != null && s._all.Count > 0;
        }
    }
}

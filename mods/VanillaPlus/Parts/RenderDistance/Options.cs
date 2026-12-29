using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CMZLoader;
using DNA.CastleMinerZ.GraphicsProfileSupport;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace RenderDistance
{
    enum Kind { Switch, Choice, Slider }

    /// <summary>One row of the Graphics screen. Whatever it is, it picks one out of a list of values.</summary>
    class Option
    {
        public int Tab;
        public string Name, Hint;
        public Kind Kind;
        public string[] Values, Labels;         // as written in settings.txt, and as shown
        public int Index;
        public int[] Presets;                   // for Fast, Normal and Best, or null
        public Action<string> Changed;

        public string Label { get { return Labels[Index]; } }

        public void Pick(int index)
        {
            index = Math.Max(0, Math.Min(index, Values.Length - 1));
            if (index == Index) return;
            Index = index;
            Changed(Values[index]);
        }
    }

    /// <summary>All graphics settings of the game's mods. They are kept in the settings.txt of each mod, as before.</summary>
    class Options
    {
        public static readonly string[] Tabs = { "Distance", "Light", "Plants", "Water & sky", "Other" };
        const int DistanceTab = 0, LightTab = 1, PlantTab = 2, WaterTab = 3, OtherTab = 4;
        const float Wait = 0.35f;               // after the last change, so that dragging does not start everything again each frame

        /// <summary>A mod and its settings.txt.</summary>
        class Link
        {
            public Mod Mod;
            public SettingsFile File;
            public bool Dirty, Known;
            /// <summary>Has to leave the world and come back to see its new settings.</summary>
            public bool Again;
        }

        public readonly List<Option> All = new List<Option>();
        /// <summary>For the player, or null.</summary>
        public string Note;
        readonly RenderDistanceMod _me;
        readonly Settings _mine;
        readonly List<Link> _links = new List<Link>();
        float _wait;
        bool _statsDirty;

        public Options(RenderDistanceMod me, Settings mine)
        {
            _me = me;
            _mine = mine;
            Dictionary<string, Link> links = new Dictionary<string, Link>();
            foreach (Mod mod in Running())
            {
                string path = Settings.PathIn(mod.Info.Folder);
                if (!System.IO.File.Exists(path)) continue;
                Link link;
                try { link = new Link { Mod = mod, File = new SettingsFile(path) }; }
                catch (Exception ex) { Log.Error("The settings of " + mod.Info.Name + " could not be read", ex); continue; }
                _links.Add(link);
                links[mod.GetType().Namespace ?? ""] = link;
            }
            Link to;

            if (links.TryGetValue("RenderDistance", out to))
            {
                to.Known = true;
                Add(to, DistanceTab, "render distance", "Render distance", "How far you can see land. Far land is simpler and shows no buildings.", Kind.Choice,
                    new[] { "0", "256", "320", "384", "512" }, new[] { "Game's own", "256 blocks", "320 blocks", "384 blocks", "512 blocks" }, "320", 1, 2, 4);
                AddDetail();
                Slider(to, DistanceTab, "distance fog", "Distance fog", "Less is clearer, more hides the edge of the land.", 0.5f, 1.5f, 0.1f, "1", "%");
                Slider(to, DistanceTab, "field of view", "Field of view", "In degrees. 73 is the game's own, more shows more to the sides.", 55, 100, 1, "73", "");
                Switch(to, DistanceTab, "vsync", "V-Sync", "Stops tearing. Off can feel quicker, but the graphics card works harder.");
            }
            if (links.TryGetValue("GlowAndReflections", out to))
            {
                to.Known = to.Again = true;
                Switch(to, LightTab, "glow", "Glow", "Light around lamps, lava and ores.");
                Slider(to, LightTab, "glow strength", "Glow strength", "", 0, 2, 0.1f, "1", "%");
                Switch(to, LightTab, "shading", "Corner shading", "Soft shadows where blocks meet.", 0, 1, 1);
                Slider(to, LightTab, "shading strength", "Shading strength", "", 0, 1.5f, 0.1f, "1", "%");
                Switch(to, LightTab, "fog", "Light fog", "Mist that the sun and lamps light up.", 0, 1, 1);
                Slider(to, LightTab, "fog strength", "Light fog strength", "", 0, 3, 0.1f, "1", "%");
                Switch(to, LightTab, "reflections", "Reflections on blocks", "Ice, metal and other smooth blocks. Costs a lot of speed.", 0, 1, 1);
                Slider(to, LightTab, "reflection strength", "Reflection strength", "", 0, 2, 0.1f, "1", "%");
                Detail(to, LightTab, "Sharpness of reflections");
                Slider(to, LightTab, "reflecting surfaces", "Reflecting surfaces", "How many floors and walls reflect at once. Less is faster.", 1, 6, 1, "3", "", 0, 2, 4);
            }
            if (links.TryGetValue("Meadow", out to))
            {
                to.Known = to.Again = true;
                Slider(to, PlantTab, "amount", "Amount of plants", "Less is faster.", 0.25f, 1.5f, 0.05f, "1", "%", 5, 15, 25);
                Slider(to, PlantTab, "distance", "Plant distance", "In blocks. Less is faster.", 24, 128, 8, "72", "", 3, 6, 11);
                Slider(to, PlantTab, "wind", "Wind", "", 0, 2, 0.1f, "1", "%");
                Switch(to, PlantTab, "grass", "Grass", "");
                Switch(to, PlantTab, "flowers", "Flowers", "");
                Switch(to, PlantTab, "vines", "Vines", "");
                Switch(to, PlantTab, "lake plants", "Lake plants", "Reeds and lily pads.");
                Switch(to, PlantTab, "cave plants", "Cave plants", "");
                Switch(to, PlantTab, "desert plants", "Desert plants", "");
                Switch(to, PlantTab, "snow plants", "Snow plants", "");
            }
            if (links.TryGetValue("NewWorlds", out to))
            {
                to.Known = true;
                Switch(to, WaterTab, "reflections", "Reflections on water", "Lakes mirror the world. Costs speed near water.", 0, 1, 1);
                Detail(to, WaterTab, "Sharpness of water reflections");
            }
            if (links.TryGetValue("BiomeSkies", out to))
            {
                to.Known = true;
                Add(to, WaterTab, "sky detail", "Sky detail", "Changes after Mods > Reload mods.", Kind.Choice,
                    new[] { "low", "medium", "high" }, new[] { "Low", "Medium", "High" }, "high", 0, 2, 2);
                Switch(to, WaterTab, "matching fog", "Fog in the sky's color", "Off brings back the game's own dark fog.");
            }
            if (links.TryGetValue("RenderDistance", out to) && AccessTools.TypeByName("RealisticBlocks.DeepBlocks") != null)
                Switch(to, WaterTab, "block depth", "Depth in blocks", "Real hollows in stone, ores and other blocks.", 0, 1, 1);

            foreach (Link other in _links)
            {
                if (other.Known) continue;
                HashSet<string> seen = new HashSet<string>();
                for (int i = 0; i < other.File.Count; i++)
                {
                    string name = other.File.NameAt(i);
                    if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                    string value = other.File.Get(name);
                    if (value == "on" || value == "off")
                        Switch(other, OtherTab, name, other.Mod.Info.Name + ": " + name, "Changes after Mods > Reload mods.");
                }
            }
        }

        /// <summary>The mods that the loader has started.</summary>
        IEnumerable<Mod> Running()
        {
            foreach (IGameComponent part in _me.Game.Components)
            {
                if (part.GetType().FullName != "CMZLoader.Runtime") continue;
                FieldInfo field = AccessTools.Field(part.GetType(), "_mods");
                IEnumerable mods = field == null ? null : field.GetValue(part) as IEnumerable;
                if (mods != null) foreach (Mod mod in mods) yield return mod;
            }
        }

        // ---- the rows ----

        void Add(Link to, int tab, string key, string name, string hint, Kind kind, string[] values, string[] labels, string normal, params int[] presets)
        {
            Option o = new Option { Tab = tab, Name = name, Hint = hint, Kind = kind, Values = values, Labels = labels, Presets = presets.Length == 3 ? presets : null };
            o.Index = Find(values, to.File.Get(key), Array.IndexOf(values, normal));
            o.Changed = delegate(string value)
            {
                to.File.Set(key, value);
                to.Dirty = true;
                _wait = Wait;
            };
            All.Add(o);
        }

        void Switch(Link to, int tab, string key, string name, string hint, params int[] presets)
        {
            Add(to, tab, key, name, hint, Kind.Switch, new[] { "off", "on" }, new[] { "Off", "On" }, "on", presets);
        }

        void Slider(Link to, int tab, string key, string name, string hint, float low, float high, float step, string normal, string unit, params int[] presets)
        {
            int count = (int)Math.Round((high - low) / step) + 1;
            string[] values = new string[count], labels = new string[count];
            for (int i = 0; i < count; i++)
            {
                double value = Math.Round(low + (double)step * i, 2);
                values[i] = value.ToString(CultureInfo.InvariantCulture);
                labels[i] = unit == "%" ? Math.Round(value * 100) + "%" : value + unit;
            }
            Add(to, tab, key, name, hint, Kind.Slider, values, labels, normal, presets);
        }

        void Detail(Link to, int tab, string name)
        {
            Add(to, tab, "reflection detail", name, "Lower is faster and blurrier.", Kind.Choice,
                new[] { "0.25", "0.5", "0.75", "1" }, new[] { "Low", "Medium", "High", "Full" }, "0.5", 0, 1, 2);
        }

        /// <summary>The game's own setting, the same as View Distance in its options.</summary>
        void AddDetail()
        {
            Option o = new Option { Tab = DistanceTab, Name = "Full detail distance", Hint = "Real blocks up to here, far land behind them. This is the game's View Distance.", Kind = Kind.Choice };
            o.Values = new[] { "0", "1", "2", "3", "4" };
            o.Labels = new[] { "56 blocks", "88 blocks", "120 blocks", "152 blocks", "184 blocks" };
            o.Presets = new[] { 1, 2, 4 };
            o.Index = Math.Max(0, Math.Min(_me.Game.PlayerStats.DrawDistance, 4));
            o.Changed = delegate(string value)
            {
                _me.Game.PlayerStats.DrawDistance = int.Parse(value);
                _statsDirty = true;
            };
            All.Add(o);
        }

        /// <summary>The value itself, or the nearest number to it.</summary>
        static int Find(string[] values, string value, int normal)
        {
            int at = Array.IndexOf(values, value);
            float number = Settings.Number(value, float.NaN, float.MinValue, float.MaxValue), best = float.MaxValue;
            if (at >= 0) return at;
            if (float.IsNaN(number)) return normal;
            at = normal;
            for (int i = 0; i < values.Length; i++)
            {
                float away = Math.Abs(Settings.Number(values[i], float.MaxValue, float.MinValue, float.MaxValue) - number);
                if (away < best) { best = away; at = i; }
            }
            return at;
        }

        public void UsePreset(int preset)
        {
            foreach (Option o in All) if (o.Presets != null) o.Pick(o.Presets[preset]);
        }

        // ---- making it happen ----

        public void Update(float seconds)
        {
            if (_wait <= 0) return;
            _wait -= seconds;
            if (_wait <= 0) Flush();
        }

        /// <summary>Saves what was changed and hands it to the mods.</summary>
        public void Flush()
        {
            _wait = 0;
            foreach (Link link in _links)
            {
                if (!link.Dirty) continue;
                try
                {
                    link.File.Save();
                    link.Dirty = false;
                }
                catch (Exception ex)
                {
                    Note = "Could not save. See loader.log.";
                    Log.Error("The settings of " + link.Mod.Info.Name + " could not be saved", ex);
                    continue;
                }
                if (link.Known) Apply(link);
            }
        }

        /// <summary>When the screen closes.</summary>
        public void Close()
        {
            Flush();
            if (!_statsDirty) return;
            _statsDirty = false;
            try { _me.Game.SavePlayerStats(_me.Game.PlayerStats); }
            catch (Exception ex) { Log.Error("The full detail distance could not be saved", ex); }
        }

        /// <summary>A mod keeps one object with its settings. It gets the new values, and starts its part of the world again.</summary>
        void Apply(Link link)
        {
            // The mods turn their effects off themselves on such a card.
            if (link.Mod != _me && !GraphicsProfileManager.Instance.IsHiDef) return;
            bool inWorld = _me.Game.GameScreen != null && _me.Game.GameScreen.HUD != null && _me.Game.LocalPlayer != null, left = false;
            try
            {
                Type type = link.Mod.GetType(), kind = type.Assembly.GetType(type.Namespace + ".Settings", true);
                FieldInfo field = AccessTools.Field(type, "_settings");
                object now = field.GetValue(link.Mod);
                object fresh = AccessTools.Method(kind, "Load", new[] { typeof(string) }).Invoke(null, new object[] { link.Mod.Info.Folder });
                if (now == null || fresh == null) throw new InvalidOperationException("It has no settings.");
                foreach (FieldInfo f in kind.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) if (!f.IsInitOnly) f.SetValue(now, f.GetValue(fresh));
                if (!link.Again || !inWorld) return;
                left = true;
                link.Mod.OnWorldExit();
                link.Mod.OnWorldEnter();
            }
            catch (Exception ex)
            {
                Note = link.Mod.Info.Name + " changes after a reload";
                Log.Error("The new settings of " + link.Mod.Info.Name + " are used after a reload", ex);
                if (left) try { link.Mod.OnWorldExit(); } catch (Exception) { }
            }
        }
    }
}

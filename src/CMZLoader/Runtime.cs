using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DNA.CastleMinerZ;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CMZLoader
{
    /// <summary>Lives inside the game as an XNA component: loads mods and passes game events to them.</summary>
    class Runtime : DrawableGameComponent
    {
        readonly CastleMinerZGame _game;
        readonly string _modsDir;
        readonly List<Mod> _mods = new List<Mod>();
        int _readyFrames;
        int _failed;
        int _count;         // for the player, to whom a mod with parts is one mod
        bool _loaded;
        bool _inWorld;
        SpriteBatch _batch;
        bool _drawBroken;
        bool _guardFailed;

        internal static void Attach(string modsDir)
        {
            CastleMinerZGame game = CastleMinerZGame.Instance;
            if (game == null) throw new InvalidOperationException("The game object does not exist yet.");
            game.Components.Add(new Runtime(game, modsDir));
            Intro.Install();
            Log.Info("Attached to CastleMiner Z " + typeof(CastleMinerZGame).Assembly.GetName().Version);
        }

        Runtime(CastleMinerZGame game, string modsDir) : base(game)
        {
            _game = game;
            _modsDir = modsDir;
        }

        public override void Update(GameTime time)
        {
            if (!_loaded)
            {
                // Items are created on a loading thread. Touching recipes before that finishes would
                // permanently break crafting, so wait until loading is over plus one full frame.
                if (_game.Loading) { _readyFrames = 0; Guard("Keeping the intro quiet", delegate { Intro.KeepQuiet(_game); }); return; }
                if (_readyFrames == 0) Guard("Starting the menu music", delegate { Intro.StartMenuMusic(_game); });
                if (++_readyFrames < 3) return;
                _loaded = true;
                LoadMods();
                MainMenuHook.Install(_game);
            }

            bool inWorld = _game.GameScreen != null && _game.GameScreen.HUD != null && _game.LocalPlayer != null;
            if (inWorld != _inWorld)
            {
                _inWorld = inWorld;
                Log.Info(inWorld ? "Entered a world" : "Left the world");
                ModApi.WorldChanged(inWorld);
                ForEachMod(inWorld ? "OnWorldEnter" : "OnWorldExit", delegate(Mod m)
                {
                    if (inWorld) m.OnWorldEnter(); else m.OnWorldExit();
                });
            }

            ModApi.Tick(time);
            ForEachMod("Update", delegate(Mod m) { m.Update(time); });
        }

        /// <summary>For extras that must never stop the game or the mods. Logs each problem once.</summary>
        void Guard(string what, Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                if (_guardFailed) return;
                _guardFailed = true;
                Log.Error(what + " failed", ex);
            }
        }

        void LoadMods()
        {
            CustomItems.InstallPatches();
            List<ModInfo> found = ModInfo.Scan(_modsDir);
            ModSession.Begin(_modsDir, found);
            foreach (ModInfo info in found)
            {
                if (info.ReplacedBy != null) Log.Info("Skipped: " + info.Name + " in Mods\\" + info.Id + " is an old copy. It is a part of " + info.ReplacedBy.Name + " now");
                else if (!info.Loads) Log.Info("Skipped (off): " + info.Name);
            }
            KeepOldSettings(found);
            foreach (ModInfo info in ModInfo.LoadOrder(found))
            {
                if (info.Parts.Count > 0 && !File.Exists(info.DllPath)) continue;      // all of it is in its parts
                LoadMod(info, found);
            }
            foreach (ModInfo info in found)
                if (info.Parts.Count > 0 && info.Enabled) Log.Info(info.Name + " " + info.Version + ": " + info.Parts.FindAll(delegate(ModInfo p) { return _mods.Exists(delegate(Mod m) { return m.Info == p; }); }).Count + " of " + info.Parts.Count + " parts running");
            ForEachMod("AfterLoad", delegate(Mod m) { ModApi.Enter(m); m.AfterLoad(); });
            ModApi.Finish(found);
            HashSet<ModInfo> whole = new HashSet<ModInfo>();
            foreach (Mod m in _mods) if (m.Info.Active) whole.Add(m.Info.Parent ?? m.Info);
            _count = whole.Count;
            Log.Info(_mods.Count + " mod(s) running, " + _failed + " failed");
        }

        /// <summary>A mod that became a part of another one brings its settings along, once.</summary>
        static void KeepOldSettings(List<ModInfo> found)
        {
            foreach (ModInfo old in found)
            {
                if (old.ReplacedBy == null) continue;
                ModInfo part = old.ReplacedBy.Parts.Find(delegate(ModInfo p)
                {
                    return string.Equals(p.Id, old.Id, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileName(p.DllPath), Path.GetFileName(old.DllPath), StringComparison.OrdinalIgnoreCase);
                });
                try
                {
                    string from = Path.Combine(old.Folder, "settings.txt"), to = Path.Combine(part.Folder, "settings.txt");
                    if (!File.Exists(from) || File.Exists(to)) continue;
                    File.Copy(from, to);
                    Log.Info("Took over the settings of " + part.Name);
                }
                catch (Exception ex) { Log.Error("Could not take over the settings of " + old.Name, ex); }
            }
        }

        /// <summary>Null, or why this mod cannot run here.</summary>
        string Unfit(ModInfo info, List<ModInfo> found)
        {
            if (info.Api > ModApi.Version || LoaderInfo.TooOldFor(info.NeedsLoader)) return "Needs a newer mod loader";
            foreach (string id in info.Needs)
            {
                ModInfo other = found.Find(delegate(ModInfo m) { return m.ReplacedBy == null && string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase); });
                if (other == null) return "Needs " + id + ", which is missing";
                if (!other.Active) return "Needs " + other.Name + ", which is off";
                bool runs = _mods.Exists(delegate(Mod m) { return m.Info == other; }) || other.Parts.Count > 0 && !File.Exists(other.DllPath);
                if (!runs) return "Needs " + other.Name + ", which did not load";
            }
            return null;
        }

        void LoadMod(ModInfo info, List<ModInfo> found)
        {
            info.Problem = Unfit(info, found);
            if (info.Problem != null)
            {
                ModSession.MarkFailed(info);
                _failed++;
                Log.Error("Could not load " + info.Name + ": " + info.Problem, null);
                return;
            }
            Harmony harmony = new Harmony("cmzloader." + info.Id);
            Mod mod = null;
            try
            {
                Assembly asm = Assembly.UnsafeLoadFrom(info.DllPath);
                Type modType = null;
                foreach (Type t in asm.GetTypes())
                {
                    if (t.IsAbstract || !typeof(Mod).IsAssignableFrom(t)) continue;
                    if (modType != null) throw new InvalidOperationException("A mod needs exactly one class deriving from Mod, but " + Path.GetFileName(info.DllPath) + " has several.");
                    modType = t;
                }
                if (modType == null) throw new InvalidOperationException("No class deriving from Mod was found in " + Path.GetFileName(info.DllPath));

                mod = (Mod)Activator.CreateInstance(modType);
                mod.Info = info;
                mod.Harmony = harmony;
                ModApi.Begin(mod);
                harmony.PatchAll(asm);
                mod.Load();
                _mods.Add(mod);

                Log.Info("Loaded: " + info.Name + " " + info.Version + (info.Active ? "" : " (off, only for worlds that were made with it)"));
                foreach (MethodBase patched in harmony.GetPatchedMethods())
                    Log.Info("  patches " + patched.DeclaringType.Name + "." + patched.Name);
            }
            catch (Exception ex)
            {
                RemovePatches(harmony);
                ModApi.Drop(mod);
                ModSession.MarkFailed(info);
                _failed++;
                Log.Error("Could not load " + info.Name, ex);
                ReflectionTypeLoadException rt = ex as ReflectionTypeLoadException;
                if (rt != null) foreach (Exception inner in rt.LoaderExceptions) Log.Error("  cause", inner);
            }
        }

        /// <summary>A mod that throws is switched off for the session instead of taking the game down.</summary>
        void ForEachMod(string what, Action<Mod> call)
        {
            for (int i = _mods.Count - 1; i >= 0; i--)
            {
                try
                {
                    call(_mods[i]);
                }
                catch (Exception ex)
                {
                    Log.Error(_mods[i].Info.Name + " failed in " + what + " and was switched off for this session", ex);
                    RemovePatches(_mods[i].Harmony);
                    ModApi.Drop(_mods[i]);
                    ModSession.MarkFailed(_mods[i].Info);
                    _mods.RemoveAt(i);
                    _failed++;
                }
            }
        }

        static void RemovePatches(Harmony harmony)
        {
            try { harmony.UnpatchAll(harmony.Id); }
            catch (Exception ex) { Log.Error("Could not remove the patches of " + harmony.Id, ex); }
        }

        public override void Draw(GameTime time)
        {
            if (_drawBroken || !_loaded || _inWorld || _game._consoleFont == null) return;
            try
            {
                if (_batch == null || _batch.GraphicsDevice != GraphicsDevice) _batch = new SpriteBatch(GraphicsDevice);
                string text = "CMZ Mod Loader " + LoaderInfo.Version + " - " + _count + (_count == 1 ? " mod" : " mods") + " loaded";
                if (_failed > 0) text += ", " + _failed + " failed (see loader.log)";
                Vector2 pos = new Vector2(12, GraphicsDevice.Viewport.Height - _game._consoleFont.MeasureString(text).Y - 8);
                _batch.Begin();
                _batch.DrawString(_game._consoleFont, text, pos + new Vector2(2, 2), Color.Black);
                _batch.DrawString(_game._consoleFont, text, pos, _failed > 0 ? Color.Orange : Color.White);
                _batch.End();
            }
            catch (Exception ex)
            {
                _drawBroken = true;
                Log.Error("Could not draw the menu label", ex);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace CMZLoader
{
    /// <summary>
    /// What the loader offers a mod, reached through Mod.Api. Each mod has its own, so the loader knows whose items, recipes
    /// and settings they are. The names and meanings in here do not change within one Version.
    /// </summary>
    public sealed class ModApi
    {
        /// <summary>Goes up when something is added. A mod can ask for it with "api = 1" in its mod.txt.</summary>
        public const int Version = 1;

        /// <summary>New items.</summary>
        public readonly ModItems Items;
        /// <summary>Recipes and tabs on the crafting screen.</summary>
        public readonly ModCrafting Crafting;
        /// <summary>Settings that players can change in the Mods menu.</summary>
        public readonly ModSettings Settings;
        /// <summary>Text in the game.</summary>
        public readonly ModMessages Messages;
        /// <summary>Tells the mod what happens in the game.</summary>
        public readonly ModEvents Events;

        internal readonly Mod Mod;
        internal bool Dropped;

        ModApi(Mod mod)
        {
            Mod = mod;
            Items = new ModItems(this);
            Crafting = new ModCrafting(this);
            Settings = new ModSettings(mod.Info);
            Messages = new ModMessages(mod.Info);
            Events = new ModEvents(mod.Info);
        }

        // ---- other mods ----

        static readonly Dictionary<string, object> SharedThings = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        /// <summary>True while a mod with this folder name is loaded and working.</summary>
        public bool IsRunning(string modId)
        {
            return All.Exists(delegate(ModApi a) { return !a.Dropped && string.Equals(a.Mod.Info.Id, modId, StringComparison.OrdinalIgnoreCase); });
        }

        /// <summary>Offers something to other mods, such as a delegate. They find it as "MyMod:name".</summary>
        public void Share(string name, object thing) { SharedThings[FullName(name)] = thing; }

        /// <summary>What another mod shares, or null if that mod is not there or shares something else under this name.
        /// Ask in AfterLoad or later: before that, the other mod may not be loaded yet.</summary>
        public T Find<T>(string fullName) where T : class
        {
            object thing;
            return SharedThings.TryGetValue(FullName(fullName), out thing) ? thing as T : null;
        }

        /// <summary>"ruby" of the mod Gems is "Gems:ruby" for all others.</summary>
        internal string FullName(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("The name is empty.");
            return name.IndexOf(':') >= 0 ? name : Mod.Info.Id + ":" + name;
        }

        // ---- the loader's side ----

        static readonly List<ModApi> All = new List<ModApi>();
        static ModApi _loading;
        static int _recipesBefore, _tabsBefore;
        static bool _finished;

        /// <summary>The mod whose Load is running, or null.</summary>
        internal static ModApi Loading { get { return _loading; } }

        internal static IEnumerable<ModApi> Running { get { return All.FindAll(delegate(ModApi a) { return !a.Dropped; }); } }

        /// <summary>Before a mod is patched and loaded.</summary>
        internal static void Begin(Mod mod)
        {
            mod.Api = new ModApi(mod);
            All.Add(mod.Api);
            Enter(mod);
        }

        /// <summary>Before anything of a mod runs that may add items or recipes: Load and AfterLoad.</summary>
        internal static void Enter(Mod mod)
        {
            _recipesBefore = Recipe.CookBook.Count;
            _tabsBefore = CraftingTabs.Count;
            _loading = mod.Api;
        }

        /// <summary>
        /// The mod failed. While it was loading, the recipes it had already added go too, because half a mod helps nobody.
        /// Its items stay known, so that nothing in a save is lost.
        /// </summary>
        internal static void Drop(Mod mod)
        {
            if (mod == null || mod.Api == null || mod.Api.Dropped) return;
            ModApi api = mod.Api;
            api.Dropped = true;
            api.Events.Clear();
            foreach (string name in new List<string>(SharedThings.Keys))
                if (name.StartsWith(mod.Info.Id + ":", StringComparison.OrdinalIgnoreCase)) SharedThings.Remove(name);
            if (_finished || _loading != api) return;
            _loading = null;
            if (Recipe.CookBook.Count > _recipesBefore) Recipe.CookBook.RemoveRange(_recipesBefore, Recipe.CookBook.Count - _recipesBefore);
            CraftingTabs.CutTo(_tabsBefore);
        }

        /// <summary>After all mods have loaded, whether they worked or not.</summary>
        internal static void Finish(List<ModInfo> found)
        {
            _loading = null;
            _finished = true;
            foreach (ModApi api in Running)
            {
                Try("The recipes of " + api.Mod.Info.Name, api.Crafting.Build);
                Try("The settings of " + api.Mod.Info.Name, api.Settings.SaveNew);
            }
            Try("Checking the recipes", RemoveBadRecipes);
            Try("Saving the item numbers", ItemNumbers.Save);
            Try("Events", ModEvents.Install);
            Try("The crafting menu", delegate { CraftingMenu.Install(found); });
        }

        /// <summary>One recipe that a mod put together wrongly would stop the game when the player opens its own crafting screen.</summary>
        static void RemoveBadRecipes()
        {
            int bad = Recipe.CookBook.RemoveAll(delegate(Recipe r) { return !ModCrafting.Whole(r); });
            if (bad > 0) Log.Warn(bad + (bad == 1 ? " recipe of a mod was" : " recipes of mods were") + " left out, because the result or an ingredient is missing");
        }

        internal static void Tick(GameTime time) { Try("Showing messages", ModMessages.Flush); }

        internal static void WorldChanged(bool inWorld)
        {
            ModMessages.NewWorld();
            ModEvents.RaiseWorld(inWorld);
        }

        static readonly HashSet<string> Told = new HashSet<string>();

        /// <summary>For parts that must never stop the game or a mod. Logs each problem once.</summary>
        internal static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception ex) { if (Told.Add(what)) Log.Error(what + " failed", ex); }
        }

        internal static bool Finished { get { return _finished; } }

        /// <summary>For the tests.</summary>
        internal static void Reset()
        {
            All.Clear(); SharedThings.Clear(); Told.Clear();
            _loading = null; _finished = false;
        }
    }
}

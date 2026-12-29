using System;
using System.Collections.Generic;
using DNA.CastleMinerZ.Inventory;

namespace CMZLoader
{
    /// <summary>
    /// What is on the tabs of the crafting menu. Mods normally use Api.Crafting. Add is for recipes that are already in
    /// Recipe.CookBook.
    /// </summary>
    public static class CraftingTabs
    {
        public sealed class Entry
        {
            public string Tab, Group;
            public Recipe Recipe;
            /// <summary>The name of the mod that added it, or null.</summary>
            public string Mod;
        }

        static readonly List<Entry> Entries = new List<Entry>();
        static readonly Dictionary<string, InventoryItem.InventoryItemClass> Icons = new Dictionary<string, InventoryItem.InventoryItemClass>();

        /// <summary>
        /// Puts a recipe on a tab. Tabs, groups and recipes are shown in the order in which they come. Mods that use the same
        /// names share the tab or group.
        /// </summary>
        public static void Add(string tab, string group, Recipe recipe)
        {
            ModApi mod = ModApi.Loading;
            Add(tab, group, recipe, mod == null ? null : mod.Mod.Info.Name);
        }

        internal static void Add(string tab, string group, Recipe recipe, string mod)
        {
            if (string.IsNullOrEmpty(tab) || string.IsNullOrEmpty(group) || recipe == null)
                throw new ArgumentException("A crafting tab needs a name, a group and a recipe.");
            Entries.Add(new Entry { Tab = tab, Group = group, Recipe = recipe, Mod = mod });
        }

        /// <summary>The item shown beside the name of a tab. Without one it is the first thing that can be made on it.</summary>
        public static void SetIcon(string tab, InventoryItem.InventoryItemClass item)
        {
            if (!string.IsNullOrEmpty(tab) && item != null && !Icons.ContainsKey(tab)) Icons[tab] = item;
        }

        internal static InventoryItem.InventoryItemClass IconOf(string tab)
        {
            InventoryItem.InventoryItemClass item;
            return Icons.TryGetValue(tab, out item) ? item : null;
        }

        public static IList<Entry> All { get { return Entries.AsReadOnly(); } }

        internal static int Count { get { return Entries.Count; } }
        internal static void CutTo(int count) { if (Entries.Count > count) Entries.RemoveRange(count, Entries.Count - count); }
    }
}

    /// <summary>
    /// It has no namespace, because mods that are already built look for it here.
    /// Room that the crafting menu keeps free for a mod's own slots, in screen pixels. Empty while the game's own crafting
    /// screen is shown.
    /// </summary>
    public static class CraftingSide
    {
        public static Microsoft.Xna.Framework.Rectangle Area;
    }

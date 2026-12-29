using System;
using System.Collections.Generic;
using DNA.CastleMinerZ.Inventory;

namespace CMZLoader
{
    /// <summary>
    /// Recipes for the crafting menu. They are put together after all mods have loaded, so a recipe can use items of any mod, and
    /// one that needs an item that is not there is left out instead of breaking anything.
    /// </summary>
    public sealed class ModCrafting
    {
        sealed class Waiting { public string Tab, Group; public Ingredient Result; public Ingredient[] Cost; }

        readonly ModApi _api;
        readonly List<Waiting> _waiting = new List<Waiting>();
        readonly List<KeyValuePair<string, Ingredient>> _icons = new List<KeyValuePair<string, Ingredient>>();

        internal ModCrafting(ModApi api) { _api = api; }

        /// <summary>
        /// Adds a recipe: Add("Gems", "Rings", new Ingredient("ruby_ring", 1), new Ingredient("ruby", 2), new Ingredient(InventoryItemIDs.Gold, 1)).
        /// The tab and the group appear by themselves, in the order in which they are first used. There is no limit to either.
        /// </summary>
        public void Add(string tab, string group, Ingredient makes, params Ingredient[] cost)
        {
            if (string.IsNullOrEmpty(tab) || string.IsNullOrEmpty(group)) throw new ArgumentException("A recipe needs the name of a tab and of a group.");
            if (cost == null || cost.Length == 0) throw new ArgumentException("A recipe needs at least one ingredient.");
            if (makes.Count < 1 || Array.Exists(cost, delegate(Ingredient i) { return i.Count < 1; })) throw new ArgumentException("The numbers in a recipe must be 1 or more.");
            if (ModApi.Finished) throw new InvalidOperationException("Recipes can only be added in Load() or AfterLoad().");
            _waiting.Add(new Waiting { Tab = tab, Group = group, Result = makes, Cost = (Ingredient[])cost.Clone() });
        }

        /// <summary>Chooses the item shown beside the name of a tab.</summary>
        public void TabIcon(string tab, InventoryItemIDs item) { _icons.Add(new KeyValuePair<string, Ingredient>(tab, new Ingredient(item, 1))); }
        public void TabIcon(string tab, string item) { _icons.Add(new KeyValuePair<string, Ingredient>(tab, new Ingredient(item, 1))); }

        internal void Build()
        {
            foreach (KeyValuePair<string, Ingredient> icon in _icons) CraftingTabs.SetIcon(icon.Key, ClassOf(icon.Value));
            foreach (Waiting w in _waiting)
            {
                string missing = null;
                InventoryItem.InventoryItemClass made = ClassOf(w.Result);
                if (made == null) missing = NameOf(w.Result);
                List<InventoryItem> cost = new List<InventoryItem>();
                foreach (Ingredient i in w.Cost)
                {
                    InventoryItem.InventoryItemClass c = ClassOf(i);
                    if (c == null) { missing = missing ?? NameOf(i); continue; }
                    // The game checks each line on its own, so the same item twice would be counted twice.
                    InventoryItem same = cost.Find(delegate(InventoryItem x) { return x.ItemClass == c; });
                    if (same != null) same.StackCount += i.Count;
                    else cost.Add(c.CreateItem(i.Count));
                }
                if (missing != null)
                {
                    Log.Info("[" + _api.Mod.Info.Id + "] No recipe for " + (made == null ? NameOf(w.Result) : made.Name) + ", because there is no item " + missing);
                    continue;
                }
                // The game does not split an oversized result, and later throws it away as invalid.
                int count = Math.Min(w.Result.Count, made.MaxStackCount);
                if (count < w.Result.Count) Log.Warn("[" + _api.Mod.Info.Id + "] The recipe for " + made.Name + " makes only " + count + ", because no more fit in one slot.");
                // The game shows no list of this type on its own screen. There, a button leads to the crafting menu.
                Recipe recipe = new Recipe(Recipe.RecipeTypes.Advanced, made.CreateItem(count), cost.ToArray());
                Recipe.CookBook.Add(recipe);
                CraftingTabs.Add(w.Tab, w.Group, recipe, _api.Mod.Info.Name);
            }
            _waiting.Clear();
            _icons.Clear();
        }

        /// <summary>False for a recipe that a mod put together wrongly.</summary>
        internal static bool Whole(Recipe r)
        {
            return r != null && r.Result != null && r.Result.ItemClass != null && r.Result.StackCount > 0 && r.Ingredients != null && r.Ingredients.Count > 0
                && r.Ingredients.TrueForAll(delegate(InventoryItem i) { return i != null && i.ItemClass != null; });
        }

        InventoryItem.InventoryItemClass ClassOf(Ingredient i)
        {
            if (i.Name != null) return _api.Items.Find(i.Name);
            InventoryItem.InventoryItemClass c = CustomItem.Find((int)i.Item);
            return c is MissingItemClass ? null : c;
        }

        static string NameOf(Ingredient i) { return i.Name ?? i.Item.ToString(); }
    }
}

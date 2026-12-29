using System;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace CMZLoader
{
    /// <summary>Base class for every mod. Override only what you need.</summary>
    public abstract class Mod
    {
        public ModInfo Info { get; internal set; }

        /// <summary>
        /// This mod's patcher. Classes marked [HarmonyPatch] are applied automatically before Load(),
        /// so this is only needed for patches made by hand. All of them are removed if the mod fails.
        /// </summary>
        public Harmony Harmony { get; internal set; }

        /// <summary>Items, recipes, settings, messages and events. Ready from Load() on, not in the constructor.</summary>
        public ModApi Api { get; internal set; }

        /// <summary>The running game.</summary>
        public CastleMinerZGame Game { get { return CastleMinerZGame.Instance; } }

        /// <summary>Called once, when the game's items and recipes are ready. Add recipes here.</summary>
        public virtual void Load() { }

        /// <summary>Called once, after Load() of every mod. The place for anything that needs another mod.</summary>
        public virtual void AfterLoad() { }

        /// <summary>Called every frame, in menus as well as in a world.</summary>
        public virtual void Update(GameTime time) { }

        /// <summary>Called when the player has entered a world.</summary>
        public virtual void OnWorldEnter() { }

        /// <summary>Called when the player has left a world.</summary>
        public virtual void OnWorldExit() { }

        /// <summary>Adds a recipe to one of the game's own lists. Api.Crafting.Add puts one on any tab.</summary>
        protected void AddRecipe(Recipe.RecipeTypes category, InventoryItemIDs result, int count, params Ingredient[] ingredients)
        {
            if (ingredients == null || ingredients.Length == 0)
                throw new ArgumentException("A recipe needs at least one ingredient.");

            InventoryItem[] items = new InventoryItem[ingredients.Length];
            for (int i = 0; i < items.Length; i++)
            {
                if (ingredients[i].Name != null) throw new ArgumentException("AddRecipe does not take items by name. Use Api.Crafting.Add.");
                items[i] = InventoryItem.CreateItem(ingredients[i].Item, ingredients[i].Count);
            }

            Recipe.CookBook.Add(new Recipe(category, InventoryItem.CreateItem(result, count), items));
            Print("recipe added: " + count + " x " + result, false);
        }

        /// <summary>Shows a line in the in-game message area. Only this player sees it.</summary>
        protected void ShowMessage(string text)
        {
            Print(text, true);
        }

        protected void LogInfo(string text)
        {
            Print(text, false);
        }

        void Print(string text, bool inGame)
        {
            Log.Info("[" + Info.Id + "] " + text);
            if (inGame) ModMessages.Queue(text);
        }
    }

    /// <summary>What a recipe uses up, or makes: an item of the game, an item class of a mod, or an item by its name.</summary>
    public struct Ingredient
    {
        public readonly InventoryItemIDs Item;
        public readonly int Count;
        internal readonly string Name;

        public Ingredient(InventoryItemIDs item, int count) { Item = item; Count = count; Name = null; }

        public Ingredient(InventoryItem.InventoryItemClass item, int count)
        {
            if (item == null) throw new ArgumentNullException("item");
            Item = item.ID; Count = count; Name = null;
        }

        /// <summary>"ruby" is an item of the same mod, "Gems:ruby" one of the mod Gems. It may be added later than the recipe.</summary>
        public Ingredient(string name, int count)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("The ingredient has no name.");
            Item = 0; Count = count; Name = name;
        }
    }
}

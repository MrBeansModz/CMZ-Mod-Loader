using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>
    /// Everything used to farm is in Components, what the essences turn into and augments are in OtherStructure, seeds back
    /// into essence is in Ores, and armor and tools are in SpecialTools. Each of them can hold 60 recipes.
    /// </summary>
    public static class FarmRecipes
    {
        const Recipe.RecipeTypes Farming = Recipe.RecipeTypes.Components;
        const Recipe.RecipeTypes Outputs = Recipe.RecipeTypes.OtherStructure;
        const Recipe.RecipeTypes Reprocessing = Recipe.RecipeTypes.Ores;
        const Recipe.RecipeTypes Wearables = Recipe.RecipeTypes.SpecialTools;

        /// <summary>From this crop on, the recipes go to whichever lists of the game's own screen have room.</summary>
        const int FirstSpread = 24;

        public static void Register()
        {
            InventoryItemIDs inferium = (InventoryItemIDs)Farm.FirstTierEssenceId;
            InventoryItemIDs seedBase = (InventoryItemIDs)Farm.SeedBaseId;

            Add(Farming, seedBase, 1, Item(inferium, 2), Item(InventoryItemIDs.Stick, 1));
            for (int i = 1; i < Farm.BasicTiers; i++)
                Add(Farming, Tier(i), 1, Item(Tier(i - 1), 4));
            Add(Farming, (InventoryItemIDs)Farm.FertilizerId, 2, Item((InventoryItemIDs)Farm.FertilizedEssenceId, 2),
                Item(inferium, 4), Item(InventoryItemIDs.DirtBlock, 2));

            InventoryItemIDs dust = (InventoryItemIDs)Farm.SouliumDustId;
            Add(Farming, (InventoryItemIDs)Farm.SouliumSeedBaseId, 1, Item(seedBase, 1), Item(dust, 2));
            Add(Farming, (InventoryItemIDs)Farm.EmptyJarId, Farm.JarsPerCraft, Item(dust, 1), Item(InventoryItemIDs.SandBlock, Farm.JarSand));
            Add(Farming, (InventoryItemIDs)Farm.SouliumDaggerId, 1, Item(dust, 4), Item((InventoryItemIDs)(Farm.FirstIngotId + 2), 1), Item(InventoryItemIDs.Stick, 1));

            foreach (CropDef c in Farm.Crops)
            {
                if (c.Tier > Farm.BasicTiers) continue;     // see Awakened.Recipes
                List<InventoryItem> cost = new List<InventoryItem>();
                cost.Add(Item(c.Soul == null ? seedBase : (InventoryItemIDs)Farm.SouliumSeedBaseId, 1));
                cost.Add(Item(Tier(c.Tier - 1), 4));
                if (c.Soul != null) cost.Add(Item((InventoryItemIDs)Souls.JarId(c.Soul.Value), Farm.JarsPerSeed));
                if (c.SeedCost > 0) cost.Add(Item(c.Resource, c.SeedCost));
                if (c.Index >= FirstSpread)
                {
                    AddTo("Crops", "Seeds", c.SeedId, 1, cost.ToArray());
                    AddTo("Crops", "Unwanted seeds", c.EssenceId, Farm.SeedEssence, Item((InventoryItemIDs)c.SeedId, 1));
                    AddTo("Crops", "Resources", (int)c.Resource, c.ResourceYield, Item((InventoryItemIDs)c.EssenceId, 4));
                    continue;
                }
                Add(Farming, (InventoryItemIDs)c.SeedId, 1, cost.ToArray());
                Add(Reprocessing, (InventoryItemIDs)c.EssenceId, Farm.SeedEssence, Item((InventoryItemIDs)c.SeedId, 1));

                if (c.ResourceYield > 0)
                    Add(Outputs, c.Resource, c.ResourceYield, Item((InventoryItemIDs)c.EssenceId, 4));
            }

            foreach (AugmentDef a in Augments.All)
                for (int level = 1; level <= a.FirstLevels; level++)
                {
                    int t = a.Tiers[level - 1];
                    Add(Outputs, (InventoryItemIDs)a.Id(level), 1, Item(Tier(t), 4), Item((InventoryItemIDs)(Farm.FirstIngotId + t), 2),
                        level == 1 ? Item(a.Theme, a.ThemeCount) : Item((InventoryItemIDs)a.Id(level - 1), 1));
                }

            for (int t = 0; t < Farm.BasicTiers; t++)
            {
                int made = Farm.FirstAcceleratorId + t;
                Add(Farming, (InventoryItemIDs)made, 1, Item(Tier(t), Farm.AcceleratorEssence),
                    t == 0 ? Item(InventoryItemIDs.RockBlock, Farm.AcceleratorStone) : Item((InventoryItemIDs)(made - 1), 1));

                int can = Farm.FirstCanId + t, scythe = Farm.FirstScytheId + t;
                if (t == 0)
                {
                    Add(Farming, (InventoryItemIDs)can, 1, Item(Tier(t), 4), Item(InventoryItemIDs.Iron, 5), Item((InventoryItemIDs)Farm.FertilizedEssenceId, 1));
                    Add(Farming, (InventoryItemIDs)scythe, 1, Item(Tier(t), 4), Item(InventoryItemIDs.Iron, 4), Item(InventoryItemIDs.Stick, 2));
                }
                else
                {
                    Add(Farming, (InventoryItemIDs)can, 1, Item(Tier(t), 4), Item((InventoryItemIDs)(can - 1), 1));
                    Add(Farming, (InventoryItemIDs)scythe, 1, Item(Tier(t), 4), Item((InventoryItemIDs)(scythe - 1), 1));
                }

                InventoryItemIDs ingot = (InventoryItemIDs)(Farm.FirstIngotId + t);
                Add(Farming, ingot, 1, Item(Tier(t), 1), Item((InventoryItemIDs)Farm.ShardId, 1), Item(InventoryItemIDs.Iron, 1));
                for (int kind = 0; kind < Farm.ToolKinds.Length; kind++)
                    Add(Wearables, (InventoryItemIDs)Tools.Id(kind, t), 1, Item(ingot, Farm.ToolIngots[kind]),
                        t == 0 ? Item(InventoryItemIDs.Stick, 2) : Item((InventoryItemIDs)Tools.Id(kind, t - 1), 1));

                for (int p = 0; p < Farm.ArmorPieces.Length; p++)
                {
                    int piece = Farm.FirstArmorId + t * Farm.ArmorPieces.Length + p;
                    Add(Wearables, (InventoryItemIDs)piece, 1, Item(Tier(t), Farm.ArmorEssence[p]),
                        t == 0 ? Item(InventoryItemIDs.Iron, Farm.ArmorIron[p]) : Item((InventoryItemIDs)(piece - Farm.ArmorPieces.Length), 1));
                }
            }
        }

        static readonly Dictionary<Recipe.RecipeTypes, int> Ours = new Dictionary<Recipe.RecipeTypes, int>();
        static readonly Recipe.RecipeTypes[] Spare =
        {
            Recipe.RecipeTypes.Containers, Recipe.RecipeTypes.Walls, Recipe.RecipeTypes.Doors, Recipe.RecipeTypes.SpawnPoints, Recipe.RecipeTypes.Explosives,
            Recipe.RecipeTypes.LaserSwords, Recipe.RecipeTypes.Spades, Recipe.RecipeTypes.Axes, Recipe.RecipeTypes.Pickaxes
        };

        static bool HasRoom(Recipe.RecipeTypes list) { return Recipe.CookBook.FindAll(delegate(Recipe r) { return r.Type == list; }).Count < 60; }

        static Recipe.RecipeTypes SpareList()
        {
            Recipe.RecipeTypes list = Array.Find(Spare, HasRoom);
            Ours[list] = 1;
            return list;
        }

        // ---- the tabs of the Slate crafting screen ----

        /// <summary>Tabs and their groups in the order in which they are shown. What is not in here comes after it.</summary>
        static readonly string[][] TabOrder =
        {
            new[] { "Farming", "Essence", "Ingots", "Tools", "Accelerators", "Souls", "Apples", "Agglomeratios", "Brews", "Essence Coal", "Leaves" },
            new[] { "Crops", "Seeds", "Star crops", "Resources", "Unwanted seeds" },
            new[] { "Augments", "Movement", "Survival", "Digging", "Fighting" },
            new[] { "Essence tools", "Pickaxes", "Spades", "Axes", "Paxels", "Sickles", "Hoe and shears", "Fishing rods", "Swords", "Spears", "Bows", "Crossbows", "Arrows", "Rifles", "Blasters" },
            new[] { "Armor" },
            new[] { "Machines", "Farm machines", "Processing", "Automation", "Upgrades", "Storage and defense", "Souls", "Crystal lamps" },
            new[] { "Altar" }
        };

        sealed class Shown { public string Tab, Group; public Recipe Recipe; public int Place, Within, Number; }
        static readonly List<Shown> Waiting = new List<Shown>();

        static void Show(string tab, string group, Recipe recipe) { Waiting.Add(new Shown { Tab = tab, Group = group, Recipe = recipe }); }

        /// <summary>After all recipes: puts them on the tabs, seeds and what comes from them by the tier of the crop, augments by kind and level.</summary>
        internal static void FillTabs()
        {
            for (int i = 0; i < Waiting.Count; i++)
            {
                Shown s = Waiting[i];
                int tab = Array.FindIndex(TabOrder, delegate(string[] t) { return t[0] == s.Tab; }), group = tab < 0 ? -1 : Array.IndexOf(TabOrder[tab], s.Group, 1);
                s.Place = (tab < 0 ? 99 : tab) * 100 + (group < 0 ? 99 : group);
                s.Within = s.Tab == "Augments" ? (int)s.Recipe.Result.ItemClass.ID : s.Tab == "Crops" && s.Group != "Star crops" ? TierOf(s.Recipe) : 0;
                s.Number = i;
            }
            Waiting.Sort(delegate(Shown a, Shown b) { return a.Place != b.Place ? a.Place.CompareTo(b.Place) : a.Within != b.Within ? a.Within.CompareTo(b.Within) : a.Number.CompareTo(b.Number); });
            foreach (Shown s in Waiting) CraftingTabs.Add(s.Tab, s.Group, s.Recipe);
            Waiting.Clear();
        }

        static int TierOf(Recipe recipe)
        {
            int made = (int)recipe.Result.ItemClass.ID, from = (int)recipe.Ingredients[0].ItemClass.ID;
            CropDef crop = Array.Find(Farm.Crops, delegate(CropDef c) { return c.SeedId == made || c.SeedId == from || c.EssenceId == from; });
            return crop == null ? 0 : crop.Tier;
        }

        /// <summary>For everything new: a recipe on any tab of the Slate crafting screen. The game's own screen has room for 60 in
        /// each of its lists, so there it goes to the first list that still has room.</summary>
        public static void AddTo(string tab, string group, int result, int count, params InventoryItem[] cost)
        {
            Recipe.RecipeTypes list = SpareList();
            InventoryItem made = Item((InventoryItemIDs)result, count);
            Recipe recipe = new Recipe(list, made, cost);
            Recipe.CookBook.Add(recipe);
            Show(tab, group, recipe);
        }

        /// <summary>An ingredient, by the number of the item.</summary>
        public static InventoryItem Of(int id, int count) { return Item((InventoryItemIDs)id, count); }
        public static InventoryItem Of(InventoryItemIDs id, int count) { return Item(id, count); }

        static InventoryItemIDs Tier(int index) { return (InventoryItemIDs)(Farm.FirstTierEssenceId + index); }

        static InventoryItem Item(InventoryItemIDs id, int count) { return InventoryItem.CreateItem(id, count); }

        static void Add(Recipe.RecipeTypes category, InventoryItemIDs result, int count, params InventoryItem[] cost)
        {
            InventoryItem made = Item(result, count);
            // The game does not split an oversized result, and later throws it away as invalid.
            if (count > made.MaxStackCount) made = Item(result, made.MaxStackCount);
            Recipe recipe = new Recipe(HasRoom(category) ? category : SpareList(), made, cost);
            Recipe.CookBook.Add(recipe);
            int id = (int)result;
            int level;
            AugmentDef augment = Augments.Find(id, out level);
            if (augment != null)
            {
                Show("Augments", augment.Group, recipe);
                return;
            }
            int tool = id - Farm.FirstToolId;
            if (tool >= 0 && tool < Farm.ToolKinds.Length * Farm.BasicTiers)
            {
                Show("Essence tools", Farm.ToolKinds[tool / Farm.BasicTiers] + "s", recipe);
                return;
            }
            if (category == Wearables)
            {
                Show("Armor", Farm.TierNames[(id - Farm.FirstArmorId) / Farm.ArmorPieces.Length], recipe);
                return;
            }
            string crops = category == Outputs ? "Resources" : category == Reprocessing ? "Unwanted seeds" : id >= Farm.FirstSeedId && id < Farm.FirstCropEssenceId ? "Seeds" : null;
            if (crops != null) { Show("Crops", crops, recipe); return; }
            Show("Farming", id >= Farm.FirstAcceleratorId && id < Farm.FirstAcceleratorId + Farm.BasicTiers ? "Accelerators"
                : id >= Farm.FirstCanId && id < Farm.FirstScytheId + Farm.BasicTiers ? "Tools"
                : id == Farm.SouliumSeedBaseId || id == Farm.EmptyJarId || id == Farm.SouliumDaggerId ? "Souls"
                : id >= Farm.FirstIngotId && id < Farm.FirstIngotId + Farm.BasicTiers ? "Ingots" : "Essence", recipe);
        }

        const int FullSize = 24, SmallSize = 40;

        /// <summary>
        /// The game lists a category in one column without wrapping. The free area runs from x=393 to the
        /// panel's edge at x=601, which holds 3 x 8 full-size icons, 4 x 10 smaller or 5 x 12 tiny ones.
        /// </summary>
        internal static Point Slot(int index, int count)
        {
            int rows = count <= FullSize ? 8 : count <= SmallSize ? 10 : 12, pitch = count <= FullSize ? 65 : count <= SmallSize ? 52 : 41;
            return new Point(393 + index / rows * pitch, 40 + index % rows * pitch);
        }

        [HarmonyPatch(typeof(Tier2Item), MethodType.Constructor, new Type[]
            { typeof(string), typeof(Recipe.RecipeTypes), typeof(Tier1Item), typeof(CraftingScreen) })]
        static class GridLayout
        {
            static void Postfix(Recipe.RecipeTypes __1, Point[] ____itemLocations)
            {
                if (__1 != Farming && __1 != Outputs && __1 != Reprocessing && __1 != Wearables && !Ours.ContainsKey(__1)) return;
                Farm.Guard("Crafting grid", delegate
                {
                    for (int i = 0; i < ____itemLocations.Length; i++)
                        ____itemLocations[i] = Slot(i, ____itemLocations.Length);
                });
            }
        }

        /// <summary>Shrinks the icons of a long list. The game draws and clicks with these boxes, and recalculates them all before this.</summary>
        [HarmonyPatch(typeof(Tier2Item), "UpdateScaledLocation")]
        static class SmallIcons
        {
            static void Postfix(Rectangle[] ____scaledItemLocations)
            {
                if (____scaledItemLocations.Length <= FullSize) return;
                int size = ____scaledItemLocations.Length <= SmallSize ? 51 : 40;
                for (int i = 0; i < ____scaledItemLocations.Length; i++)
                {
                    ____scaledItemLocations[i].Width = ____scaledItemLocations[i].Width * size / 64;
                    ____scaledItemLocations[i].Height = ____scaledItemLocations[i].Height * size / 64;
                }
            }
        }
    }
}

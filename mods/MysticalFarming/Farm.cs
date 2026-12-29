using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>One plantable crop. Index and all item IDs are written to save files: never renumber or reorder.</summary>
    public class CropDef
    {
        public int Index;
        public string Name;
        public int Tier;                    // 1-6
        public Color Color;
        public InventoryItemIDs Resource;   // what the essence is crafted into, and what the seed is made from
        public int ResourceYield;           // items made from 4 essence
        public int SeedCost;                // resource items needed for one seed
        public SoulKind? Soul;              // set for monster crops: their seeds need soul jars instead of the resource

        public int SeedId { get { return Farm.FirstSeedId + Index; } }

        /// <summary>The item harvested from this crop. Inferium gives tier-1 essence directly.</summary>
        public int EssenceId { get { return Index == 0 ? Farm.FirstTierEssenceId : Farm.FirstCropEssenceId + Index; } }

        /// <summary>Ammo has its own icon and fruit shape, because its colors are close to the metals'.</summary>
        public bool IsAmmo { get { return Resource >= InventoryItemIDs.Bullets && Resource <= InventoryItemIDs.BloodStoneBullets || Resource == InventoryItemIDs.LaserBullets; } }

        /// <summary>The highest crops grow only on farmland of their own tier.</summary>
        public bool NeedsFarmland { get { return Tier > Farm.BasicTiers; } }

        /// <summary>Star crops: the item that must lie buried under their soil, or 0. They take no fertilizer and never give a second seed.</summary>
        public int Crux;

        public double GrowSeconds { get { return (Crux != 0 ? Insanium.GrowMinutes : Farm.GrowMinutes[Tier - 1]) * 60.0; } }
    }

    /// <summary>Shared numbers. All balance values live here.</summary>
    public static class Farm
    {
        public const int FirstTierEssenceId = 1000;  // 1000-1004: Inferium, Prudentium, Tertium, Imperium, Supremium, and 1005 Awakened Supremium
        public const int SeedBaseId = 1010;
        public const int FertilizerId = 1011;
        public const int FertilizedEssenceId = 1012;
        public const int FirstSeedId = 1100;         // + CropDef.Index
        public const int FirstCropEssenceId = 1200;  // + CropDef.Index (0 unused)
        public const int FirstAcceleratorId = 1020;  // + tier index (0-5)
        public const int FirstCanId = 1030;          // + tier index
        public const int FirstScytheId = 1040;       // + tier index
        public const int ShardId = 1013;
        public const int SouliumDustId = 1014, SouliumSeedBaseId = 1015, SouliumDaggerId = 1016;
        public const int CognizantDustId = 1017, AwakenedDaggerId = 1018;
        public const int FirstIngotId = 1050;        // + tier index
        public const int FirstAugmentId = 1400;      // + kind * 5 + level - 1 (see Augments)
        public const int FirstToolId = 1060;         // + kind * 5 + tier index 0-4 (kinds: see ToolKinds). Always use Tools.Id and Tools.Find.
        public const int FirstAwakenedToolId = 1090; // + kind
        public const int EmptyJarId = 1080;
        public const int FirstSoulJarId = 1081;      // + SoulKind
        public const int FirstArmorId = 1300;        // + tier index * 4 + piece (0 helmet, 1 chest, 2 legs, 3 boots)

        public const int Stages = 8;                 // 0 = just planted, 7 = ready
        public static readonly double[] GrowMinutes = { 4, 6, 8, 10, 12, 20 };

        public const double OreEssenceChance = 0.25;
        public const double GrassEssenceChance = 0.05;
        public const double ShardChance = 0.25;      // Prosperity Shards, from ore
        public const int MostShards = 2;             // 1 to this many
        public const double KillEssenceChance = 0.20;
        public const double SouliumChance = 0.25;    // from bloodstone in Hell
        public const double ExtraSeedChance = 0.10;  // on harvesting a ready crop
        public const double FertilizedChance = 0.10; // of a Fertilized Essence, on harvesting any crop but Inferium
        public const int SeedEssence = 2;            // essence back from one unwanted seed

        /// <summary>Essence Farmland: soil that was given an essence. Seeds come more often, most on the crop's own tier.</summary>
        public const double FarmlandSeedChance = 0.10, MatchingFarmlandSeedChance = 0.20;   // on top of ExtraSeedChance
        public const int EssencePerHarvest = 2, RareEssencePerHarvest = 1;  // the second one is for crops that need their own farmland

        /// <summary>Inferium gives one more essence for each tier of the farmland. Farmland is a tier index, or -1.</summary>
        public static int HarvestAmount(CropDef crop, int farmland) { return (crop.NeedsFarmland ? RareEssencePerHarvest : EssencePerHarvest) + (crop.Index == 0 ? farmland + 1 : 0); }

        public static double SeedChance(CropDef crop, int farmland)
        {
            if (crop.Crux != 0) return 0;
            if (crop.NeedsFarmland) return ExtraSeedChance;     // it always has the matching farmland, so that is no bonus
            return ExtraSeedChance + (farmland < 0 ? 0 : farmland == crop.Tier - 1 ? MatchingFarmlandSeedChance : FarmlandSeedChance);
        }

        /// <summary>Growth accelerators sit under the soil. Each one adds this much speed: 0.2 = 20% faster.</summary>
        public static readonly double[] AcceleratorSpeed = { 0.2, 0.4, 0.6, 0.8, 1.0, 1.25 };
        public const int MaxAccelerators = 4;        // under one block of soil
        public const int AcceleratorEssence = 4;     // essence of its tier for each one
        public const int AcceleratorStone = 8;       // for the first tier; the others are made from the one before

        /// <summary>Watering cans and scythes reach this many blocks around the crop: 1 = 3x3, 6 = 13x13.</summary>
        public static readonly int[] ToolReach = { 1, 2, 3, 4, 5, 6 };
        public static readonly double[] CanSpeed = { 4, 6, 8, 10, 12, 15 };   // extra seconds of growth for each second of watering
        public const double UseSeconds = 0.3;                               // the loader's time between two uses
        public static readonly float[] ScytheDamage = { 1f, 2f, 3f, 4.5f, 6f, 8.5f };  // the game's knives do 0.5 to 3
        public static readonly float[] ScytheSweep = { 2f, 2.4f, 2.8f, 3.2f, 3.6f, 4.2f };    // blocks around the monster that was hit

        /// <summary>Essence tools never wear out. Each one digs like a tool of the game, but faster.</summary>
        public static readonly string[] ToolKinds = { "Pickaxe", "Spade", "Axe", "Sword" };
        public static readonly int[] ToolIngots = { 3, 1, 3, 2 };
        public static readonly InventoryItemIDs[][] ToolsLike =
        {
            new[] { InventoryItemIDs.IronPickAxe, InventoryItemIDs.GoldPickAxe, InventoryItemIDs.DiamondPickAxe, InventoryItemIDs.DiamondPickAxe, InventoryItemIDs.BloodstonePickAxe, InventoryItemIDs.BloodstonePickAxe },
            new[] { InventoryItemIDs.IronSpade, InventoryItemIDs.GoldSpade, InventoryItemIDs.DiamondSpade, InventoryItemIDs.DiamondSpade, InventoryItemIDs.DiamondSpade, InventoryItemIDs.DiamondSpade },
            new[] { InventoryItemIDs.IronAxe, InventoryItemIDs.GoldAxe, InventoryItemIDs.DiamondAxe, InventoryItemIDs.DiamondAxe, InventoryItemIDs.DiamondAxe, InventoryItemIDs.DiamondAxe }
        };
        public static readonly float[] ToolSpeed = { 1.25f, 1.25f, 1.25f, 2f, 2f, 3f };
        /// <summary>Seconds between two swings; the game's tools take 0.3. Easy blocks break with every swing, so this is what makes a tool faster on them.</summary>
        public static readonly double[] DigSwing = { 0.2, 0.19, 0.18, 0.16, 0.14, 0.12 };
        public static readonly float[][] ToolDamage =
        {
            new[] { 0.5f, 1f, 2f, 3f, 4f, 5.5f }, new[] { 0.5f, 1f, 2f, 3f, 4f, 5.5f }, new[] { 0.7f, 1.3f, 2.5f, 4f, 5.5f, 7.5f },
            new[] { 3f, 4.5f, 6.5f, 9f, 13f, 18f }       // the game's laser swords do 8
        };

        public static readonly Color SoulColor = new Color(168, 96, 230);
        public const int JarsPerSeed = 4, JarsPerCraft = 4, JarSand = 4;
        public const float DaggerDamage = 2.5f, AwakenedDaggerDamage = 7f;     // the game's knives do 0.5 to 3
        public const int DaggerJars = 1, AwakenedDaggerJars = 2;    // filled by one kill

        /// <summary>Cognizant Dust from a dragon, by the game's dragon types from the weakest (fire) to the strongest (undead).</summary>
        public static readonly int[] DragonDust = { 3, 3, 4, 5, 6 }, DragonDustMore = { 1, 2, 2, 2, 3 };    // at least, and up to this many more
        public const int DragonCrop = 28, DragonBloodstone = 8, DragonEssencePerDust = 12, DragonSeedDust = 4;
        public const int AwakenedEssenceDust = 1;

        /// <summary>Damage a full set takes away, by tier, and each piece's share of it.</summary>
        public static readonly float[] ArmorProtection = { 0.20f, 0.30f, 0.40f, 0.55f, 0.70f, 0.80f };
        public static readonly float[] ArmorShare = { 0.20f, 0.40f, 0.25f, 0.15f };
        public static readonly string[] ArmorPieces = { "Helmet", "Chestplate", "Leggings", "Boots" };
        public static readonly int[] ArmorEssence = { 3, 5, 4, 2 };
        public static readonly int[] ArmorIron = { 5, 8, 7, 4 };    // for the first tier; the others are made from the piece before

        public static readonly string[] TierNames = { "Inferium", "Prudentium", "Tertium", "Imperium", "Supremium", "Awakened Supremium" };
        public const int BasicTiers = 5, AwakenedTier = 5, AllTiers = 6;    // tier indexes 0-4, and the one above them
        public static readonly Color[] TierColors =
        {
            new Color(120, 200, 60), new Color(40, 160, 80), new Color(230, 140, 40),
            new Color(60, 150, 230), new Color(210, 50, 60), new Color(255, 120, 190)
        };

        public static readonly CropDef[] Crops =
        {
            Crop(0, "Inferium", 1, 120, 200, 60, InventoryItemIDs.DirtBlock, 0, 0),
            Crop(1, "Stone", 1, 140, 140, 140, InventoryItemIDs.RockBlock, 16, 8),
            Crop(2, "Wood", 1, 150, 105, 60, InventoryItemIDs.LogBlock, 8, 4),
            Crop(3, "Coal", 2, 55, 55, 60, InventoryItemIDs.Coal, 6, 4),
            Crop(4, "Copper", 2, 215, 120, 60, InventoryItemIDs.Copper, 4, 4),
            Crop(5, "Iron", 3, 205, 195, 185, InventoryItemIDs.Iron, 4, 4),
            Crop(6, "Explosive Powder", 3, 200, 70, 45, InventoryItemIDs.ExplosivePowder, 2, 4),
            Crop(7, "Slime", 4, 90, 220, 120, InventoryItemIDs.Slime, 2, 2),
            Crop(8, "Gold", 4, 245, 205, 60, InventoryItemIDs.Gold, 3, 4),
            Crop(9, "Diamond", 5, 120, 230, 240, InventoryItemIDs.Diamond, 1, 4),
            Crop(10, "Bloodstone", 5, 165, 20, 35, InventoryItemIDs.BloodStoneBlock, 2, 4),
            Crop(11, "Lantern", 2, 255, 236, 160, InventoryItemIDs.LanternBlock, 4, 4),
            Crop(12, "Bullet", 2, 190, 140, 75, InventoryItemIDs.Bullets, 100, 100),
            Crop(13, "Iron Bullet", 3, 165, 180, 205, InventoryItemIDs.IronBullets, 100, 100),
            Crop(14, "Gold Bullet", 4, 235, 180, 35, InventoryItemIDs.GoldBullets, 100, 100),
            Crop(15, "Diamond Bullet", 5, 95, 205, 225, InventoryItemIDs.DiamondBullets, 100, 100),
            Crop(16, "Space Rock", 5, 150, 80, 210, InventoryItemIDs.SpaceRockInventory, 2, 4),
            Crop(17, "Dirt", 1, 105, 70, 40, InventoryItemIDs.DirtBlock, 16, 8),
            Crop(18, "Sand", 1, 225, 205, 140, InventoryItemIDs.SandBlock, 16, 8),
            Crop(19, "Snow", 1, 240, 245, 250, InventoryItemIDs.Snow, 16, 8),
            Crop(20, "Ice", 1, 130, 180, 245, InventoryItemIDs.Ice, 16, 8),
            Crop(21, "Grenade", 3, 85, 105, 55, InventoryItemIDs.Grenade, 2, 2),
            Crop(22, "TNT", 4, 225, 60, 40, InventoryItemIDs.TNT, 2, 2),
            Crop(23, "Laser Bullet", 5, 80, 255, 90, InventoryItemIDs.LaserBullets, 100, 100),
            Monster(24, "Zombie", 3, 110, 165, 80, SoulKind.Zombie, InventoryItemIDs.IronOre, 6),
            Monster(25, "Skeleton", 3, 225, 215, 190, SoulKind.Skeleton, InventoryItemIDs.GoldOre, 4),
            Monster(26, "Demon", 4, 205, 55, 25, SoulKind.Demon, InventoryItemIDs.ExplosivePowder, 5),
            Monster(27, "Alien", 5, 70, 215, 190, SoulKind.Alien, InventoryItemIDs.Diamond, 2),
            Crop(28, "Dragon", 6, 120, 45, 165, InventoryItemIDs.BloodStoneBlock, DragonBloodstone, 0),
            Crop(29, "Torch", 1, 255, 150, 40, InventoryItemIDs.Torch, 24, 8),
            Crop(30, "Iron Window", 2, 170, 215, 235, InventoryItemIDs.GlassWindowIron, 8, 4),
            Crop(31, "Brass Casing", 2, 205, 160, 60, InventoryItemIDs.BrassCasing, 1000, 200),
            Crop(32, "Fancy Lantern", 2, 255, 200, 95, InventoryItemIDs.LanternFancyBlock, 4, 4),
            Crop(33, "Crate", 2, 175, 118, 62, InventoryItemIDs.Crate, 2, 2),
            Crop(34, "Strong Door", 3, 118, 128, 145, InventoryItemIDs.IronDoor, 2, 1),
            Crop(35, "Bulletproof Window", 3, 105, 190, 160, InventoryItemIDs.GlassWindowGold, 6, 4),
            Crop(36, "Iron Wall", 3, 178, 184, 194, InventoryItemIDs.IronWall, 4, 4),
            Crop(37, "Sticky Grenade", 3, 125, 195, 45, InventoryItemIDs.StickyGrenade, 2, 2),
            Crop(38, "Respawn Beacon", 3, 70, 140, 255, InventoryItemIDs.SpawnBasic, 1, 1),
            Crop(39, "Rocket Launcher", 4, 105, 125, 65, InventoryItemIDs.RocketLauncher, 2, 1),
            Crop(40, "Guided Missile", 5, 228, 230, 238, InventoryItemIDs.RocketLauncherGuided, 1, 1),
            Crop(41, "C4", 5, 215, 195, 150, InventoryItemIDs.C4, 3, 2),
            Crop(42, "Diamond Wall", 5, 95, 215, 240, InventoryItemIDs.DiamondWall, 1, 2),
            Insanium.Star(43, "Infernal Star", 255, 98, 30, Insanium.StarId, 1, Insanium.InfernalCruxId),
            Insanium.Star(44, "Dragon Scale", 32, 158, 116, Insanium.ScaleId, 3, Insanium.DragonCruxId),
            Crop(45, "Soulium", 4, 150, 62, 232, (InventoryItemIDs)SouliumDustId, 1, 4),
            Crop(48, "Fish", 2, 90, 150, 190, (InventoryItemIDs)HandTools.FirstFishId, 3, 4),
            Crop(50, "Air", 3, 185, 240, 235, (InventoryItemIDs)Elements.FirstMixId, 2, 4),
            Crop(51, "Earth", 3, 146, 122, 58, (InventoryItemIDs)(Elements.FirstMixId + 1), 2, 4),
            Crop(52, "Fire", 3, 255, 92, 24, (InventoryItemIDs)(Elements.FirstMixId + 2), 2, 4),
            Crop(53, "Water", 2, 30, 112, 222, (InventoryItemIDs)(Elements.FirstMixId + 3), 2, 4),
            Crop(54, "Nature", 4, 48, 192, 62, (InventoryItemIDs)(Elements.FirstMixId + 4), 2, 4),
            Crop(55, "Honey", 4, 250, 172, 28, (InventoryItemIDs)Elements.HoneyId, 2, 4)
        };

        /// <summary>One more than the highest crop index. Some indexes may be unused, so look a crop up with CropAt, not in Crops.</summary>
        public static readonly int CropSlots = Slots();
        static readonly CropDef[] ByIndex = InOrder();

        static int Slots()
        {
            int most = 0;
            foreach (CropDef c in Crops) most = Math.Max(most, c.Index);
            return most + 1;
        }

        static CropDef[] InOrder()
        {
            CropDef[] all = new CropDef[CropSlots];
            foreach (CropDef c in Crops) all[c.Index] = c;
            return all;
        }

        /// <summary>The crop with this index, or null.</summary>
        public static CropDef CropAt(int index) { return index >= 0 && index < CropSlots ? ByIndex[index] : null; }

        internal static CropDef Crop(int index, string name, int tier, int r, int g, int b, InventoryItemIDs res, int yield, int cost)
        {
            CropDef c = new CropDef();
            c.Index = index; c.Name = name; c.Tier = tier; c.Color = new Color(r, g, b);
            c.Resource = res; c.ResourceYield = yield; c.SeedCost = cost;
            return c;
        }

        static CropDef Monster(int index, string name, int tier, int r, int g, int b, SoulKind soul, InventoryItemIDs res, int yield)
        {
            CropDef c = Crop(index, name, tier, r, g, b, res, yield, 0);
            c.Soul = soul;
            return c;
        }

        static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>For Harmony patches: an error is logged once per place and never reaches the game.</summary>
        public static void Guard(string where, Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                bool first;
                lock (Reported) first = Reported.Add(where);
                if (first) Log.Error("[MysticalFarming] " + where, ex);
            }
        }
    }
}
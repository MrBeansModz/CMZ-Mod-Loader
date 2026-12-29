using System;
using System.Collections.Generic;
using System.Globalization;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>The numbers and the recipes of the machines that make one item out of others: Seed Reprocessor, Essence Furnace, Ore Infuser, Soul Extractor.</summary>
    static class ProcessWork
    {
        public const int ReprocessorId = 1505, FurnaceId = 1506, InfuserId = 1507, ExtractorId = 1508;

        internal static void AddRecipes()
        {
            int ingot = Farm.FirstIngotId;
            Make(ReprocessorId, FarmRecipes.Of(ingot + 1, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 8), FarmRecipes.Of(Farm.SeedBaseId, 4), FarmRecipes.Of(InventoryItemIDs.Coal, 8));
            Make(FurnaceId, FarmRecipes.Of(ingot + 1, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 8), FarmRecipes.Of(InventoryItemIDs.RockBlock, 32), FarmRecipes.Of(InventoryItemIDs.Coal, 16));
            Make(InfuserId, FarmRecipes.Of(ingot + 2, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 10), FarmRecipes.Of(InventoryItemIDs.Diamond, 2), FarmRecipes.Of(InventoryItemIDs.RockBlock, 32));
            Make(ExtractorId, FarmRecipes.Of(ingot + 2, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 10), FarmRecipes.Of(Farm.SouliumDustId, 8), FarmRecipes.Of(Farm.EmptyJarId, 4));
        }

        static void Make(int id, params InventoryItem[] cost) { FarmRecipes.AddTo("Machines", "Processing", id, 1, cost); }

        /// <summary>Makes something out of one or two kinds of items in the crates, if they are all there. Room is how many must fit, when it may become more.</summary>
        internal static bool Turn(Device d, List<Crate> crates, int to, int count, int room, int from, int cost, int with, int withCost, ref bool full)
        {
            if (Crates.Count(crates, from) < cost || withCost > 0 && Crates.Count(crates, with) < withCost) return false;
            if (!Machine.HasRoom(d, new KeyValuePair<int, int>(to, room))) { full = true; return false; }
            Machine.Put(d, to, count);
            Crates.Take(crates, from, cost);
            if (withCost > 0) Crates.Take(crates, with, withCost);
            return true;
        }

        internal static string Percent(double share) { return (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%"; }
    }

    /// <summary>What the four have in common: everything comes out of the crates and goes back into them.</summary>
    abstract class ProcessMachine : Machine
    {
        protected override bool HasArea { get { return false; } }
        protected override bool MakesItems { get { return true; } }

        internal sealed override MachineState Work(Device d, List<Crate> crates)
        {
            bool full = false;
            if (crates.Count > 0 && Work(d, crates, ref full)) return MachineState.Working;
            return full ? MachineState.Full : MachineState.NoInput;
        }

        protected abstract bool Work(Device d, List<Crate> crates, ref bool full);
    }

    /// <summary>Turns seeds that nobody needs back into essence, a little better than by hand.</summary>
    sealed class SeedReprocessor : ProcessMachine
    {
        /// <summary>By hand they would give twice Farm.SeedEssence.</summary>
        public const int Seeds = 2, Essence = Farm.SeedEssence * Seeds + 1;
        public const int Kept = 16;     // of each kind in the first mode, so that nobody loses the last ones by accident

        public override int Number { get { return 6; } }
        public override int ItemId { get { return ProcessWork.ReprocessorId; } }
        public override string Name { get { return "Seed Reprocessor"; } }
        public override string Description { get { return "Left click a metal wall. Grinds " + Seeds + " seeds in a crate beside it into " + Essence + " essence. Burns coal."; } }
        public override Color Color { get { return new Color(46, 138, 134); } }
        protected override double WorkSeconds { get { return 3; } }
        protected override int Modes { get { return 2; } }
        protected override string ModeName(int mode) { return mode == 0 ? "keeps " + Kept + " of each" : "all seeds"; }
        protected override string Why(MachineState state) { return state == MachineState.Working ? "grinding" : "needs " + Seeds + " spare seeds of one kind in a crate beside it"; }
        internal override string Guide(Device d) { return Seeds + " seeds of a crop make " + Essence + " of its essence, by hand only " + Seeds * Farm.SeedEssence + ". An empty hand chooses whether it keeps " + Kept + " of each kind."; }

        protected override bool Work(Device d, List<Crate> crates, ref bool full)
        {
            int kept = Mode(d) == 0 ? Kept : 0;
            foreach (CropDef c in Farm.Crops)
                // Seeds of star crops are left alone: their essence comes only from above a crux.
                if (c.Crux == 0 && Crates.Count(crates, c.SeedId) >= kept + Seeds && ProcessWork.Turn(d, crates, c.EssenceId, Essence, Essence, c.SeedId, Seeds, 0, 0, ref full)) return true;
            return false;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.ReprocessorBody, MachineModels.ReprocessorBodyFar),
            MachinePart.Of("accent", MachineModels.ReprocessorAccent, MachineModels.ReprocessorAccentFar, true),
            MachinePart.Of("lamp", MachineModels.ReprocessorLamp, MachineModels.ReprocessorLampFar, true, true),
            MachinePart.Of("fire", MachineModels.ReprocessorFire, MachineModels.ReprocessorFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.ReprocessorAsh, MachineModels.ReprocessorAshFar, false, false, false),
            MachinePart.Of("left", MachineModels.ReprocessorLeft, MachineModels.ReprocessorLeftFar, true),
            MachinePart.Of("right", MachineModels.ReprocessorRight, MachineModels.ReprocessorRightFar, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            // Two rollers that pull the seeds down between them. The front is +Z.
            if (part == "left") return Matrix.CreateRotationX(-angle) * Matrix.CreateTranslation(0, 1.24f, 0.115f);
            if (part == "right") return Matrix.CreateRotationX(angle) * Matrix.CreateTranslation(0, 1.24f, -0.115f);
            return Matrix.Identity;
        }
    }

    /// <summary>Smelts ore into bars. A Machine Upgrade makes it faster, and sometimes there is a bar more.</summary>
    sealed class EssenceFurnace : ProcessMachine
    {
        public const int Ore = 2;       // for one bar, as in the game's own recipes
        /// <summary>The chance of a second bar, by number of the upgrade.</summary>
        public static readonly double[] MoreBars = { 0, 0.05, 0.10, 0.20, 0.30, 0.40, 0.50 };
        internal static readonly InventoryItemIDs[][] Smelts =
        {
            new[] { InventoryItemIDs.CopperOre, InventoryItemIDs.Copper }, new[] { InventoryItemIDs.IronOre, InventoryItemIDs.Iron }, new[] { InventoryItemIDs.GoldOre, InventoryItemIDs.Gold }
        };
        static readonly Random Rng = new Random();

        public override int Number { get { return 7; } }
        public override int ItemId { get { return ProcessWork.FurnaceId; } }
        public override string Name { get { return "Essence Furnace"; } }
        public override string Description { get { return "Left click a metal wall. Smelts the ore in a crate beside it. Better upgrades give more bars. Burns coal."; } }
        public override Color Color { get { return new Color(168, 66, 52); } }
        protected override double WorkSeconds { get { return 4; } }
        protected override string Why(MachineState state) { return state == MachineState.Working ? "smelting" : "needs " + Ore + " ore of one kind in a crate beside it"; }
        internal override string Guide(Device d)
        {
            return Ore + " copper, iron or gold ore make a bar" + (Upgrade(d) == 0 ? ". A Machine Upgrade sometimes gives one more." : ", and in " + ProcessWork.Percent(MoreBars[Upgrade(d)]) + " of cases one more.");
        }

        protected override bool Work(Device d, List<Crate> crates, ref bool full)
        {
            foreach (InventoryItemIDs[] s in Smelts)
                if (ProcessWork.Turn(d, crates, (int)s[1], Rng.NextDouble() < MoreBars[Upgrade(d)] ? 2 : 1, 2, (int)s[0], Ore, 0, 0, ref full)) return true;
            return false;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.FurnaceBody, MachineModels.FurnaceBodyFar),
            MachinePart.Of("accent", MachineModels.FurnaceAccent, MachineModels.FurnaceAccentFar, true),
            MachinePart.Of("lamp", MachineModels.FurnaceLamp, MachineModels.FurnaceLampFar, true, true),
            MachinePart.Of("fire", MachineModels.FurnaceFire, MachineModels.FurnaceFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.FurnaceAsh, MachineModels.FurnaceAshFar, false, false, false),
            MachinePart.Of("pot", MachineModels.FurnacePot, MachineModels.FurnacePotFar),
            MachinePart.Of("rim", MachineModels.FurnaceRim, MachineModels.FurnaceRimFar, true),
            MachinePart.Of("melt", MachineModels.FurnaceMelt, MachineModels.FurnaceMeltFar, false, true, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            // The pot rocks on its axle.
            if (part == "pot" || part == "rim" || part == "melt") return Matrix.CreateRotationX(0.16f * power * (float)Math.Sin(angle)) * Matrix.CreateTranslation(-0.12f, 1.36f, 0.10f);
            return Matrix.Identity;
        }
    }

    /// <summary>
    /// Lets ore grow in stone, with essence of the tiers. It is for essence that is left over:
    /// even Inferium on the best farmland makes hardly more this way than a field of the resource itself.
    /// </summary>
    sealed class OreInfuser : ProcessMachine
    {
        internal sealed class Infusion
        {
            public InventoryItemIDs Made;
            public string Name;
            public int Count, Tier, Stone;      // one essence of a tier index and this much stone

            public Infusion(string name, InventoryItemIDs made, int count, int tier, int stone) { Name = name; Made = made; Count = count; Tier = tier; Stone = stone; }
        }

        /// <summary>By mode, which is saved: never reorder.</summary>
        internal static readonly Infusion[] All =
        {
            new Infusion("coal", InventoryItemIDs.Coal, 1, 1, 4), new Infusion("copper ore", InventoryItemIDs.CopperOre, 1, 1, 4), new Infusion("iron ore", InventoryItemIDs.IronOre, 2, 2, 8),
            new Infusion("gold ore", InventoryItemIDs.GoldOre, 4, 3, 16), new Infusion("diamonds", InventoryItemIDs.Diamond, 2, 4, 32)
        };

        public override int Number { get { return 8; } }
        public override int ItemId { get { return ProcessWork.InfuserId; } }
        public override string Name { get { return "Ore Infuser"; } }
        public override string Description { get { return "Left click a metal wall. Makes ore from the stone and essence in a crate beside it. Burns coal."; } }
        public override Color Color { get { return new Color(214, 196, 158); } }
        protected override double WorkSeconds { get { return 5; } }
        protected override int Modes { get { return All.Length; } }
        protected override string ModeName(int mode) { return All[mode].Name; }
        protected override bool SetsMode(int id) { return id >= Farm.FirstTierEssenceId && id < Farm.FirstTierEssenceId + Farm.AllTiers; }
        protected override string Why(MachineState state) { return state == MachineState.Working ? "infusing" : "needs stone and essence in a crate beside it"; }
        internal override string Guide(Device d)
        {
            Infusion i = All[Mode(d)];
            return "1 " + Farm.TierNames[i.Tier] + " Essence and " + i.Stone + " stone make " + i.Count + " " + i.Name + ". An empty hand, or any essence of a tier, chooses the next ore.";
        }

        protected override bool Work(Device d, List<Crate> crates, ref bool full)
        {
            Infusion i = All[Mode(d)];
            return ProcessWork.Turn(d, crates, (int)i.Made, i.Count, i.Count, Farm.FirstTierEssenceId + i.Tier, 1, (int)InventoryItemIDs.RockBlock, i.Stone, ref full);
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.InfuserBody, MachineModels.InfuserBodyFar),
            MachinePart.Of("accent", MachineModels.InfuserAccent, MachineModels.InfuserAccentFar, true),
            MachinePart.Of("lamp", MachineModels.InfuserLamp, MachineModels.InfuserLampFar, true, true),
            MachinePart.Of("fire", MachineModels.InfuserFire, MachineModels.InfuserFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.InfuserAsh, MachineModels.InfuserAshFar, false, false, false),
            MachinePart.Of("stone", MachineModels.InfuserStone, MachineModels.InfuserStoneFar),
            MachinePart.Of("gem", MachineModels.InfuserGem, MachineModels.InfuserGemFar, true, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            if (part == "stone" || part == "gem") return Matrix.CreateRotationY(angle * 0.5f) * Matrix.CreateTranslation(0, 1.42f + 0.03f * power * (float)Math.Sin(angle), 0);
            return Matrix.Identity;
        }
    }

    /// <summary>
    /// Fills empty soul jars out of the essence of monster crops. A seed needs four jars, which is far more essence than the seed can give back.
    /// </summary>
    sealed class SoulExtractor : ProcessMachine
    {
        public const int Essence = 4;       // for one jar; a soul spawner and a dagger need far less

        public override int Number { get { return 9; } }
        public override int ItemId { get { return ProcessWork.ExtractorId; } }
        public override string Name { get { return "Soul Extractor"; } }
        public override string Description { get { return "Left click a metal wall. Fills empty Soul Jars with " + Essence + " essence of a monster crop, from a crate beside it. Burns coal."; } }
        public override Color Color { get { return new Color(150, 60, 120); } }
        protected override double WorkSeconds { get { return 8; } }
        protected override string Why(MachineState state) { return state == MachineState.Working ? "extracting" : "needs an empty Soul Jar and " + Essence + " monster essence in a crate beside it"; }
        internal override string Guide(Device d) { return Essence + " essence of a monster crop and an empty Soul Jar make a full jar of that monster."; }

        protected override bool Work(Device d, List<Crate> crates, ref bool full)
        {
            foreach (CropDef c in Farm.Crops)
                if (c.Soul != null && ProcessWork.Turn(d, crates, Souls.JarId(c.Soul.Value), 1, 1, c.EssenceId, Essence, Farm.EmptyJarId, 1, ref full)) return true;
            return false;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.ExtractorBody, MachineModels.ExtractorBodyFar),
            MachinePart.Of("accent", MachineModels.ExtractorAccent, MachineModels.ExtractorAccentFar, true),
            MachinePart.Of("lamp", MachineModels.ExtractorLamp, MachineModels.ExtractorLampFar, true, true),
            MachinePart.Of("fire", MachineModels.ExtractorFire, MachineModels.ExtractorFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.ExtractorAsh, MachineModels.ExtractorAshFar, false, false, false),
            MachinePart.Of("jars", MachineModels.ExtractorJars, MachineModels.ExtractorJarsFar, false, true),
            MachinePart.Of("soul", MachineModels.ExtractorSoul, MachineModels.ExtractorSoulFar, false, true),
            MachinePart.Of("wisps", MachineModels.ExtractorWisps, MachineModels.ExtractorWispsFar, false, true, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            float s = (float)Math.Sin(angle);
            if (part == "soul") return Matrix.CreateScale(1 - 0.06f * power * s, 1 + 0.10f * power * s, 1 - 0.06f * power * s) * Matrix.CreateTranslation(0, 1.42f + 0.02f * power * s, -0.06f);
            if (part == "wisps") return Matrix.CreateRotationY(angle * 1.3f) * Matrix.CreateTranslation(0, 1.42f, -0.06f);
            return Matrix.Identity;
        }
    }
}

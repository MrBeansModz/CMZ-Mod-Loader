using System.Collections.Generic;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Turns essence from the crates beside it into resources or into the next tier, at the price of the recipes.</summary>
    sealed class EssenceCrafter : Machine
    {
        const int Cost = 4;             // essence for one piece of work, as in FarmRecipes

        public override int Number { get { return 5; } }
        public override int ItemId { get { return Machines.CrafterId; } }
        public override string Name { get { return "Essence Crafter"; } }
        public override string Description { get { return "Left click a metal wall. Crafts the essence in a crate beside it. Burns coal."; } }
        public override Color Color { get { return new Color(122, 88, 168); } }
        protected override double WorkSeconds { get { return 3; } }
        protected override bool HasArea { get { return false; } }
        protected override bool MakesItems { get { return true; } }

        /// <summary>0 = every crop's essence into its resource; n = tier essence up to that tier index.</summary>
        protected override int Modes { get { return Farm.BasicTiers; } }
        protected override string ModeName(int mode) { return mode == 0 ? "resources" : "up to " + Farm.TierNames[mode]; }
        protected override bool SetsMode(int id)
        {
            return id >= Farm.FirstTierEssenceId && id < Farm.FirstTierEssenceId + Farm.TierNames.Length || id > Farm.FirstCropEssenceId && Farm.CropAt(id - Farm.FirstCropEssenceId) != null;
        }
        protected override string Why(MachineState state) { return state == MachineState.Working ? "crafting" : "needs " + Cost + " essence, or " + Crystals.EssenceNeeded + " and an infusion crystal, in a crate beside it"; }

        internal override string Guide(Device d) { return "Tier essence: " + Cost + " make 1 of the next tier. With an Infusion Crystal in the crate " + Crystals.EssenceNeeded + " are enough, for one charge each time. A Master Infusion Crystal is never used up."; }

        internal override MachineState Work(Device d, List<Crate> crates)
        {
            if (crates.Count == 0) return MachineState.NoInput;
            bool full = false;
            int mode = Mode(d);
            // The same price as the recipes with a crystal. The master crystal only has to be there.
            bool master = mode > 0 && Crates.Count(crates, Crystals.MasterId) > 0, charge = mode > 0 && !master && Crates.Count(crates, Crystals.CrystalId) > 0;
            int price = master || charge ? Crystals.EssenceNeeded : Cost;
            for (int t = 0; t < mode; t++)
                if (Craft(d, crates, Farm.FirstTierEssenceId + t, Farm.FirstTierEssenceId + t + 1, 1, price, ref full))
                {
                    if (charge) Crates.Take(crates, Crystals.CrystalId, 1);
                    return MachineState.Working;
                }
            if (mode == 0)
                foreach (CropDef c in Farm.Crops)
                    // Dragon Essence becomes dust: bloodstone is everywhere, and the essence would be lost to it unasked.
                    if (c.Index == Farm.DragonCrop ? Craft(d, crates, c.EssenceId, Farm.CognizantDustId, 1, Farm.DragonEssencePerDust, ref full)
                        : c.ResourceYield > 0 && Craft(d, crates, c.EssenceId, (int)c.Resource, c.ResourceYield, Cost, ref full)) return MachineState.Working;
            return full ? MachineState.Full : MachineState.NoInput;
        }

        static bool Craft(Device d, List<Crate> crates, int from, int to, int count, int cost, ref bool full)
        {
            if (Crates.Count(crates, from) < cost) return false;
            if (!HasRoom(d, new KeyValuePair<int, int>(to, count))) { full = true; return false; }
            Put(d, to, count);
            Crates.Take(crates, from, cost);
            return true;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.CrafterBody, MachineModels.CrafterBodyFar),
            MachinePart.Of("accent", MachineModels.CrafterAccent, MachineModels.CrafterAccentFar, true),
            MachinePart.Of("lamp", MachineModels.CrafterLamp, MachineModels.CrafterLampFar, true, true),
            MachinePart.Of("fire", MachineModels.CrafterFire, MachineModels.CrafterFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.CrafterAsh, MachineModels.CrafterAshFar, false, false, false),
            MachinePart.Of("ram", MachineModels.CrafterRam, MachineModels.CrafterRamFar),
            MachinePart.Of("crown", MachineModels.CrafterCrown, MachineModels.CrafterCrownFar, true),
            MachinePart.Of("gem", MachineModels.CrafterGem, MachineModels.CrafterGemFar, true, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            float s = (float)System.Math.Sin(angle), press = power * s * s;
            if (part == "ram" || part == "crown") return Matrix.CreateTranslation(0, 1.66f - 0.16f * press, 0);
            // The crystal stands on its lower end and gets pressed together.
            if (part == "gem") return Matrix.CreateTranslation(0, 0.15f, 0) * Matrix.CreateScale(1, 1 - 0.45f * press, 1) * Matrix.CreateRotationY(angle * 0.5f) * Matrix.CreateTranslation(0, 1.18f, 0);
            return Matrix.Identity;
        }
    }
}

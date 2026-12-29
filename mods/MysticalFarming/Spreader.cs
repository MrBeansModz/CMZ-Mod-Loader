using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Uses fertilizers on the crop around it that still needs the longest.</summary>
    sealed class Spreader : Machine
    {
        const int WastedFrom = 4;       // Mystical Fertilizer makes a crop ripe at once, so it is not used on one that is half grown

        public override int Number { get { return 3; } }
        public override int ItemId { get { return Machines.SpreaderId; } }
        public override string Name { get { return "Fertilizer Spreader"; } }
        public override string Description { get { return "Left click a metal wall. Fertilizes crops, also from a crate. Burns coal."; } }
        public override Color Color { get { return new Color(164, 100, 62); } }
        protected override double WorkSeconds { get { return 4; } }
        protected override bool Accepts(int id) { return IsFertilizer(id); }
        protected override string Why(MachineState state)
        {
            return state == MachineState.Working ? "spreading" : state == MachineState.NoInput ? "needs fertilizer" : "no crop needs it";
        }

        static readonly Predicate<int> IsFertilizer = delegate(int id) { return id == Farm.FertilizerId || id == Farm.FertilizedEssenceId; };
        static readonly Predicate<int> IsStrong = delegate(int id) { return id == Farm.FertilizerId; };
        static readonly Predicate<int> IsWeak = delegate(int id) { return id == Farm.FertilizedEssenceId; };

        internal override MachineState Work(Device d, List<Crate> crates)
        {
            bool strong = FindStock(d, crates, IsStrong) != 0, weak = FindStock(d, crates, IsWeak) != 0;
            if (!strong && !weak) return MachineState.NoInput;

            IntVector3 best = IntVector3.Zero, bestYoung = IntVector3.Zero;
            double longest = 0, longestYoung = 0;
            for (int i = Cells(d) - 1; i >= 0; i--)
            {
                IntVector3 soil = Cell(d, i);
                Crop crop = CropField.Get(soil);
                if (crop == null || crop.Ready || crop.Def.Crux != 0) continue;
                double left = crop.Def.GrowSeconds - crop.Age;
                if (left > longest) { longest = left; best = soil; }
                if (left > longestYoung && crop.Stage < WastedFrom) { longestYoung = left; bestYoung = soil; }
            }
            if (strong && longestYoung > 0 && CropField.TryFertilize(bestYoung, true)) TakeOne(d, crates, Farm.FertilizerId);
            else if (weak && longest > 0 && CropField.TryFertilize(best, false)) TakeOne(d, crates, Farm.FertilizedEssenceId);
            else return MachineState.Waiting;
            return MachineState.Working;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.SpreaderBody, MachineModels.SpreaderBodyFar),
            MachinePart.Of("accent", MachineModels.SpreaderAccent, MachineModels.SpreaderAccentFar, true),
            MachinePart.Of("lamp", MachineModels.SpreaderLamp, MachineModels.SpreaderLampFar, true, true),
            MachinePart.Of("fire", MachineModels.SpreaderFire, MachineModels.SpreaderFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.SpreaderAsh, MachineModels.SpreaderAshFar, false, false, false),
            MachinePart.Of("disc", MachineModels.SpreaderDisc, MachineModels.SpreaderDiscFar),
            MachinePart.Of("vanes", MachineModels.SpreaderVanes, MachineModels.SpreaderVanesFar, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            return part == "disc" || part == "vanes" ? Matrix.CreateRotationY(-angle * 3) * Matrix.CreateTranslation(0, 1.235f, 0) : Matrix.Identity;
        }
    }
}

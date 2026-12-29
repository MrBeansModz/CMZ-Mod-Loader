using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Plants seeds on free farmland and soil around it, from its own stock first and then from the crates beside it.</summary>
    sealed class Planter : Machine
    {
        public override int Number { get { return 2; } }
        public override int ItemId { get { return Machines.PlanterId; } }
        public override string Name { get { return "Planter"; } }
        public override string Description { get { return "Left click a metal wall. Plants seeds around it, also from a crate. Burns coal."; } }
        public override Color Color { get { return new Color(92, 150, 74); } }
        protected override double WorkSeconds { get { return 1.5; } }
        protected override bool Accepts(int id) { return IsSeed(id); }
        protected override int Modes { get { return 2; } }
        protected override string ModeName(int mode) { return mode == 0 ? "farmland and soil" : "farmland only"; }
        protected override string Why(MachineState state)
        {
            return state == MachineState.Working ? "planting" : state == MachineState.NoInput ? "needs seeds" : "no free soil";
        }

        static readonly Predicate<int> IsSeed = delegate(int id) { return Farm.CropAt(id - Farm.FirstSeedId) != null; };

        internal override MachineState Work(Device d, List<Crate> crates)
        {
            int id = FindStock(d, crates, IsSeed);
            if (id == 0) return MachineState.NoInput;
            // Seeds that need special farmland or a crux must not stop the others behind them.
            HashSet<int> tried = null;
            while (id != 0)
            {
                // Farmland first, because crops give more there.
                if (Plant(d, Farm.CropAt(id - Farm.FirstSeedId), true) || Mode(d) == 0 && Plant(d, Farm.CropAt(id - Farm.FirstSeedId), false))
                {
                    TakeOne(d, crates, id);
                    return MachineState.Working;
                }
                if (tried == null) tried = new HashSet<int>();
                tried.Add(id);
                id = FindStock(d, crates, delegate(int other) { return IsSeed(other) && !tried.Contains(other); });
            }
            return MachineState.Waiting;
        }

        static bool Plant(Device d, CropDef crop, bool farmland)
        {
            int cells = Cells(d);
            for (int i = 0; i < cells; i++)
            {
                IntVector3 soil = Cell(d, i);
                if (CropField.Get(soil) != null || farmland && CropField.FarmlandTier(soil) < 0) continue;
                if (CropField.TryPlant(soil, crop)) return true;
            }
            return false;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.PlanterBody, MachineModels.PlanterBodyFar),
            MachinePart.Of("accent", MachineModels.PlanterAccent, MachineModels.PlanterAccentFar, true),
            MachinePart.Of("lamp", MachineModels.PlanterLamp, MachineModels.PlanterLampFar, true, true),
            MachinePart.Of("fire", MachineModels.PlanterFire, MachineModels.PlanterFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.PlanterAsh, MachineModels.PlanterAshFar, false, false, false),
            MachinePart.Of("tubes", MachineModels.PlanterTubes, MachineModels.PlanterTubesFar),
            MachinePart.Of("tips", MachineModels.PlanterTips, MachineModels.PlanterTipsFar, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            if (part != "tubes" && part != "tips") return Matrix.Identity;
            float s = (float)Math.Sin(angle);
            return Matrix.CreateTranslation(0, 0.36f - 0.20f * power * s * s, 0);
        }
    }
}

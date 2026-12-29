using System;
using System.Collections.Generic;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Waters the crops around it all the time and needs no fuel. Where several sprinklers or watering cans reach, only the best one counts.</summary>
    sealed class Sprinkler : Machine
    {
        public override int Number { get { return 4; } }
        public override int ItemId { get { return Machines.SprinklerId; } }
        public override string Name { get { return "Sprinkler"; } }
        public override string Description { get { return "Left click a metal wall. Crops around it grow faster. Needs no fuel."; } }
        public override Color Color { get { return new Color(70, 128, 190); } }
        protected override double WorkSeconds { get { return 1; } }
        protected override bool UsesFuel { get { return false; } }
        protected override string Why(MachineState state) { return state == MachineState.Working ? "watering" : "no crop needs water"; }
        internal override MachineState Work(Device d, List<Crate> crates) { return MachineState.Waiting; }

        public override void Tick(Device d, double seconds)
        {
            double water = seconds * Machines.WaterSpeed[Upgrade(d)];
            bool any = false;
            for (int i = Cells(d) - 1; i >= 0; i--)
            {
                Crop crop = CropField.Get(Cell(d, i));
                if (crop == null || crop.Ready || crop.Stuck) continue;
                any = true;
                CropField.Moisten(crop, water);
            }
            Run r = RunOf(d);
            r.State = any ? MachineState.Working : MachineState.Waiting;
            if (any) r.LastWork = Devices.Time;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.SprinklerBody, MachineModels.SprinklerBodyFar),
            MachinePart.Of("accent", MachineModels.SprinklerAccent, MachineModels.SprinklerAccentFar, true),
            MachinePart.Of("lamp", MachineModels.SprinklerLamp, MachineModels.SprinklerLampFar, true, true),
            MachinePart.Of("fire", MachineModels.SprinklerFire, MachineModels.SprinklerFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.SprinklerAsh, MachineModels.SprinklerAshFar, false, false, false),
            MachinePart.Of("head", MachineModels.SprinklerHead, MachineModels.SprinklerHeadFar),
            MachinePart.Of("jets", MachineModels.SprinklerJets, MachineModels.SprinklerJetsFar, true),
            MachinePart.Of("water", MachineModels.SprinklerWater, MachineModels.SprinklerWaterFar, false, true, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            if (part != "head" && part != "jets" && part != "water") return Matrix.Identity;
            Matrix place = Matrix.CreateRotationY(angle) * Matrix.CreateTranslation(0, 1.52f, 0);
            // The drops fly out and start again.
            return part == "water" ? Matrix.CreateScale(0.92f + 0.12f * (float)(angle * 3 - Math.Floor(angle * 3))) * place : place;
        }
    }
}

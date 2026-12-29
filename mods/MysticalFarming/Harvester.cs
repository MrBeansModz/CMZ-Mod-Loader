using System.Collections.Generic;
using DNA;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Harvests ripe crops around it, one at a time. They give exactly what they give by hand.</summary>
    sealed class Harvester : Machine
    {
        public override int Number { get { return 1; } }
        public override int ItemId { get { return Machines.HarvesterId; } }
        public override string Name { get { return "Harvester"; } }
        public override string Description { get { return "Left click a metal wall. Harvests crops around it into a crate. Burns coal."; } }
        public override Color Color { get { return new Color(226, 170, 52); } }
        protected override double WorkSeconds { get { return 2; } }
        protected override bool MakesItems { get { return true; } }
        protected override string Why(MachineState state) { return state == MachineState.Working ? "harvesting" : state == MachineState.Off ? "right-click with an empty hand to switch it on" : "waits for ripe crops"; }
        protected override int Modes { get { return 2; } }
        protected override string ModeName(int mode) { return mode == 0 ? "on" : "off"; }
        internal override string Guide(Device d) { return "An empty hand takes out what is inside. When it holds nothing, the hand switches it off and on."; }

        internal override MachineState Work(Device d, List<DNA.CastleMinerZ.Inventory.Crate> crates)
        {
            if (Mode(d) == 1) return MachineState.Off;
            Run r = RunOf(d);
            bool full = false;
            int cells = Cells(d);
            for (int i = 0; i < cells; i++)
            {
                int index = (r.Cursor + i) % cells;
                IntVector3 soil = Cell(d, index);
                Crop crop = CropField.Get(soil);
                // Where the blocks are not loaded, the farmland would not count.
                if (crop == null || !crop.Ready || !CropField.IsLoaded(soil)) continue;
                if (!HasRoom(d, Gameplay.MostOf(crop, CropField.FarmlandTier(soil)))) { full = true; continue; }
                Dictionary<int, int> found = new Dictionary<int, int>();
                if (!Gameplay.TryReap(soil, found)) continue;
                foreach (KeyValuePair<int, int> kv in found) Put(d, kv.Key, kv.Value);
                r.Cursor = index;
                return MachineState.Working;
            }
            return full ? MachineState.Full : MachineState.Waiting;
        }

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.HarvesterBody, MachineModels.HarvesterBodyFar),
            MachinePart.Of("accent", MachineModels.HarvesterAccent, MachineModels.HarvesterAccentFar, true),
            MachinePart.Of("lamp", MachineModels.HarvesterLamp, MachineModels.HarvesterLampFar, true, true),
            MachinePart.Of("fire", MachineModels.HarvesterFire, MachineModels.HarvesterFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.HarvesterAsh, MachineModels.HarvesterAshFar, false, false, false),
            MachinePart.Of("reel", MachineModels.HarvesterReel, MachineModels.HarvesterReelFar),
            MachinePart.Of("blades", MachineModels.HarvesterBlades, MachineModels.HarvesterBladesFar, true)
        };
        internal override MachinePart[] Look { get { return Shapes; } }

        internal override Matrix Move(string part, float angle, float power)
        {
            return part == "reel" || part == "blades" ? Matrix.CreateRotationY(-angle * 2) * Matrix.CreateTranslation(0, 1.38f, 0) : Matrix.Identity;
        }
    }
}

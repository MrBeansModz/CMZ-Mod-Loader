using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Machines, altars, the vault and the like in the hand and on the ground: the same model that stands in the world, only small.</summary>
    static class HeldDevices
    {
        const float Size = 0.17f;           // of the longest side, about as large as the other items

        static readonly Dictionary<int, HeldShape> Made = new Dictionary<int, HeldShape>();

        /// <summary>Null for any other item.</summary>
        internal static HeldShape Of(int id)
        {
            if (id < Machines.HarvesterId || id > Enchanter.ItemId) return null;
            HeldShape shape;
            if (Made.TryGetValue(id, out shape)) return shape;
            Func<Color, List<VertexPositionColor>> build = Builder(id);
            if (build != null)
            {
                shape = HeldItems.Item(null, null);
                shape.Whole = delegate(Color color) { return Fit(build(color)); };
            }
            return Made[id] = shape;
        }

        static Func<Color, List<VertexPositionColor>> Builder(int id)
        {
            Machine machine = Array.Find(Machines.All, delegate(Machine m) { return m.ItemId == id; });
            if (machine != null) return delegate { return Parts(machine); };
            if (id >= Blocks.FirstLampId && id < Blocks.FirstLampId + Farm.AllTiers) return delegate(Color color)
            {
                List<VertexPositionColor> all = Join(BlockModels.ClusterStand);
                Add(all, BlockModels.Cluster.Tinted(color), Matrix.Identity);
                return all;
            };
            switch (id)
            {
                case SoulGear.SpawnerId: return delegate { return Join(SpawnerModels.SpawnerCage); };
                case SoulGear.WardId: return delegate { return Join(SpawnerModels.Ward); };
                case Altar.PedestalId: return delegate { return Join(AltarModels.Pedestal, AltarModels.PedestalGlow); };
                case Altar.AltarId: return delegate { return Join(AltarModels.Altar, AltarModels.AltarGlow); };
                case Altar.AwakeningId: return delegate { return Join(AltarModels.Awakening, AltarModels.AwakeningGlow); };
                case Altar.VesselId: return delegate { return Join(AltarModels.Vessel, AltarModels.VesselGlow); };
                case Blocks.VaultId: return delegate { return Join(BlockModels.Vault, BlockModels.VaultGlow); };
                case Blocks.CoreId: return delegate { return Join(BlockModels.Core, BlockModels.CoreRunes); };
                case Enchanter.ItemId: return delegate { return Join(EnchantModels.Enchanter, EnchantModels.EnchanterGlow); };
                default: return null;
            }
        }

        /// <summary>As on its icon, but standing still.</summary>
        static List<VertexPositionColor> Parts(Machine machine)
        {
            List<VertexPositionColor> all = new List<VertexPositionColor>();
            foreach (MachinePart part in machine.Look)
                if (part.When != true && part.Name != "water") Add(all, part.Near.Tinted(part.Tinted ? MachineIcons.NoTier : Color.White), machine.Move(part.Name, 0, 0));
            return all;
        }

        static List<VertexPositionColor> Join(params Mesh[] meshes)
        {
            List<VertexPositionColor> all = new List<VertexPositionColor>();
            foreach (Mesh m in meshes) Add(all, m.Corners, Matrix.Identity);
            return all;
        }

        static void Add(List<VertexPositionColor> to, VertexPositionColorTexture[] from, Matrix place)
        {
            foreach (VertexPositionColorTexture v in from) to.Add(new VertexPositionColor(Vector3.Transform(v.Position, place), v.Color));
        }

        /// <summary>Stands on the origin, as large as an item.</summary>
        static VertexPositionColor[] Fit(List<VertexPositionColor> all)
        {
            Vector3 min = new Vector3(float.MaxValue), max = -min;
            foreach (VertexPositionColor v in all) { min = Vector3.Min(min, v.Position); max = Vector3.Max(max, v.Position); }
            Vector3 side = max - min, foot = new Vector3((min.X + max.X) / 2, min.Y, (min.Z + max.Z) / 2);
            float scale = Size / Math.Max(side.X, Math.Max(side.Y, side.Z));
            return all.ConvertAll(delegate(VertexPositionColor v) { return new VertexPositionColor((v.Position - foot) * scale, v.Color); }).ToArray();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>No explosion and no dragon breaks a block around it. They still hurt, and everybody can still dig.</summary>
    public sealed class WitherproofCore : DeviceKind
    {
        public const int Protects = 8;        // blocks to each side: 17x17x17
        const double EdgeSeconds = 20;

        public override int Number { get { return 44; } }
        public override int ItemId { get { return Blocks.CoreId; } }
        public override string Name { get { return "Witherproof Core"; } }
        public override int DataSize { get { return 0; } }
        public override bool CanSitOn(BlockTypeEnum block) { return SoulGear.CanSitOn(block); }
        public override float Reach { get { return Protects * 1.8f; } }
        public override float Above { get { return 0.9f; } }

        static bool ShowsEdge(Device d) { return d.Memo != null && Devices.Time - (double)d.Memo < EdgeSeconds; }

        public override void Placed(InGameHUD hud, Device d) { d.Memo = Devices.Time; }

        public override string Text(Device d)
        {
            return Name + ": explosions and dragons break nothing within " + Protects + " blocks (right-click: " + (ShowsEdge(d) ? "hide" : "show") + " the edge)";
        }

        public override string Help
        {
            get
            {
                int side = Protects * 2 + 1;
                return "Explosions and dragons break no block within " + Protects + " blocks of it: " + side + "x" + side + "x" + side + ". They still hurt you, monsters still dig, and TNT that goes off is gone. Dig it up to take it away.";
            }
        }

        public override bool RightClick(InGameHUD hud, Device d)
        {
            if (SoulGear.Held(hud) != (int)InventoryItemIDs.BareHands) return false;
            d.Memo = ShowsEdge(d) ? null : (object)Devices.Time;
            Gameplay.Play("Click");
            return true;
        }

        // ---- looks ----

        static readonly Color Violet = new Color(176, 96, 255);
        static readonly GearShape Stand = new GearShape("core", BlockModels.Core, BlockModels.CoreFar, null, false), Runes = new GearShape("core runes", BlockModels.CoreRunes, null, Violet, true),
            Star = new GearShape("core star", BlockModels.CoreStar, BlockModels.CoreStar, new Color(226, 180, 255), true), Shields = new GearShape("core shields", BlockModels.CoreShields, null, null, false);
        static readonly DevicePart Edge = new DevicePart { Key = "blocks/core edge", Build = delegate { return EdgeShape(); }, Glows = true, Adds = true };

        /// <summary>The twelve edges of what it protects, just inside of it, so that they do not flicker in a wall.</summary>
        static VertexPositionColorTexture[] EdgeShape()
        {
            Solid s = new Solid();
            float r = Protects + 0.47f, w = 0.05f;
            foreach (float a in new[] { -r, r })
                foreach (float b in new[] { -r, r })
                {
                    s.Box(new Vector3(a - w, b + 0.5f - w, -r), new Vector3(a + w, b + 0.5f + w, r), Violet);
                    s.Box(new Vector3(-r, b + 0.5f - w, a - w), new Vector3(r, b + 0.5f + w, a + w), Violet);
                    s.Box(new Vector3(a - w, -r + 0.5f, b - w), new Vector3(a + w, r + 0.5f, b + w), Violet);
                }
            return s.Done();
        }

        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            double t = time + (d.At.X * 7 + d.At.Z * 13 & 63) * 0.37;
            Matrix up = Matrix.CreateTranslation(0, 1.74f + 0.03f * (float)Math.Sin(t * 1.3), 0);
            yield return Stand.At(Matrix.Identity);
            yield return Runes.At(Matrix.Identity);
            yield return Star.At(SoulSpawner.Turn(t, 0.7) * up);
            yield return Shields.At(SoulSpawner.Turn(t, -0.5) * up);
            if (!ShowsEdge(d)) yield break;
            Edge.Texture = SoulGear.Light;
            Edge.Tint = new Vector3(0.6f + 0.3f * (float)Math.Sin(time * 4));
            yield return Edge;
        }
    }

    /// <summary>
    /// Keeps blocks near a core out of the lists of what an explosion or a dragon breaks. That happens where the game chooses the blocks,
    /// because it empties crates and throws out torches and doors right there. Which cores are near is looked up once for each explosion.
    /// Lasers break single blocks in the same code: those are a way to dig, and stay as they are, like the digging of monsters.
    /// </summary>
    static class Witherproof
    {
        const int Widest = 3;           // blocks that an explosion or a fireball of the game reaches to each side
        static readonly List<IntVector3> Near = new List<IntVector3>();
        static IntVector3 _middle;

        /// <summary>Is this block kept whole? Only right for blocks around the explosion that Look was last called for.</summary>
        internal static bool Keeps(IntVector3 at)
        {
            for (int i = 0; i < Near.Count; i++) if (Within(Near[i], at, WitherproofCore.Protects)) return true;
            return false;
        }

        static bool Within(IntVector3 a, IntVector3 b, int reach) { return Math.Abs(a.X - b.X) <= reach && Math.Abs(a.Y - b.Y) <= reach && Math.Abs(a.Z - b.Z) <= reach; }

        internal static void Look(IntVector3 middle)
        {
            Near.Clear();
            _middle = middle;
            if (!Devices.Active) return;
            foreach (Device d in Devices.All)
                if (d.Kind == Blocks.Core && d.BadChecks == 0 && Within(d.At, middle, WitherproofCore.Protects + Widest)) Near.Add(d.At);
        }

        static bool IsBlast(ExplosiveTypes type) { return type != ExplosiveTypes.Laser && type != ExplosiveTypes.Harvest; }

        [HarmonyPatch(typeof(Explosive), "ProcessOneExplosion")]
        static class ExplosionPatch
        {
            static void Prefix(Queue<Explosive> tntToExplode)
            {
                Near.Clear();
                if (Devices.Active) Farm.Guard("Witherproof Core", delegate { if (tntToExplode.Count > 0 && IsBlast(tntToExplode.Peek().ExplosiveType)) Look(tntToExplode.Peek().Position); });
            }
        }

        /// <summary>The game asks this last for each block that an explosion could break. Offset is counted from its middle.</summary>
        [HarmonyPatch(typeof(Explosive), "BlockWithinLevelBlastRange")]
        static class RangePatch
        {
            // Kept, because it may run thousands of times at once.
            static readonly Action Ask = delegate { _kept = Keeps(_asked); };
            static IntVector3 _asked;
            static bool _kept;

            static void Postfix(IntVector3 offset, ref bool __result)
            {
                if (!__result || Near.Count == 0) return;
                _asked = new IntVector3(_middle.X + offset.X, _middle.Y + offset.Y, _middle.Z + offset.Z);
                _kept = false;
                Farm.Guard("Witherproof Core", Ask);
                if (_kept) __result = false;
            }
        }

        /// <summary>The fireballs of dragons. The game has no method there that knows the block, so its question whether a block is the upper half of
        /// a door, which it leaves alone, is also answered with yes for blocks near a core.</summary>
        [HarmonyPatch(typeof(EnemyManager), "DetonateFireball")]
        static class FireballPatch
        {
            static void Prefix(Vector3 position)
            {
                Near.Clear();
                if (Devices.Active) Farm.Guard("Witherproof Core", delegate { Look(IntVector3.FromVector3(position)); });
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                List<CodeInstruction> all = new List<CodeInstruction>(code);
                Farm.Guard("Witherproof Core against dragons", delegate { Change(all); });
                return all;
            }

            static void Change(List<CodeInstruction> all)
            {
                MethodInfo local = AccessTools.Method(typeof(BlockTerrain), "GetLocalIndex", new[] { typeof(IntVector3) }), upper = AccessTools.Method(typeof(BlockType), "IsUpperDoor", new[] { typeof(BlockTypeEnum) });
                int place = all.FindIndex(delegate(CodeInstruction c) { return c.Calls(local); }) - 1;
                List<int> asks = new List<int>();
                for (int i = 0; i < all.Count; i++) if (all[i].Calls(upper)) asks.Add(i);
                if (place < 0 || !all[place].IsLdloc() || asks.Count != 1 || asks[0] < place) throw new MissingMethodException("This game version breaks blocks in another way.");
                all.InsertRange(asks[0] + 1, new[] { new CodeInstruction(all[place].opcode, all[place].operand), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FireballPatch), "OrKeeps")) });
            }

            static bool OrKeeps(bool isUpperDoor, IntVector3 at) { return isUpperDoor || Near.Count > 0 && Keeps(at); }
        }
    }
}

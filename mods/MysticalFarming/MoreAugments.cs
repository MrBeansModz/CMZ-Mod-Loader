using System;
using System.Runtime.CompilerServices;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.CastleMinerZ.Utils.Trace;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>What the newer augments do, and what a full set of awakened armor does. The table of all augments is in Augments.</summary>
    public static class MoreAugments
    {
        public static readonly float[] ShieldSize = { 0, 0.10f, 0.15f, 0.20f, 0.30f, 0.40f }, StaminaSaved = { 0, 0.25f, 0.45f, 0.60f },
            SwimBonus = { 0, 0.4f, 0.8f, 1.2f }, MagnetReach = { 0, 4, 6, 8 };
        internal const float SetSpeed = 0.10f, SetHealing = 0.03f;      // healing: health in a second
        const float ShieldWait = 6, ShieldFillSeconds = 2, MagnetSpeed = 9;

        /// <summary>Runs once per frame, after the game has counted down the air and healed the player.</summary>
        internal static void Update(InGameHUD hud, float seconds)
        {
            Player player = hud.LocalPlayer;
            if (player == null) return;
            int absorption = Augments.Level(AugmentKind.Absorption);
            if (player != _shielded || player.Dead) { _shielded = player; Shield.Empty(); }
            else Shield.Update(ShieldSize[absorption], seconds);
            if (player.Dead || !Armor.Active) return;

            // One frame uses far less than all of the air, so it never runs out, whoever counts it down.
            if (Augments.Has(AugmentKind.WaterBreathing)) hud.PlayerOxygen = Math.Max(hud.PlayerOxygen, InGameHUD.MaxOxygen);
            if (hud.PlayerHealth > 0 && hud.PlayerHealth < 1 && Armor.FullSet) hud.PlayerHealth = Math.Min(1, hud.PlayerHealth + SetHealing * seconds);
            int magnet = Augments.Level(AugmentKind.Magnet);
            if (magnet > 0) Attract(hud, MagnetReach[magnet]);
        }

        // ---- absorption ----

        /// <summary>Health of its own that is used up first. It starts empty, so changing augments does not refill it.</summary>
        internal sealed class ShieldState
        {
            public float Left, Size;
            float _wait = ShieldWait;

            public void Empty() { Left = 0; Size = 0; _wait = ShieldWait; }

            public void Update(float size, float seconds)
            {
                if (size <= 0) { Empty(); return; }
                Size = size;
                Left = Math.Min(Left, size);
                if (_wait > 0) _wait -= seconds;
                else Left = Math.Min(size, Left + size * seconds / ShieldFillSeconds);
            }

            /// <summary>Returns the damage that is left for the player.</summary>
            public float Take(float damage)
            {
                if (damage <= 0 || Size <= 0) return damage;
                _wait = ShieldWait;
                float taken = Math.Min(Left, damage);
                Left -= taken;
                return damage - taken;
            }
        }

        internal static readonly ShieldState Shield = new ShieldState();
        static Player _shielded;

        internal static void Forget() { _shielded = null; }

        /// <summary>After armor and the other augments. A hit that the shield takes completely still goes on with no damage, for its sound and its mark.</summary>
        [HarmonyPatch(typeof(InGameHUD), "ApplyDamage")]
        [HarmonyPriority(Priority.Last)]
        static class ShieldPatch
        {
            static void Prefix(InGameHUD __instance, ref float damageAmount)
            {
                if (!Armor.Active || Shield.Size <= 0) return;
                float left = damageAmount;
                Farm.Guard("Absorption", delegate { if (!__instance.LocalPlayer.Dead) left = Shield.Take(left); });
                damageAmount = left;
            }
        }

        // ---- stamina ----

        /// <summary>Multiplies, so it works together with other mods that make stamina cheaper.</summary>
        [HarmonyPatch(typeof(InGameHUD), "UseStamina")]
        static class StaminaPatch
        {
            static void Prefix(ref float amount)
            {
                if (amount <= 0 || !Armor.Active) return;
                float less = 1;
                Farm.Guard("Endurance", delegate { less = 1 - StaminaSaved[Augments.Level(AugmentKind.Endurance)]; });
                amount *= less;
            }
        }

        // ---- step assist ----

        /// <summary>
        /// The game can walk up blocks itself, if Auto Climb is on in its settings: it lifts the player 5 blocks a second.
        /// That is too slow for sprinting, where stairs stop the player. This uses the same code, with all of its checks
        /// for walls and ceilings, whatever the setting is, and lifts faster the faster the player runs.
        /// </summary>
        internal static class Steps
        {
            const float GameLift = 5, LiftPerSpeed = 1.5f;
            static readonly AABBTraceProbe Above = new AABBTraceProbe();

            /// <summary>Lifts the player further after the game's own step, up to the top of the block and never into anything above.</summary>
            internal static void Lift(Player player, float speed, float seconds)
            {
                AABBTraceProbe probe = player.MovementProbe;
                float more = (speed * LiftPerSpeed - GameLift) * seconds;
                if (more <= 0 || !probe.FoundSlopedBlock || probe._collides) return;
                BlockTerrain terrain = BlockTerrain.Instance;
                IntVector3 block = probe.SlopedBlock;
                if (Solid(terrain, block.X, block.Y + 1, block.Z) || Solid(terrain, block.X, block.Y + 2, block.Z)) return;
                Vector3 from = player.LocalPosition, to = from;
                to.Y = Math.Min(from.Y + more, block.Y + 1.001f);
                if (to.Y <= from.Y) return;
                // What the player already touches, the block of the step, does not count.
                Above.Init(from, to, player.PlayerAABB);
                Above.SkipEmbedded = true;
                terrain.Trace(Above);
                if (!Above._collides) player.LocalPosition = to;
            }

            static bool Solid(BlockTerrain terrain, int x, int y, int z) { return BlockType.GetType(terrain.GetBlockWithChanges(new IntVector3(x, y, z))).BlockPlayer; }
        }

        [HarmonyPatch(typeof(Player), "ResolveCollsion")]
        static class StepPatch
        {
            internal struct Before
            {
                public bool On, Setting;
                public float Speed;
            }

            static void Prefix(Player __instance, Entity e, out Before __state)
            {
                Before b = new Before();
                __state = b;
                if (!Armor.Active || e != BlockTerrain.Instance) return;
                Farm.Guard("Step assist", delegate
                {
                    if (!Augments.IsMe(__instance) || __instance.FlyMode || __instance.Dead || !Augments.Has(AugmentKind.StepAssist)) return;
                    CastleMinerZPlayerStats stats = CastleMinerZGame.Instance.PlayerStats;
                    Vector3 v = __instance.PlayerPhysics.WorldVelocity;
                    b.Speed = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z);
                    b.Setting = stats.AutoClimb;
                    b.On = true;
                    stats.AutoClimb = true;
                });
                __state = b;
            }

            static void Finalizer(Player __instance, GameTime dt, Before __state)
            {
                if (!__state.On) return;
                CastleMinerZGame.Instance.PlayerStats.AutoClimb = __state.Setting;
                Farm.Guard("Step assist", delegate { Steps.Lift(__instance, __state.Speed, (float)dt.ElapsedGameTime.TotalSeconds); });
            }
        }

        // ---- magnet ----

        /// <summary>What a player dropped, also on dying or because the bag was full. Entries go away with the items.</summary>
        static readonly ConditionalWeakTable<PickupEntity, object> Dropped = new ConditionalWeakTable<PickupEntity, object>();

        /// <summary>Only sets the way items fly. Walls stop them, and the game itself picks them up once they are within 2 blocks.</summary>
        static void Attract(InGameHUD hud, float reach)
        {
            PickupManager manager = PickupManager.Instance;
            if (manager == null) return;
            Vector3 to = hud.LocalPlayer.LocalPosition + Vector3.Up;
            for (int i = 0; i < manager.Pickups.Count; i++)
            {
                PickupEntity item = manager.Pickups[i];
                if (!Pulls(item.LocalPosition, to, reach) || IsDropped(item) || !hud.PlayerInventory.CanAdd(item.Item)) continue;
                Vector3 old = item.PlayerPhysics.WorldVelocity, way = Vector3.Normalize(to - item.LocalPosition) * MagnetSpeed;
                // A block took the speed away since the last frame, so it tries to get over it.
                if (old.X * old.X + old.Z * old.Z < (way.X * way.X + way.Z * way.Z) / 4) way.Y = Math.Max(way.Y, MagnetSpeed / 2);
                item.PlayerPhysics.WorldVelocity = way;
            }
        }

        internal static bool Pulls(Vector3 item, Vector3 to, float reach)
        {
            float far = Vector3.DistanceSquared(item, to);
            return far <= reach * reach && far > 1;
        }

        static bool IsDropped(PickupEntity item)
        {
            object mark;
            return Dropped.TryGetValue(item, out mark);
        }

        [HarmonyPatch(typeof(PickupEntity), MethodType.Constructor, new Type[] { typeof(InventoryItem), typeof(int), typeof(int), typeof(bool), typeof(Vector3) })]
        static class DroppedPatch
        {
            static void Postfix(PickupEntity __instance, bool dropped)
            {
                if (dropped) Farm.Guard("Magnet", delegate { Dropped.Add(__instance, Dropped); });
            }
        }
    }
}

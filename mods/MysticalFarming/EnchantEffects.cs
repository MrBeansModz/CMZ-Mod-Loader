using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>
    /// What the enchantments do. None of them multiplies its own result or that of a recipe: the extra things come from ore, grass, leaves
    /// and monsters, which cannot be put back, or are a share of a harvest that took its time to grow.
    /// </summary>
    static class EnchantEffects
    {
        static readonly Random Rng = new Random();

        static bool Chance(double chance) { return chance > 0 && Rng.NextDouble() < chance; }

        /// <summary>On leaving a world.</summary>
        internal static void Forget()
        {
            Pushed.Clear();
            _moreDust = 0;
        }

        // ---- hits ----

        const double CriticalDamage = 2;

        /// <summary>One hit on one monster while the game works it out.</summary>
        internal sealed class Blow
        {
            public InventoryItem.InventoryItemClass Item;
            public float Damage;            // what the item class says, to be put back
            public EnchantGear Gear;
        }

        static bool _swing;                 // a melee swing that has not hit yet: the sweep around it heals no more

        /// <summary>The item class holds the damage, so for a critical hit it is changed for as long as the hit lasts.</summary>
        internal static Blow Before(InventoryItem.InventoryItemClass item, byte shooter, bool alive)
        {
            EnchantGear gear = alive && Enchanting.Active ? Enchanting.GearOf((int)item.ID) : EnchantGear.None;
            if (gear == EnchantGear.None || !CastleMinerZGame.Instance.IsLocalPlayerId(shooter)) return null;
            Blow b = new Blow { Item = item, Damage = item.EnemyDamage, Gear = gear };
            if (Chance(Enchanting.CriticalChance[Enchanting.Level(gear, EnchantKind.Critical)])) item.EnemyDamage = (float)(b.Damage * CriticalDamage);
            return b;
        }

        internal static void PutBack(Blow b) { if (b != null) b.Item.EnemyDamage = b.Damage; }

        internal static void After(Blow b, BaseZombie monster, Vector3 way)
        {
            if (_swing)
            {
                _swing = false;
                Heal(InGameHUD.Instance, Enchanting.Healing[Enchanting.Level(b.Gear, EnchantKind.LifeSteal)]);
            }
            int push = Enchanting.Level(b.Gear, EnchantKind.Knockback);
            if (push > 0 && monster != null && monster.Health > 0) Push(monster, way, Enchanting.PushBlocks[push], Environment.TickCount);
        }

        static void Heal(InGameHUD hud, float share)
        {
            if (share <= 0 || hud == null || hud.LocalPlayer == null || hud.LocalPlayer.Dead || hud.LocalPlayer.FinalSaveRegistered) return;
            if (hud.PlayerHealth > 0 && hud.PlayerHealth < 1) hud.PlayerHealth = Math.Min(1, hud.PlayerHealth + share);
        }

        [HarmonyPatch(typeof(InGameHUD), "Melee")]
        static class SwingPatch
        {
            static void Prefix() { _swing = true; }
            static void Finalizer() { _swing = false; }
        }

        [HarmonyPatch(typeof(BaseZombie), "TakeDamage", new Type[] { typeof(Vector3), typeof(Vector3), typeof(InventoryItem.InventoryItemClass), typeof(byte) })]
        static class MonsterPatch
        {
            static void Prefix(BaseZombie __instance, InventoryItem.InventoryItemClass itemClass, byte shooterID, out Blow __state)
            {
                Blow b = null;
                Farm.Guard("Enchanted hit", delegate { b = Before(itemClass, shooterID, __instance.Health > 0); });
                __state = b;
            }

            /// <summary>First, because a rifle shot leaps on in another postfix, with the damage that it finds then.</summary>
            [HarmonyPriority(Priority.First)]
            static void Postfix(BaseZombie __instance, Vector3 damageDirection, Blow __state)
            {
                if (__state == null) return;
                PutBack(__state);
                Farm.Guard("Enchanted hit", delegate { After(__state, __instance, damageDirection); });
            }

            static void Finalizer(Blow __state) { PutBack(__state); }
        }

        [HarmonyPatch(typeof(DragonClientEntity), "TakeDamage")]
        static class DragonHitPatch
        {
            static void Prefix(DragonClientEntity __instance, InventoryItem.InventoryItemClass itemClass, byte shooterID, out Blow __state)
            {
                Blow b = null;
                Farm.Guard("Enchanted hit", delegate { b = Before(itemClass, shooterID, !__instance.Dead); });
                __state = b;
            }

            static void Postfix(Blow __state)
            {
                if (__state != null) Farm.Guard("Enchanted hit", delegate { After(__state, null, Vector3.Zero); });
            }

            static void Finalizer(Blow __state) { PutBack(__state); }
        }

        // ---- knockback ----

        const float PushSeconds = 0.3f;
        const int PushAgain = 1000;         // milliseconds, or an automatic gun would hold everything off for ever

        internal sealed class Shove
        {
            public Vector3 Way;             // blocks a second at the start; it gets slower steadily
            public float Left = PushSeconds;
            public int Since;
        }

        internal static readonly Dictionary<BaseZombie, Shove> Pushed = new Dictionary<BaseZombie, Shove>();

        internal static void Push(BaseZombie monster, Vector3 way, float blocks, int now)
        {
            way.Y = 0;
            Shove last;
            if (way.LengthSquared() < 1e-4f || Pushed.TryGetValue(monster, out last) && unchecked(now - last.Since) < PushAgain) return;
            // Monsters that are gone are forgotten here.
            List<BaseZombie> old = new List<BaseZombie>();
            foreach (KeyValuePair<BaseZombie, Shove> kv in Pushed) if (unchecked(now - kv.Value.Since) >= PushAgain) old.Add(kv.Key);
            foreach (BaseZombie z in old) Pushed.Remove(z);
            Pushed[monster] = new Shove { Way = Vector3.Normalize(way) * (2 * blocks / PushSeconds), Since = now };
        }

        /// <summary>The speed to add in this frame. All frames together move it as many blocks as it says.</summary>
        internal static Vector3 PushNow(BaseZombie monster, float seconds)
        {
            Shove s;
            if (seconds <= 0 || !Pushed.TryGetValue(monster, out s) || s.Left <= 0) return Vector3.Zero;
            float used = Math.Min(seconds, s.Left), middle = (s.Left - used / 2) / PushSeconds;
            s.Left -= used;
            return s.Way * (middle * used / seconds);
        }

        /// <summary>The game moves a monster here by its speed, up to the first wall. The push is only in that speed for this one step.</summary>
        [HarmonyPatch(typeof(BaseZombie), "ResolveCollsion")]
        static class PushPatch
        {
            static void Prefix(BaseZombie __instance, Entity e, GameTime dt, out Vector3? __state)
            {
                __state = null;
                if (Pushed.Count > 0 && e == BlockTerrain.Instance) __state = Start(__instance, (float)dt.ElapsedGameTime.TotalSeconds);
            }

            static Vector3? Start(BaseZombie monster, float seconds)
            {
                Vector3? own = null;
                Farm.Guard("Knockback", delegate
                {
                    Vector3 push = PushNow(monster, seconds);
                    if (push == Vector3.Zero) return;
                    own = monster.PlayerPhysics.WorldVelocity;
                    monster.PlayerPhysics.WorldVelocity = own.Value + push;
                });
                return own;
            }

            static void Postfix(BaseZombie __instance, Vector3? __state)
            {
                if (__state != null) __instance.PlayerPhysics.WorldVelocity = new Vector3(__state.Value.X, __instance.PlayerPhysics.WorldVelocity.Y, __state.Value.Z);
            }
        }

        // ---- kills ----

        static EnchantGear _killer;         // while the game handles a kill of the player

        /// <summary>The monster drops its things a second time. Souls are not things.</summary>
        internal static bool Repeating;

        [HarmonyPatch(typeof(EnemyManager), "HandleKillEnemyMessage")]
        static class KillerPatch
        {
            static void Prefix(KillEnemyMessage msg) { _killer = Enchanting.Active ? Enchanting.GearOf((int)msg.WeaponID) : EnchantGear.None; }
            static void Finalizer() { _killer = EnchantGear.None; }
        }

        [HarmonyPatch(typeof(BaseZombie), "CreatePickup")]
        static class LootingPatch
        {
            static void Postfix(BaseZombie __instance)
            {
                if (_killer == EnchantGear.None || Repeating) return;
                Farm.Guard("Looting", delegate
                {
                    if (!Chance(Enchanting.LootingChance[Enchanting.Level(_killer, EnchantKind.Looting)])) return;
                    Repeating = true;
                    try { __instance.CreatePickup(); }
                    finally { Repeating = false; }
                });
            }
        }

        static int _moreDust;               // for the dragon that is falling now

        /// <summary>The Cognizant Dust that the weapon adds, once.</summary>
        internal static int TakeMoreDust()
        {
            int dust = _moreDust;
            _moreDust = 0;
            return dust;
        }

        internal static void DragonKilledWith(int weapon) { _moreDust = Enchanting.MoreDust[Enchanting.Level(Enchanting.GearOf(weapon), EnchantKind.Enlightenment)]; }

        [HarmonyPatch(typeof(EnemyManager), "HandleKillDragonMessage")]
        static class DragonKillPatch
        {
            static void Prefix(KillDragonMessage msg, DragonClientEntity ____dragonClient)
            {
                if (____dragonClient != null && !____dragonClient.Dead) Farm.Guard("Enlightenment", delegate { DragonKilledWith((int)msg.WeaponID); });
            }
        }

        // ---- digging ----

        static bool IsOre(BlockTypeEnum type)
        {
            return type == BlockTypeEnum.CoalOre || type == BlockTypeEnum.CopperOre || type == BlockTypeEnum.IronOre || type == BlockTypeEnum.GoldOre || type == BlockTypeEnum.DiamondOre;
        }

        /// <summary>What a block hides besides what it gives anyway: an item ID, or 0. Only blocks that nobody can place count.</summary>
        internal static int Hidden(EnchantGear gear, BlockTypeEnum type)
        {
            if (IsOre(type)) return Chance(Enchanting.ShardChance[Enchanting.Level(gear, EnchantKind.Prospecting)]) ? Farm.ShardId : 0;
            if (type != BlockTypeEnum.Grass && type != BlockTypeEnum.Leaves) return 0;
            double chance = Enchanting.SeedChance[Enchanting.Level(gear, EnchantKind.Gleaning)];
            if (!Chance(type == BlockTypeEnum.Leaves ? chance / 3 : chance)) return 0;
            CropDef[] simple = Array.FindAll(Farm.Crops, delegate(CropDef c) { return c.Tier == 1; });
            return simple[Rng.Next(simple.Length)].SeedId;
        }

        /// <summary>Called once for every block the local player digs up.</summary>
        [HarmonyPatch(typeof(CastleMinerZPlayerStats), "DugBlock")]
        static class DugPatch
        {
            static void Postfix(BlockTypeEnum type)
            {
                if (!Enchanting.Active) return;
                Farm.Guard("Enchanted digging", delegate
                {
                    InGameHUD hud = InGameHUD.Instance;
                    int found = Hidden(Enchanting.GearOf(hud.ActiveInventoryItem), type);
                    if (found != 0) Gameplay.DropAt(Gameplay.Make(found, 1), IntVector3.ToVector3(hud.ConstructionProbe._worldIndex));
                });
            }
        }

        internal static InventoryItemIDs BarOf(InventoryItemIDs ore)
        {
            return ore == InventoryItemIDs.CopperOre ? InventoryItemIDs.Copper : ore == InventoryItemIDs.IronOre ? InventoryItemIDs.Iron : ore == InventoryItemIDs.GoldOre ? InventoryItemIDs.Gold : ore;
        }

        /// <summary>What comes out of an ore block, also the second one that Luck finds.</summary>
        internal static InventoryItem Smelt(EnchantGear gear, InventoryItem dug)
        {
            InventoryItemIDs bar = BarOf(dug.ItemClass.ID);
            if (bar == dug.ItemClass.ID || !Chance(Enchanting.SmeltingChance[Enchanting.Level(gear, EnchantKind.Smelting)])) return dug;
            return InventoryItem.CreateItem(bar, dug.StackCount);
        }

        /// <summary>Our tools ask a pickaxe of the game what they get (see CustomItemClass.DigsLike). In the hand is the tool itself.</summary>
        [HarmonyPatch(typeof(PickInventoryItem), "CreatesWhenDug")]
        static class SmeltingPatch
        {
            static void Postfix(ref InventoryItem __result)
            {
                if (__result == null || !Enchanting.Active) return;
                InventoryItem made = __result;
                Farm.Guard("Smelting Touch", delegate { made = Smelt(Enchanting.GearOf(InGameHUD.Instance.ActiveInventoryItem), made); });
                __result = made;
            }
        }

        // ---- harvesting ----

        /// <summary>For what a scythe has cut: each essence may be two. Seeds never are.</summary>
        internal static void Reap(IDictionary<int, int> found)
        {
            double chance = Enchanting.ReapingChance[Enchanting.Level(EnchantGear.Scythe, EnchantKind.Reaping)];
            if (chance <= 0) return;
            foreach (int id in new List<int>(found.Keys))
            {
                if (id != Farm.FirstTierEssenceId && Farm.CropAt(id - Farm.FirstCropEssenceId) == null) continue;
                int more = 0;
                for (int i = 0; i < found[id]; i++) if (Chance(chance)) more++;
                found[id] += more;
            }
        }
    }
}

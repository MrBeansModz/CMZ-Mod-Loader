using System;
using System.Collections.Generic;
using System.Reflection;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Drawing.Particles;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Kinds are part of the item IDs: never renumber.</summary>
    public enum GunKind { Rifle, Blaster }

    /// <summary>
    /// Two essence guns in every tier. The rifle is accurate and has a scope, and its shots leap on to other monsters. The
    /// blaster is an automatic shotgun that gives back health for every pellet that hits. They never wear out and use the
    /// game's own bullets, reloading, aiming and messages. The rounds in them are saved (see CustomGun in the loader).
    /// </summary>
    public static class Guns
    {
        public const int FirstGunId = 1560;     // + kind * 10 + tier index
        public const int Tiers = 6;             // the last one is Farm.AwakenedTier

        public static readonly InventoryItemIDs[] Ammo =
        {
            InventoryItemIDs.Bullets, InventoryItemIDs.IronBullets, InventoryItemIDs.GoldBullets, InventoryItemIDs.DiamondBullets,
            InventoryItemIDs.DiamondBullets, InventoryItemIDs.LaserBullets
        };
        static readonly string[] AmmoNames = { "Bullets", "Iron Bullets", "Gold Bullets", "Diamond Bullets", "Diamond Bullets", "Laser Bullets" };

        // By kind, then tier. The game's assault rifles do 0.5, 2.5, 6, 12 and 15 ten and more times a second, its shotguns 5 x 0.3, 1, 4, 8 and 10.
        public static readonly float[][] Damage = { new[] { 2f, 4.5f, 9f, 16f, 26f, 40f }, new[] { 0.6f, 1.5f, 3f, 5.5f, 8.5f, 12f } };
        public static readonly double[][] ShotSeconds = { new[] { 0.26, 0.24, 0.22, 0.20, 0.18, 0.16 }, new[] { 0.60, 0.55, 0.50, 0.45, 0.40, 0.35 } };
        public static readonly int[][] Rounds = { new[] { 12, 14, 16, 20, 24, 30 }, new[] { 8, 8, 10, 10, 12, 16 } };
        public static readonly double[][] ReloadSeconds = { new[] { 2.6, 2.4, 2.2, 2.0, 1.8, 1.5 }, new[] { 2.4, 2.2, 2.0, 1.8, 1.6, 1.4 } };

        public static readonly int[] Leaps = { 1, 1, 2, 2, 3, 4 };      // other monsters that a rifle shot reaches
        public const float LeapReach = 6f, LeapDamage = 0.5f;           // blocks, and the part of the damage
        public static readonly float[] Drain = { 0.003f, 0.004f, 0.005f, 0.006f, 0.008f, 0.010f };      // health for a pellet that hits

        public const int GunIngots = 4, GunEssence = 4, GunIron = 8;

        public static readonly Texture2D[][] Icons = { new Texture2D[Tiers], new Texture2D[Tiers] };

        public static int Id(GunKind kind, int tier) { return FirstGunId + (int)kind * 10 + tier; }

        public static bool Find(InventoryItem.InventoryItemClass item, out GunKind kind, out int tier)
        {
            int n = item == null ? -1 : (int)item.ID - FirstGunId;
            kind = (GunKind)(n / 10);
            tier = n % 10;
            return n >= 0 && n < 20 && tier < Tiers;
        }

        /// <summary>Call before Art.Build.</summary>
        public static void PaintIcons()
        {
            for (int k = 0; k < Icons.Length; k++)
                for (int t = 0; t < Tiers; t++)
                {
                    int kind = k, tier = t;
                    Art.Paint(delegate { return GunIcons.Draw((GunKind)kind, Farm.TierColors[tier]); }, delegate(Texture2D made) { Icons[kind][tier] = made; });
                }
        }

        public static void Register(CastleMinerZGame game)
        {
            Model model = game.Content.Load<Model>(@"Props\Weapons\Conventional\AR\Model");
            GunModels.FitTo(model);
            for (int tier = 0; tier < Tiers; tier++)
            {
                RifleClass rifle = new RifleClass(tier, model, Farm.TierNames[tier] + " Rifle",
                    "Uses " + AmmoNames[tier] + ". Shots leap on to " + (Leaps[tier] == 1 ? "another monster" : Leaps[tier] + " more monsters") + ".");
                rifle.Icon = Icons[0][tier];
                SetUp(rifle, GunKind.Rifle, tier);
                rifle.SecondsBetweenShots = ShotSeconds[0][tier];
                rifle.Pose = PlayerMode.Assault;
                rifle.Scoped = true;
                rifle.ShoulderMagnification = 3f;
                rifle.ShoulderedMinAccuracy = DNA.Angle.FromDegrees(0.25f);
                rifle.ShoulderedMaxAccuracy = DNA.Angle.FromDegrees(0.5f);
                rifle.MinInnaccuracy = DNA.Angle.FromDegrees(1.5f);
                rifle.MaxInnaccuracy = DNA.Angle.FromDegrees(4f);
                rifle.Recoil = DNA.Angle.FromDegrees(3f);
                rifle.Velocity = 160f;
                CustomItems.Register(rifle);

                BlasterClass blaster = new BlasterClass(tier, Farm.TierNames[tier] + " Blaster",
                    "Uses " + AmmoNames[tier] + ". An automatic shotgun. Its hits heal you.");
                blaster.Icon = Icons[1][tier];
                SetUp(blaster, GunKind.Blaster, tier);
                blaster.SecondsBetweenShots = ShotSeconds[1][tier];
                blaster.Pose = PlayerMode.Assault;      // the pose of the pump gun works its pump after every shot
                blaster.GunModel = model;
                blaster.ShoulderMagnification = 1.3f;
                blaster.Recoil = DNA.Angle.FromDegrees(5f);
                blaster.Velocity = 60f;
                CustomItems.Register(blaster);
            }
        }

        static void SetUp(GunInventoryItemClass gun, GunKind kind, int tier)
        {
            gun.Automatic = true;
            gun.ClipCapacity = gun.RoundsPerReload = Rounds[(int)kind][tier];
            gun.ReloadTime = TimeSpan.FromSeconds(ReloadSeconds[(int)kind][tier]);
        }

        /// <summary>Call after every other recipe. A tier without its ingot (the awakened one, if it is missing) gets no recipes.</summary>
        public static void AddRecipes()
        {
            for (int k = 0; k < Icons.Length; k++)
                for (int tier = 0; tier < Tiers; tier++)
                {
                    int ingot = Farm.FirstIngotId + tier, essence = Farm.FirstTierEssenceId + tier;
                    if (InventoryItem.GetClass((InventoryItemIDs)ingot) == null || InventoryItem.GetClass((InventoryItemIDs)essence) == null) continue;
                    int made = Id((GunKind)k, tier);
                    FarmRecipes.AddTo("Essence tools", k == 0 ? "Rifles" : "Blasters", made, 1, FarmRecipes.Of(ingot, GunIngots), FarmRecipes.Of(essence, GunEssence),
                        tier == 0 ? FarmRecipes.Of(InventoryItemIDs.Iron, GunIron) : FarmRecipes.Of(made - 1, 1));
                }
        }

        // ---- the two classes ----

        class RifleClass : CustomGunClass
        {
            readonly int _tier;

            public RifleClass(int tier, Model model, string name, string text)
                : base(Id(GunKind.Rifle, tier), model, name, text, Farm.TierColors[tier], Damage[0][tier], Ammo[tier], "LaserGun1", "AssaultReload") { _tier = tier; }

            public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
            {
                return use == ItemUse.UI ? base.CreateEntity(use, attachedToLocalPlayer) : EssenceGunEntity.Make(_model, use, attachedToLocalPlayer, GunKind.Rifle, _tier);
            }
        }

        class BlasterClass : CustomShotgunClass
        {
            readonly int _tier;

            public BlasterClass(int tier, string name, string text)
                : base(Id(GunKind.Blaster, tier), name, text, Farm.TierColors[tier], Damage[1][tier], Ammo[tier]) { _tier = tier; }

            public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
            {
                return use == ItemUse.UI ? base.CreateEntity(use, attachedToLocalPlayer) : EssenceGunEntity.Make(_model, use, attachedToLocalPlayer, GunKind.Blaster, _tier);
            }
        }

        // ---- what a hit does ----

        static readonly FieldInfo Enemies = AccessTools.Field(typeof(EnemyManager), "_enemies");
        static bool _leaping;       // while a shot leaps on, which must not start this again

        [HarmonyPatch(typeof(BaseZombie), "TakeDamage", new Type[] { typeof(Vector3), typeof(Vector3), typeof(InventoryItem.InventoryItemClass), typeof(byte) })]
        static class HitPatch
        {
            static void Prefix(BaseZombie __instance, out bool __state) { __state = __instance.Health > 0; }

            static void Postfix(BaseZombie __instance, Vector3 damagePosition, InventoryItem.InventoryItemClass itemClass, byte shooterID, bool __state)
            {
                GunKind kind;
                int tier;
                if (!__state || _leaping || !Find(itemClass, out kind, out tier)) return;
                Farm.Guard("Gun hit", delegate { Hit(__instance, damagePosition, itemClass, shooterID, kind, tier); });
            }
        }

        static void Hit(BaseZombie enemy, Vector3 at, InventoryItem.InventoryItemClass gun, byte shooter, GunKind kind, int tier)
        {
            InGameHUD hud = InGameHUD.Instance;
            if (!CropField.Active || hud == null || hud.LocalPlayer == null || hud.LocalPlayer.FinalSaveRegistered || !CastleMinerZGame.Instance.IsLocalPlayerId(shooter)) return;
            if (kind == GunKind.Blaster)
            {
                if (!hud.LocalPlayer.Dead && hud.PlayerHealth > 0 && hud.PlayerHealth < 1) hud.PlayerHealth = Math.Min(1, hud.PlayerHealth + Drain[tier]);
                return;
            }

            float normal = gun.EnemyDamage;
            _leaping = true;
            try
            {
                gun.EnemyDamage = normal * LeapDamage;
                foreach (BaseZombie next in Nearest(enemy, Leaps[tier]))
                {
                    Vector3 chest = next.WorldPosition + Vector3.Up, way = chest - at;
                    next.TakeDamage(chest, way.LengthSquared() < 0.01f ? Vector3.Up : Vector3.Normalize(way), gun, shooter);
                    Sparks(chest);
                }
            }
            finally { gun.EnemyDamage = normal; _leaping = false; }
        }

        static List<BaseZombie> Nearest(BaseZombie from, int count)
        {
            List<BaseZombie> found = new List<BaseZombie>();
            if (EnemyManager.Instance == null) return found;
            foreach (BaseZombie e in (List<BaseZombie>)Enemies.GetValue(EnemyManager.Instance))
                if (!ReferenceEquals(e, from) && !e.IsDead && e.IsHittable && Vector3.DistanceSquared(e.WorldPosition, from.WorldPosition) <= LeapReach * LeapReach) found.Add(e);
            Vector3 middle = from.WorldPosition;
            found.Sort(delegate(BaseZombie a, BaseZombie b) { return Vector3.DistanceSquared(a.WorldPosition, middle).CompareTo(Vector3.DistanceSquared(b.WorldPosition, middle)); });
            if (found.Count > count) found.RemoveRange(count, found.Count - count);
            return found;
        }

        static void Sparks(Vector3 at)
        {
            if (TracerManager.Instance == null || TracerManager.Instance.Scene == null || TracerManager._sparkEffect == null) return;
            ParticleEmitter sparks = TracerManager._sparkEffect.CreateEmitter(CastleMinerZGame.Instance);
            sparks.Reset();
            sparks.Emitting = true;
            TracerManager.Instance.Scene.Children.Add(sparks);
            sparks.LocalPosition = at;
            sparks.DrawPriority = 900;
        }
    }
}

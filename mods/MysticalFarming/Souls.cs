using System;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>The families of monsters that have a soul. The number is part of the item ID: never renumber or reorder.</summary>
    public enum SoulKind { Zombie, Skeleton, Demon, Alien }

    /// <summary>
    /// Soulium Dust comes from bloodstone in Hell. A monster killed with the Soulium Dagger fills an empty soul jar
    /// that the player carries, and full jars make the seeds of that monster's crop.
    /// </summary>
    public static class Souls
    {
        const float HellHeight = -40;       // the game's monsters of Hell come below this

        static int _jars;                   // how many a dagger fills, while the game handles a kill that was made with it
        static WorldInfo _toldAboutJars;

        public static int JarId(SoulKind kind) { return Farm.FirstSoulJarId + (int)kind; }

        public static void Register(CastleMinerZGame game)
        {
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            FarmItems.Add(lump, Farm.SouliumDustId, "Soulium Dust", "Sometimes found in bloodstone in Hell. Makes things that hold souls.", Farm.SoulColor, Art.SouliumDust, null);
            FarmItems.Add(lump, Farm.SouliumSeedBaseId, "Soulium Seed Base", "Combine with essence and soul jars to make monster seeds.", Farm.SoulColor, Art.SouliumSeedBase, null);
            FarmItems.Add(lump, Farm.EmptyJarId, "Soul Jar", "Carry it and kill a monster with a Soulium Dagger to fill it.", new Color(190, 200, 215), Art.EmptyJar, null);
            foreach (CropDef c in Farm.Crops)
                if (c.Soul != null)
                    FarmItems.Add(lump, JarId(c.Soul.Value), c.Name + " Soul Jar", "Holds one soul. " + Farm.JarsPerSeed + " of them make " + c.Name + " Seeds.", c.Color, Art.SoulJars[(int)c.Soul.Value], null);

            Model knife = game.Content.Load<Model>(@"Props\Weapons\Conventional\Knife\Model");
            Dagger(knife, Farm.SouliumDaggerId, "Soulium Dagger", "A kill fills a soul jar that you carry.", Farm.SoulColor, Farm.DaggerDamage, 1, Art.SouliumDagger);
            Dagger(knife, Farm.AwakenedDaggerId, "Awakened Soulium Dagger", "Soul Siphoning: a kill fills " + Farm.AwakenedDaggerJars + " soul jars.",
                Farm.TierColors[Farm.AwakenedTier], Farm.AwakenedDaggerDamage, 1.2f, Art.AwakenedDagger);
        }

        static void Dagger(Model model, int id, string name, string text, Color color, float damage, float size, Texture2D icon)
        {
            SwungToolClass dagger = new SwungToolClass(id, model, name, "Does " + damage + " damage. " + text, color, damage);
            dagger.Icon = icon;
            dagger.BladeScale = size;
            CustomItems.Register(dagger);
        }

        public static SoulKind KindOf(EnemyType type)
        {
            if (type.FoundIn == EnemyType.FoundInEnum.HELL) return SoulKind.Demon;
            if (type.FoundIn == EnemyType.FoundInEnum.CRASHSITE) return SoulKind.Alien;
            return type.EType >= EnemyTypeEnum.ARCHER_0_0 && type.EType <= EnemyTypeEnum.SKEL_AXES_1_2 ? SoulKind.Skeleton : SoulKind.Zombie;
        }

        public static bool IsInHell(Vector3 place) { return place.Y < HellHeight; }

        /// <summary>Called for each kill of the local player, before the monster leaves the world.</summary>
        internal static void Killed(BaseZombie monster)
        {
            if (_jars == 0 || EnchantEffects.Repeating || !CropField.Active) return;
            InGameHUD hud = InGameHUD.Instance;
            if (hud == null || hud.LocalPlayer.FinalSaveRegistered) return;
            PlayerInventory inventory = hud.PlayerInventory;
            InventoryItem.InventoryItemClass empty = InventoryItem.GetClass((InventoryItemIDs)Farm.EmptyJarId);
            int count = Math.Min(_jars, inventory.CountItems(empty));
            if (count == 0)
            {
                WorldInfo world = CastleMinerZGame.Instance.CurrentWorld;
                if (_toldAboutJars != world) Console.WriteLine("Carry an empty Soul Jar to catch souls.");
                _toldAboutJars = world;
                return;
            }
            // Make the full jars first: if that fails, the empty ones stay.
            InventoryItem full = InventoryItem.CreateItem((InventoryItemIDs)JarId(KindOf(monster.EType)), count);
            if (!inventory.Consume(empty, count)) return;
            Console.WriteLine("Caught: " + full.Name + (count > 1 ? " (" + count + ")" : ""));
            inventory.AddInventoryItem(full, false);        // drops it at the player's feet if there is no room
        }

        [HarmonyPatch(typeof(EnemyManager), "HandleKillEnemyMessage")]
        static class WeaponPatch
        {
            static void Prefix(KillEnemyMessage msg) { _jars = (int)msg.WeaponID == Farm.SouliumDaggerId ? Farm.DaggerJars : (int)msg.WeaponID == Farm.AwakenedDaggerId ? Farm.AwakenedDaggerJars : 0; if (_jars > 0) _jars += Enchanting.Level(EnchantGear.Dagger, EnchantKind.Siphoning); }
            static void Finalizer() { _jars = 0; }
        }
    }
}

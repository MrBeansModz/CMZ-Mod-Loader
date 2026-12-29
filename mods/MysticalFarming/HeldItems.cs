using System;
using System.Collections.Generic;
using System.Reflection;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Which model an item has in the hand and on the ground. models/items.py makes them; the color is the item's own.</summary>
    static class HeldItems
    {
        /// <summary>Tools are held like the game's: up out of the fist, the side that hits points ahead and to the left.</summary>
        internal static HeldShape Tool(Mesh tint, Mesh plain, float lean = 0)
        {
            HeldShape s = new HeldShape(tint, plain, new Vector3(-lean, 0, 1), new Vector3(-0.7f, -0.7f, 0));
            s.OnGround = Matrix.CreateTranslation(0, -0.05f, 0);
            return s;
        }

        /// <summary>With anything but a tool the game turns the palm up: there -Y is up, and -X still ahead. The item stands on the palm, a little turned.</summary>
        internal static HeldShape Item(Mesh tint, Mesh plain)
        {
            const float size = 0.8f;
            Vector3 up = Vector3.Normalize(new Vector3(-0.30f, -0.93f, 0.21f));
            HeldShape s = new HeldShape(tint, plain, up, new Vector3(-0.77f, 0.38f, 0.44f));
            Matrix m = Matrix.CreateScale(size) * s.InHand;
            m.Translation = new Vector3(0, 0.112f, 0) - up * 0.04f;
            s.InHand = m;
            s.OnGround = Matrix.CreateScale(1.7f) * Matrix.CreateTranslation(0, -0.20f, 0);
            return s;
        }

        static readonly HeldShape[] Tools = { Tool(HeldModels.PickaxeTint, HeldModels.PickaxePlain), Tool(HeldModels.SpadeTint, HeldModels.SpadePlain),
            Tool(HeldModels.AxeTint, HeldModels.AxePlain), Tool(HeldModels.SwordTint, HeldModels.SwordPlain, 0.32f) };
        static readonly HeldShape[] AwakenedTools = { Tool(HeldModels.AwakenedPickaxeTint, HeldModels.AwakenedPickaxePlain), Tool(HeldModels.AwakenedSpadeTint, HeldModels.AwakenedSpadePlain),
            Tool(HeldModels.AwakenedAxeTint, HeldModels.AwakenedAxePlain), Tool(HeldModels.AwakenedSwordTint, HeldModels.AwakenedSwordPlain, 0.32f) };
        static readonly HeldShape Dagger = Tool(HeldModels.DaggerTint, HeldModels.DaggerPlain, 0.20f);

        // These two were made with the edge at +X.
        static readonly HeldShape Sickle = Turned(HarvestToolModels.SickleBlade, HarvestToolModels.SickleGrip, 0.6f), Paxel = Turned(HarvestToolModels.PaxelBlade, HarvestToolModels.PaxelGrip, 0.45f);

        static HeldShape Turned(Mesh tint, Mesh plain, float size)
        {
            HeldShape s = new HeldShape(tint, plain, Vector3.UnitZ, new Vector3(0.7f, -0.7f, 0));
            s.InHand = Matrix.CreateScale(size) * s.InHand;
            s.OnGround = Matrix.CreateScale(size);
            return s;
        }

        static readonly HeldShape Orb = Item(HeldModels.OrbTint, HeldModels.OrbPlain), Crystals = Item(HeldModels.CrystalsTint, HeldModels.CrystalsPlain),
            Shard = Item(HeldModels.ShardTint, null), Bullets = Item(HeldModels.BulletsTint, HeldModels.BulletsPlain),
            Seeds = Item(HeldModels.SeedsTint, HeldModels.SeedsPlain), SeedBase = Item(HeldModels.SeedBaseTint, HeldModels.SeedBasePlain),
            Sprout = Item(HeldModels.SproutTint, HeldModels.SproutPlain), Sack = Item(null, HeldModels.SackPlain), Ingot = Item(HeldModels.IngotTint, null),
            Jar = Item(null, HeldModels.EmptyJarPlain), SoulJar = Item(HeldModels.SoulJarTint, HeldModels.SoulJarPlain), Dust = Item(HeldModels.DustTint, null),
            Block = Item(HeldModels.BlockTint, HeldModels.BlockPlain), Augment = Item(HeldModels.AugmentTint, HeldModels.AugmentPlain),
            Bottle = Item(HeldModels.BottleTint, HeldModels.BottlePlain), Mixture = Item(HeldModels.MixtureTint, HeldModels.MixturePlain);
        static readonly HeldShape[] Armor = { Item(HeldModels.HelmetTint, HeldModels.HelmetPlain), Item(HeldModels.ChestplateTint, HeldModels.ChestplatePlain),
            Item(HeldModels.LeggingsTint, HeldModels.LeggingsPlain), Item(HeldModels.BootsTint, HeldModels.BootsPlain) };

        /// <summary>Null = the item keeps the model of the game.</summary>
        public static HeldShape Of(int id)
        {
            if (Between(id, Farm.FirstSeedId, 100)) return Seeds;
            if (Between(id, Farm.FirstCropEssenceId, 100))
            {
                CropDef crop = Farm.CropAt(id - Farm.FirstCropEssenceId);
                return crop != null && crop.IsAmmo ? Bullets : Crystals;
            }
            if (Between(id, Farm.FirstAugmentId, 100)) return Augment;
            if (Between(id, Farm.FirstArmorId, 6 * 4)) return Armor[(id - Farm.FirstArmorId) % 4];
            if (Between(id, Farm.FirstToolId, 20)) return Tools[(id - Farm.FirstToolId) / Farm.BasicTiers];
            if (Between(id, Sickles.FirstSickleId, 6)) return Sickle;
            if (Between(id, Sickles.FirstPaxelId, 6)) return Paxel;
            if (Between(id, HandTools.FirstId, 10)) return HandTools.ShapeOf(id);
            if (Between(id, Spears.FirstId, Farm.AllTiers)) return Spears.ShapeOf(id);
            if (Between(id, 1090, 4)) return AwakenedTools[id - 1090];
            if (Between(id, Farm.FirstTierEssenceId, 6)) return Orb;
            if (Between(id, Farm.FirstIngotId, 6)) return Ingot;
            if (Between(id, Farm.FirstAcceleratorId, 6)) return Block;
            if (Between(id, Farm.FirstSoulJarId, 4)) return SoulJar;
            if (Between(id, Insanium.EssenceId, 10)) return id == Insanium.EssenceId ? Orb : id == Insanium.PaxelId ? Paxel : Insanium.Held(id);
            if (Between(id, Elements.FirstMixId, Elements.Kinds)) return Mixture;
            if (Between(id, Elements.FirstBrewId, Elements.Kinds) || id == Elements.HoneyId) return Bottle;
            switch (id)
            {
                case Farm.EmptyJarId: return Jar;
                case Farm.SeedBaseId: case Farm.SouliumSeedBaseId: return SeedBase;
                case Farm.FertilizerId: return Sack;
                case Farm.FertilizedEssenceId: return Sprout;
                case Farm.ShardId: case 1545: case 1546: return Shard;      // and the infusion crystals
                case Farm.SouliumDustId: case 1017: return Dust;            // and Cognizant Dust
                case Farm.SouliumDaggerId: case 1018: return Dagger;        // and the awakened one
                case 1533: return Ingot;                                    // Soulium
            }
            return HeldDevices.Of(id);
        }

        static bool Between(int id, int first, int count) { return id >= first && id < first + count; }

        static readonly FieldInfo GameModel = AccessTools.Field(typeof(ModelInventoryItemClass), "_model");

        /// <summary>Gives every item class of the mods its model, so that none of them has to ask for it.</summary>
        [HarmonyPatch(typeof(CustomItemClass), "CreateEntity")]
        static class EntityPatch
        {
            static bool Prefix(CustomItemClass __instance, ItemUse use, bool attachedToLocalPlayer, ref Entity __result)
            {
                if (use == ItemUse.UI) return true;
                Entity ours = null;
                Farm.Guard("Making a held item", delegate
                {
                    HeldShape shape = HeldModels.For((int)__instance.ID);
                    Model model = shape == null ? null : (Model)GameModel.GetValue(__instance);
                    if (model != null) ours = new HeldEntity(model, use, attachedToLocalPlayer, shape, __instance.ToolColor);
                });
                if (ours == null) return true;
                __result = ours;
                return false;
            }
        }
    }
}

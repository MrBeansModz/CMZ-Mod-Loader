using System;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// What only the sixth tier has: Cognizant Dust, which dragons leave behind, and all its recipes. The items
    /// that every tier has are made where the other tiers are.
    /// </summary>
    public static class Awakened
    {
        const float DustReach = 32;         // blocks; items on the ground vanish after half a minute

        static readonly Random Rng = new Random();

        public static void Register(CastleMinerZGame game)
        {
            FarmItems.Add(game.Content.Load<Model>(@"Props\Items\Ore\Model"), Farm.CognizantDustId, "Cognizant Dust",
                "Left behind by dragons that you kill. Wakes up Supremium Essence.", Farm.TierColors[Farm.AwakenedTier], Art.CognizantDust, null);
        }

        public static void Recipes()
        {
            const int top = Farm.AwakenedTier;
            const string farming = "Farming";
            int essence = Farm.FirstTierEssenceId + top, ingot = Farm.FirstIngotId + top;
            CropDef dragon = Farm.Crops[Farm.DragonCrop];

            FarmRecipes.AddTo(farming, "Essence", essence, 1, FarmRecipes.Of(essence - 1, 4), FarmRecipes.Of(Farm.CognizantDustId, Farm.AwakenedEssenceDust));
            FarmRecipes.AddTo(farming, "Essence", Farm.CognizantDustId, 1, FarmRecipes.Of(dragon.EssenceId, Farm.DragonEssencePerDust));
            FarmRecipes.AddTo(farming, "Ingots", ingot, 1, FarmRecipes.Of(essence, 1), FarmRecipes.Of(Farm.ShardId, 1), FarmRecipes.Of(InventoryItemIDs.Iron, 1));

            FarmRecipes.AddTo(farming, "Accelerators", Farm.FirstAcceleratorId + top, 1, FarmRecipes.Of(essence, Farm.AcceleratorEssence), FarmRecipes.Of(Farm.FirstAcceleratorId + top - 1, 1));
            FarmRecipes.AddTo(farming, "Tools", Farm.FirstCanId + top, 1, FarmRecipes.Of(essence, 4), FarmRecipes.Of(Farm.FirstCanId + top - 1, 1));
            FarmRecipes.AddTo(farming, "Tools", Farm.FirstScytheId + top, 1, FarmRecipes.Of(essence, 4), FarmRecipes.Of(Farm.FirstScytheId + top - 1, 1));
            FarmRecipes.AddTo(farming, "Souls", Farm.AwakenedDaggerId, 1, FarmRecipes.Of(ingot, 1), FarmRecipes.Of(Farm.SouliumDustId, 4), FarmRecipes.Of(Farm.SouliumDaggerId, 1));

            for (int kind = 0; kind < Farm.ToolKinds.Length; kind++)
                FarmRecipes.AddTo("Essence tools", Farm.ToolKinds[kind] + "s", Tools.Id(kind, top), 1, FarmRecipes.Of(ingot, Farm.ToolIngots[kind]), FarmRecipes.Of(Tools.Id(kind, top - 1), 1));

            FarmRecipes.AddTo("Crops", "Seeds", dragon.SeedId, 1, FarmRecipes.Of(Farm.SeedBaseId, 1), FarmRecipes.Of(essence, 4), FarmRecipes.Of(Farm.CognizantDustId, Farm.DragonSeedDust));
            FarmRecipes.AddTo("Crops", "Unwanted seeds", dragon.EssenceId, Farm.SeedEssence, FarmRecipes.Of(dragon.SeedId, 1));
            FarmRecipes.AddTo("Crops", "Resources", (int)dragon.Resource, dragon.ResourceYield, FarmRecipes.Of(dragon.EssenceId, 4));
        }

        /// <summary>How much dust one dragon leaves behind.</summary>
        public static int DustFrom(DragonTypeEnum type, Random rng)
        {
            int i = Math.Max(0, Math.Min(Farm.DragonDust.Length - 1, (int)type));
            return Farm.DragonDust[i] + rng.Next(Farm.DragonDustMore[i] + 1);
        }

        static void DropDust(DragonTypeEnum type, Vector3 place)
        {
            Player player = CastleMinerZGame.Instance.LocalPlayer;
            if (!CropField.Active || player == null || player.FinalSaveRegistered) return;
            InventoryItem dust = Gameplay.Make(Farm.CognizantDustId, DustFrom(type, Rng) + EnchantEffects.TakeMoreDust()), scales = Gameplay.Make(Insanium.ScaleId, Insanium.ScalesFrom(type, Rng));
            // A dragon that was shot from far away can fall where nobody gets to in time.
            bool near = Vector3.DistanceSquared(place, player.WorldPosition) <= DustReach * DustReach;
            if (!near) Console.WriteLine("Cognizant Dust and Dragon Scales drift to you from the fallen dragon.");
            if (!near) place = player.WorldPosition;
            Gameplay.DropAt(dust, place + Vector3.Up);
            Gameplay.DropAt(scales, place + Vector3.Up);
        }

        /// <summary>
        /// The game calls this once for a dragon, when its body has come to rest, and only in the game of the player
        /// who killed it. The dragon leaves the world right after it.
        /// </summary>
        [HarmonyPatch(typeof(EnemyManager), "SpawnDragonPickups")]
        static class DragonPatch
        {
            static void Postfix(Vector3 location, DragonClientEntity ____dragonClient)
            {
                Farm.Guard("Dragon", delegate { DropDust(____dragonClient == null ? DragonTypeEnum.FIRE : ____dragonClient.EType.EType, location); });
            }
        }
    }
}

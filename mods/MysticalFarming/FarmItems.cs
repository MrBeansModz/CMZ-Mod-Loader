using System;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Registers every item of the mod. Descriptions are short because the crafting screen gives them little room.</summary>
    public static class FarmItems
    {
        const int MaxStack = 255;

        public static void Register(CastleMinerZGame game)
        {
            Model model = game.Content.Load<Model>(@"Props\Items\Ore\Model");

            for (int i = 0; i < Farm.AllTiers; i++)
            {
                int tier = i;
                Add(model, Farm.FirstTierEssenceId + i, Farm.TierNames[i] + " Essence",
                    i == 0 ? "Found in ore and on zombies. Left click soil to make farmland." : "For tier " + (i + 1) + " seeds. Left click soil to make farmland.",
                    Farm.TierColors[i], Art.TierEssence[i], delegate(InGameHUD hud) { return Gameplay.UseEssence(hud, tier); });
            }

            Add(model, Farm.SeedBaseId, "Seed Base", "Combine with essence and a resource to make seeds.",
                new Color(214, 190, 140), Art.SeedBase, null);
            Add(model, Farm.FertilizerId, "Mystical Fertilizer", "Left click a crop to make it fully grown.",
                new Color(176, 134, 84), Art.Fertilizer, delegate(InGameHUD hud) { return Gameplay.UseFertilizer(hud, true); });
            Add(model, Farm.FertilizedEssenceId, "Fertilized Essence", "Sometimes found at harvest. Left click a crop to grow it one stage.",
                new Color(150, 200, 90), Art.FertilizedEssence, delegate(InGameHUD hud) { return Gameplay.UseFertilizer(hud, false); });

            Add(game.Content.Load<Model>(@"Props\Items\Gems\Model"), Farm.ShardId, "Prosperity Shard", "Sometimes found in ore. Makes essence ingots.",
                new Color(190, 225, 235), Art.Shard, null);
            Model bar = game.Content.Load<Model>(@"Props\Items\Bars\Model");
            for (int i = 0; i < Farm.AllTiers; i++)
                Add(bar, Farm.FirstIngotId + i, Farm.TierNames[i] + " Ingot", "Makes " + Farm.TierNames[i] + " tools.",
                    Farm.TierColors[i], Art.Ingots[i], null);

            foreach (CropDef c in Farm.Crops)
            {
                CropDef crop = c;
                Add(model, crop.SeedId, crop.Name + " Seeds",
                    crop.Crux != 0 ? Insanium.SeedText(crop) : "Tier " + crop.Tier + (crop.NeedsFarmland ? ". Grows only on " + Farm.TierNames[crop.Tier - 1] + " farmland. Ready in " : ". Plant on dirt or grass. Ready in ") + (crop.GrowSeconds / 60).ToString("0") + " min.",
                    crop.Color, Art.Seeds[crop.Index], delegate(InGameHUD hud) { return Gameplay.UseSeed(hud, crop); });

                if (crop.EssenceId >= Farm.FirstCropEssenceId)
                    Add(model, crop.EssenceId, crop.Name + " Essence", "Craft 4 into " + crop.ResourceYield + " x " + InventoryItem.GetClass(crop.Resource).Name       // as the game calls it
                        + (crop.Index == Farm.DragonCrop ? ", or " + Farm.DragonEssencePerDust + " into Cognizant Dust." : "."),
                        crop.Color, Art.CropEssence[crop.Index], null);
            }
        }

        internal static void Add(Model model, int id, string name, string description, Color color, Texture2D icon, Func<InGameHUD, bool> use)
        {
            CustomItemClass item = new CustomItemClass(id, model, name, description, MaxStack, color);
            item.Icon = icon;
            item.OnUse = use;
            CustomItems.Register(item);
        }
    }
}

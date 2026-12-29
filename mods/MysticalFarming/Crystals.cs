using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// With an infusion crystal, three essences make one of the next tier instead of four, on the crafting screen. A stack of the
    /// crystal is its charges, and each craft takes one. The master crystal is in the recipe too, but never used up.
    /// </summary>
    public static class Crystals
    {
        public const int CrystalId = 1545, MasterId = 1546;
        public const int Charges = 32, EssenceNeeded = 3;

        public static void Register(CastleMinerZGame game)
        {
            Model gem = game.Content.Load<Model>(@"Props\Items\Gems\Model");
            FarmItems.Add(gem, CrystalId, "Infusion Crystal", "One charge makes 3 essence into 1 of the next tier. The stack is its charges.", new Color(120, 235, 180), AltarArt.Icons[CrystalId], null);
            CustomItemClass master = new CustomItemClass(MasterId, gem, "Master Infusion Crystal", "Carry it to make 3 essence into 1 of the next tier. Never used up.", 1, new Color(255, 150, 210));
            master.Icon = AltarArt.Icons[MasterId];
            CustomItems.Register(master);
        }

        public static void Recipes()
        {
            const string tab = "Altar", group = "Crystals";
            FarmRecipes.AddTo(tab, group, CrystalId, Charges, FarmRecipes.Of(InventoryItemIDs.Diamond, 1), FarmRecipes.Of(Farm.ShardId, 4), FarmRecipes.Of(Farm.FirstTierEssenceId, 8));
            FarmRecipes.AddTo(tab, group, MasterId, 1, FarmRecipes.Of(CrystalId, Charges * 2), FarmRecipes.Of(Farm.FirstTierEssenceId + 4, 8), FarmRecipes.Of(InventoryItemIDs.Diamond, 4));
            foreach (int crystal in new[] { CrystalId, MasterId })
                for (int t = 1; t < Farm.BasicTiers; t++)
                    FarmRecipes.AddTo(tab, crystal == CrystalId ? "With a crystal" : "With a master crystal", Farm.FirstTierEssenceId + t, 1,
                        FarmRecipes.Of(Farm.FirstTierEssenceId + t - 1, EssenceNeeded), FarmRecipes.Of(crystal, 1));
        }

        /// <summary>The game takes the ingredients of a recipe out of each stack with this. It finds nothing to take from a master crystal.</summary>
        [HarmonyPatch(typeof(PlayerInventory), "DeductFromItemStack")]
        static class KeepMasterPatch
        {
            static bool Prefix(ref int required, InventoryItem.InventoryItemClass itemClass)
            {
                if (itemClass == null || (int)itemClass.ID != MasterId) return true;
                required = 0;
                return false;
            }
        }
    }
}

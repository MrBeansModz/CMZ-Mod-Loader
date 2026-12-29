using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>What is a block of its own in other mods, but a mark on a normal block here: the Essence Vault, the Witherproof Core and
    /// the crystal lamps. The numbers are in save files.</summary>
    public static class Blocks
    {
        public const int VaultId = 1547, CoreId = 1548;
        public const int FirstLampId = 1549;        // + tier index
        public const int LampsPerCraft = 4;

        internal static readonly EssenceVault Vault = new EssenceVault();
        internal static readonly VaultStore Store = new VaultStore();
        internal static readonly WitherproofCore Core = new WitherproofCore();
        internal static readonly CrystalLamp Lamp = new CrystalLamp();
        static Texture2D _vault, _core;
        static readonly Texture2D[] Lamps = new Texture2D[Farm.AllTiers];

        /// <summary>Before Art.Build.</summary>
        public static void Paint()
        {
            Small(IconPainter.EssenceVault, delegate(Texture2D t) { _vault = t; });
            Small(IconPainter.WitherproofCore, delegate(Texture2D t) { _core = t; });
            for (int i = 0; i < Farm.AllTiers; i++)
            {
                int tier = i;
                Small(delegate { return IconPainter.CrystalLamp(Farm.TierColors[tier]); }, delegate(Texture2D t) { Lamps[tier] = t; });
            }
        }

        static void Small(Func<Color[]> paint, Action<Texture2D> keep) { Art.Paint(delegate { return IconPainter.Halve(paint(), IconPainter.Size); }, keep); }

        public static void Register(CastleMinerZGame game)
        {
            foreach (DeviceKind kind in new DeviceKind[] { Vault, Store, Core, Lamp }) Devices.Add(kind);
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model"), gem = game.Content.Load<Model>(@"Props\Items\Gems\Model");
            FarmItems.Add(lump, VaultId, Vault.Name, "Left click a block. Holds " + VaultStore.Most.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " of each essence. All vaults of a world share them.", new Color(96, 98, 124), _vault,
                delegate(InGameHUD hud) { return SoulGear.Place(hud, Vault); });
            FarmItems.Add(lump, CoreId, Core.Name, "Left click a block. Explosions and dragons break nothing within " + WitherproofCore.Protects + " blocks.", new Color(92, 60, 140), _core,
                delegate(InGameHUD hud) { return SoulGear.Place(hud, Core); });
            for (int i = 0; i < Farm.AllTiers; i++)
            {
                int tier = i;
                FarmItems.Add(gem, FirstLampId + i, Farm.TierNames[i] + " Crystal Lamp", "Left click a block. Right click it to change its shape. On a lantern it also gives light.", Farm.TierColors[i], Lamps[i],
                    delegate(InGameHUD hud) { Lamp.NextTier = tier; return SoulGear.Place(hud, Lamp); });
            }
        }

        public static void AddRecipes()
        {
            FarmRecipes.AddTo("Machines", "Storage and defense", VaultId, 1, FarmRecipes.Of(Farm.FirstIngotId + 2, 2), FarmRecipes.Of(Farm.ShardId, 4), FarmRecipes.Of(InventoryItemIDs.Crate, 2), FarmRecipes.Of(InventoryItemIDs.Iron, 12));
            FarmRecipes.AddTo("Machines", "Storage and defense", CoreId, 1, FarmRecipes.Of(SoulGear.IngotId, 3), FarmRecipes.Of(Farm.FirstIngotId + 3, 2), FarmRecipes.Of(InventoryItemIDs.BloodStoneBlock, 8), FarmRecipes.Of(InventoryItemIDs.Diamond, 2));
            for (int i = 0; i < Farm.AllTiers; i++)
                if (InventoryItem.GetClass((InventoryItemIDs)Extra.Essence(i)) != null)
                    FarmRecipes.AddTo("Machines", "Crystal lamps", FirstLampId + i, LampsPerCraft, FarmRecipes.Of(Extra.Essence(i), 1), FarmRecipes.Of(InventoryItemIDs.Torch, 2), FarmRecipes.Of(InventoryItemIDs.RockBlock, 4));
        }
    }
}

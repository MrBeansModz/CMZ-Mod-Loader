using System;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Sickles cut all leaves around the one that was hit, and are fast, light blades. Paxels are the pickaxe, spade and axe of
    /// their tier in one. Both have one more tier than the other tools: index 5, Awakened Supremium.</summary>
    public static class Sickles
    {
        public const int FirstSickleId = 1600, FirstPaxelId = 1610;     // + tier index
        public const int Tiers = 6;

        /// <summary>Leaves are cut this many blocks around: 1 = 3x3x3. Each level of Mining AOE adds one, up to MostReach.</summary>
        public static readonly int[] Reach = { 1, 1, 2, 2, 3, 4 };
        public const int MostReach = 4;
        public const double StickChance = 0.06, EssenceChance = 0.04;   // from each leaf that a sickle cuts
        public static readonly float[] SickleDamage = { 1.5f, 2.2f, 3.2f, 4.5f, 6.5f, 9f };     // swords do 3 to 13, but swing slower
        const double SickleSwing = 0.2;
        public const int SickleIngots = 2;

        internal static readonly InventoryItemIDs[][] PaxelLikes =
        {
            new[] { InventoryItemIDs.IronPickAxe, InventoryItemIDs.IronSpade, InventoryItemIDs.IronAxe },
            new[] { InventoryItemIDs.GoldPickAxe, InventoryItemIDs.GoldSpade, InventoryItemIDs.GoldAxe },
            new[] { InventoryItemIDs.DiamondPickAxe, InventoryItemIDs.DiamondSpade, InventoryItemIDs.DiamondAxe },
            new[] { InventoryItemIDs.DiamondPickAxe, InventoryItemIDs.DiamondSpade, InventoryItemIDs.DiamondAxe },
            new[] { InventoryItemIDs.BloodstonePickAxe, InventoryItemIDs.DiamondSpade, InventoryItemIDs.DiamondAxe },
            new[] { InventoryItemIDs.BloodstonePickAxe, InventoryItemIDs.DiamondSpade, InventoryItemIDs.DiamondAxe }
        };
        static readonly float[] PaxelSpeed = { 1.25f, 1.25f, 1.25f, 2f, 2f, 3f }, PaxelDamage = { 0.7f, 1.3f, 2.5f, 4f, 5.5f, 7.5f };
        /// <summary>Joining three tools takes one ingot; making the paxel of the tier before better takes as many as the three tools do.</summary>
        public const int JoinIngots = 1, UpgradeIngots = 7;

        static readonly Texture2D[] SickleIcons = new Texture2D[Tiers], PaxelIcons = new Texture2D[Tiers];

        internal static void Paint()
        {
            for (int i = 0; i < Tiers; i++)
            {
                int tier = i;
                Art.Paint(delegate { return IconPainter.Sickle(Farm.TierColors[tier]); }, delegate(Texture2D t) { SickleIcons[tier] = t; });
                Art.Paint(delegate { return IconPainter.Paxel(Farm.TierColors[tier]); }, delegate(Texture2D t) { PaxelIcons[tier] = t; });
            }
        }

        internal static void Register(CastleMinerZGame game)
        {
            Model knife = game.Content.Load<Model>(@"Props\Weapons\Conventional\Knife\Model"), pick = game.Content.Load<Model>(@"Props\Tools\PickAxe\Model");
            for (int tier = 0; tier < Tiers; tier++)
            {
                int wide = Reach[tier] * 2 + 1;
                SwungToolClass sickle = new SwungToolClass(FirstSickleId + tier, knife, Farm.TierNames[tier] + " Sickle",
                    "Cuts all leaves in " + wide + "x" + wide + "x" + wide + " at once. A fast blade, " + SickleDamage[tier] + " damage.", Farm.TierColors[tier], SickleDamage[tier]);
                sickle.Icon = SickleIcons[tier];
                sickle.BladeScale = 1.3f;
                sickle.SwingSeconds = SickleSwing;
                sickle.DigsLike = InventoryItemIDs.DiamondAxe;
                sickle.DigsOnly = IsSoft;
                CustomItems.Register(sickle);

                SwungToolClass paxel = new SwungToolClass(FirstPaxelId + tier, pick, Farm.TierNames[tier] + " Paxel",
                    "Pickaxe, spade and axe in one. Never wears out.", Farm.TierColors[tier], PaxelDamage[tier]);
                paxel.Icon = PaxelIcons[tier];
                paxel.SwingSeconds = Farm.DigSwing[tier];
                paxel.DigsLikeAny = PaxelLikes[tier];
                paxel.DigSpeed = PaxelSpeed[tier];
                CustomItems.Register(paxel);
            }
        }

        internal static void AddRecipes()
        {
            for (int tier = 0; tier < Tiers; tier++)
            {
                int ingot = Farm.FirstIngotId + tier;
                if (InventoryItem.GetClass((InventoryItemIDs)ingot) == null) continue;      // the awakened tier may not be there
                FarmRecipes.AddTo("Essence tools", "Sickles", FirstSickleId + tier, 1, FarmRecipes.Of(ingot, SickleIngots),
                    tier == 0 ? FarmRecipes.Of(InventoryItemIDs.Stick, 1) : FarmRecipes.Of(FirstSickleId + tier - 1, 1));
                FarmRecipes.AddTo("Essence tools", "Paxels", FirstPaxelId + tier, 1, FarmRecipes.Of(ingot, JoinIngots),
                    FarmRecipes.Of(Tools.Id(0, tier), 1), FarmRecipes.Of(Tools.Id(1, tier), 1), FarmRecipes.Of(Tools.Id(2, tier), 1));
                if (tier > 0)
                    FarmRecipes.AddTo("Essence tools", "Paxels", FirstPaxelId + tier, 1, FarmRecipes.Of(ingot, UpgradeIngots), FarmRecipes.Of(FirstPaxelId + tier - 1, 1));
            }
        }

        /// <summary>The tier index of a held sickle, or -1.</summary>
        public static int SickleTier(InventoryItem item) { return TierOf(item, FirstSickleId); }
        /// <summary>The tier index of a held paxel, or -1.</summary>
        public static int PaxelTier(InventoryItem item) { return item != null && (int)item.ItemClass.ID == Insanium.PaxelId ? Farm.AwakenedTier : TierOf(item, FirstPaxelId); }

        static int TierOf(InventoryItem item, int first)
        {
            int tier = item == null ? -1 : (int)item.ItemClass.ID - first;
            return tier >= 0 && tier < Tiers ? tier : -1;
        }

        /// <summary>For drawing it in the hand: the model from Blender, with the metal in the color of the tier, or null for any other item.
        /// The hand holds the origin, the head is up (+Y), and the edge of the axe is at +X. 1 = one block. Draw it with a white texture.</summary>
        public static VertexPositionColorTexture[] HeldShape(int itemId, bool far)
        {
            int tier = itemId % 10;
            bool sickle = itemId - tier == FirstSickleId;
            if (tier >= Tiers || !sickle && itemId - tier != FirstPaxelId) return null;
            Mesh grip = sickle ? far ? HarvestToolModels.SickleGripFar : HarvestToolModels.SickleGrip : far ? HarvestToolModels.PaxelGripFar : HarvestToolModels.PaxelGrip;
            Mesh blade = sickle ? far ? HarvestToolModels.SickleBladeFar : HarvestToolModels.SickleBlade : far ? HarvestToolModels.PaxelBladeFar : HarvestToolModels.PaxelBlade;
            VertexPositionColorTexture[] a = grip.Corners, b = blade.Tinted(Farm.TierColors[tier]), all = new VertexPositionColorTexture[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        public static bool IsSoft(BlockTypeEnum block) { return block == BlockTypeEnum.Leaves; }

        // ---- cutting ----

        static readonly Random Rng = new Random();
        static bool _cutting;       // while the leaves around are cut, which must not start this again

        /// <summary>Digs the leaves around with the game's own method, by moving its aim to each of them for a moment.</summary>
        static void CutAround(InGameHUD hud, InventoryItem tool, int reach)
        {
            ConstructionProbeClass probe = hud.ConstructionProbe;
            BlockTerrain terrain = BlockTerrain.Instance;
            IntVector3 middle = probe._worldIndex;
            int leaves = 1;         // the first one is already cut
            _cutting = true;
            try
            {
                for (int y = -reach; y <= reach; y++)
                    for (int z = -reach; z <= reach; z++)
                        for (int x = -reach; x <= reach; x++)
                        {
                            IntVector3 at = new IntVector3(middle.X + x, middle.Y + y, middle.Z + z);
                            if (!terrain.IsIndexValid(IntVector3.Subtract(at, terrain._worldMin)) || !IsSoft(terrain.GetBlockWithChanges(at))) continue;
                            probe._worldIndex = at;
                            hud.Dig(tool, true);
                            leaves++;
                        }
            }
            finally
            {
                probe._worldIndex = middle;
                _cutting = false;
            }
            double more = 1 + Augments.LuckDrops[Augments.Level(AugmentKind.Luck)];
            DropSome(InventoryItemIDs.Stick, leaves, StickChance * more, middle);
            DropSome((InventoryItemIDs)Farm.FirstTierEssenceId, leaves, EssenceChance * more, middle);
        }

        static void DropSome(InventoryItemIDs id, int leaves, double chance, IntVector3 at)
        {
            int count = 0;
            for (int i = 0; i < leaves; i++) if (Rng.NextDouble() < chance) count++;
            if (count > 0) Gameplay.DropAt(InventoryItem.CreateItem(id, count), IntVector3.ToVector3(at) + new Vector3(0.5f));
        }

        [HarmonyPatch(typeof(InGameHUD), "Dig")]
        static class CutPatch
        {
            static void Prefix(InGameHUD __instance, InventoryItem tool, bool effective, out bool __state)
            {
                // Leaves the game lets the player dig: Dig itself checks the same before it does anything.
                bool cuts = false;
                if (effective && !_cutting && SickleTier(tool) >= 0 && CropField.Active)
                    Farm.Guard("Sickle", delegate
                    {
                        cuts = !__instance.LocalPlayer.FinalSaveRegistered && __instance.ConstructionProbe._collides
                            && IsSoft(InGameHUD.GetBlock(__instance.ConstructionProbe._worldIndex)) && BlockTerrain.Instance.OkayToBuildHere(__instance.ConstructionProbe._worldIndex);
                    });
                __state = cuts;
            }

            static void Postfix(InGameHUD __instance, InventoryItem tool, bool __state)
            {
                if (__state) Cut(__instance, tool);
            }
        }

        static void Cut(InGameHUD hud, InventoryItem tool)
        {
            Farm.Guard("Sickle", delegate { CutAround(hud, tool, Math.Min(MostReach, Reach[SickleTier(tool)] + Comfort.MiningLevel)); });
        }

        /// <summary>One sound and one puff of dust are enough.</summary>
        [HarmonyPatch(typeof(DigMessage), "Send")]
        static class QuietPatch
        {
            static bool Prefix() { return !_cutting; }
        }
    }
}

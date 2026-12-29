using System;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Drawing.UI;
using DNA.Input;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>The Essence Hoe, the shears with their leaf blocks, the fishing rods and the fish: everything with item IDs 1670 to 1679.</summary>
    public static class HandTools
    {
        public const int FirstId = 1670, HoeId = 1670, ShearsId = 1671, LeafBlockId = 1672;
        public const int FirstRodId = 1673;             // + 0 to 2
        public const int FirstFishId = 1676;            // + 0 to 2
        public const int LeavesPerStick = 4, LeavesPerFertilized = 32;
        const int MaxStack = 255;
        const double ShearSwing = 0.15;

        static Texture2D _hoe, _shears, _leaves;

        internal static void Paint()
        {
            Art.Paint(delegate { return IconPainter.Halve(IconPainter.Hoe(Farm.TierColors[0]), IconPainter.Size); }, delegate(Texture2D t) { _hoe = t; });
            Art.Paint(delegate { return IconPainter.Halve(IconPainter.Shears(Farm.TierColors[0]), IconPainter.Size); }, delegate(Texture2D t) { _shears = t; });
            Art.Paint(delegate { return IconPainter.Halve(IconPainter.LeafBlock(), IconPainter.Size); }, delegate(Texture2D t) { _leaves = t; });
            Fishing.Paint();
        }

        internal static void Register(CastleMinerZGame game)
        {
            Model pick = game.Content.Load<Model>(@"Props\Tools\PickAxe\Model"), knife = game.Content.Load<Model>(@"Props\Weapons\Conventional\Knife\Model");
            SwungToolClass hoe = new SwungToolClass(HoeId, pick, "Essence Hoe", "Left click soil to lay essence on 3x3 blocks. Right click soil to choose the essence.", Farm.TierColors[0], 0.5f);
            hoe.Icon = _hoe;
            hoe.OnUse = delegate(InGameHUD hud) { UseHoe(hud); return false; };     // the essence is used up, not the hoe
            CustomItems.Register(hoe);

            SwungToolClass shears = new SwungToolClass(ShearsId, knife, "Shears", "Cuts leaves and gives them to you as blocks. Never wears out.", Farm.TierColors[0], 1f);
            shears.Icon = _shears;
            shears.BladeScale = 1;
            shears.SwingSeconds = ShearSwing;
            shears.DigsLike = InventoryItemIDs.DiamondAxe;
            shears.DigsOnly = Sickles.IsSoft;
            CustomItems.Register(shears);

            CustomItemClass leaves = new CustomItemClass(LeafBlockId, game.Content.Load<Model>(@"Props\Items\Ore\Model"), "Leaf Block", "Left click to place it. Cut with Shears. You can walk through leaves.",
                MaxStack, new Color(84, 164, 60));
            leaves.Icon = _leaves;
            leaves.OnUse = PlaceLeaves;
            CustomItems.Register(leaves);
            Fishing.Register(game, pick);
        }

        internal static void AddRecipes()
        {
            int ingot = Farm.FirstIngotId;
            FarmRecipes.AddTo("Essence tools", "Hoe and shears", HoeId, 1, FarmRecipes.Of(ingot, 2), FarmRecipes.Of(InventoryItemIDs.Stick, 2));
            FarmRecipes.AddTo("Essence tools", "Hoe and shears", ShearsId, 1, FarmRecipes.Of(ingot, 1), FarmRecipes.Of(InventoryItemIDs.Iron, 2));
            FarmRecipes.AddTo("Farming", "Leaves", (int)InventoryItemIDs.Stick, 1, FarmRecipes.Of(LeafBlockId, LeavesPerStick));
            FarmRecipes.AddTo("Farming", "Leaves", Farm.FertilizedEssenceId, 1, FarmRecipes.Of(LeafBlockId, LeavesPerFertilized), FarmRecipes.Of(Farm.FirstTierEssenceId, 1));
            Fishing.AddRecipes();
        }

        // ---- models ----

        static readonly HeldShape[] Shapes = new HeldShape[10];

        internal static HeldShape ShapeOf(int id) { return Shapes[id - FirstId] ?? (Shapes[id - FirstId] = MakeShape(id)); }

        static HeldShape MakeShape(int id)
        {
            if (id == HoeId) return HeldItems.Tool(HandToolModels.HoeTint, HandToolModels.HoePlain);
            if (id == ShearsId) return HeldItems.Tool(HandToolModels.ShearsTint, HandToolModels.ShearsPlain, 0.20f);
            if (id == LeafBlockId) return HeldItems.Item(null, HandToolModels.LeafBlockPlain);
            if (id < FirstFishId)
            {
                if (id > FirstRodId) return ShapeOf(FirstRodId);
                // It points ahead and only half up, so that its end stays on the screen.
                HeldShape rod = new HeldShape(HandToolModels.RodTint, HandToolModels.RodPlain, new Vector3(-0.75f, 0.25f, 0.55f), new Vector3(-0.7f, -0.2f, -0.6f));
                rod.OnGround = Matrix.CreateScale(0.7f) * Matrix.CreateTranslation(0, -0.25f, 0);
                return rod;
            }
            if (id > FirstFishId) return id < FirstFishId + 3 ? ShapeOf(FirstFishId) : null;
            HeldShape fish = HeldItems.Item(HandToolModels.FishTint, HandToolModels.FishPlain);
            fish.InHand = Matrix.CreateRotationY(0.7f) * fish.InHand;       // its side to the player
            return fish;
        }

        // ---- hoe ----

        static int _essence = -1;       // the tier index picked with a right click, or -1 for the lowest one carried
        static bool _ownPress;          // the current right click picked an essence, so the game must not see it

        internal static int Reach { get { return 1 + Augments.Level(AugmentKind.Tilling); } }

        static InventoryItem.InventoryItemClass EssenceClass(int tier) { return InventoryItem.GetClass((InventoryItemIDs)(Farm.FirstTierEssenceId + tier)); }

        static int Carried(InGameHUD hud, int tier)
        {
            InventoryItem.InventoryItemClass c = EssenceClass(tier);
            return c == null ? 0 : hud.PlayerInventory.CountItems(c);
        }

        /// <summary>The next tier above this one that the player carries, from the lowest again after the highest. -1 if there is none.</summary>
        internal static int NextCarried(int tier, Func<int, int> carried)
        {
            for (int i = 1; i <= Farm.AllTiers; i++)
            {
                int next = (tier + i) % Farm.AllTiers;
                if (carried(next) > 0) return next;
            }
            return -1;
        }

        static int Picked(InGameHUD hud) { return _essence >= 0 ? _essence : NextCarried(-1, delegate(int t) { return Carried(hud, t); }); }

        static void UseHoe(InGameHUD hud)
        {
            if (Gameplay.FarmingIsOff() || !Gameplay.MayUse(hud) || hud.LocalPlayer.Dead) return;
            int tier = Picked(hud);
            if (tier < 0 || Carried(hud, tier) == 0)
            {
                Console.WriteLine(tier < 0 ? "The hoe lays essence that you carry, and you have none." : "You have no " + Farm.TierNames[tier] + " Essence left. Right click soil to pick another one.");
                return;
            }
            IntVector3 soil;
            if (!Gameplay.FindSoil(hud, out soil) || Lay(hud, soil, Reach, tier) == 0) return;
            hud.LocalPlayer.UsingTool = true;       // swings it
            Gameplay.Play("Place");
        }

        /// <summary>Does for each block what a left click with the essence does: one essence for one block, only onto lower farmland, whose essence
        /// comes back. From the middle outward, as long as there is essence. Returns the number of blocks.</summary>
        internal static int Lay(InGameHUD hud, IntVector3 middle, int reach, int tier)
        {
            InventoryItem.InventoryItemClass essence = EssenceClass(tier);
            int laid = 0;
            int[] back = new int[Farm.AllTiers];
            try
            {
                for (int ring = 0; ring <= reach; ring++)
                    for (int z = -ring; z <= ring; z++)
                        for (int x = -ring; x <= ring; x++)
                        {
                            if (Math.Max(Math.Abs(x), Math.Abs(z)) != ring) continue;
                            IntVector3 soil = new IntVector3(middle.X + x, middle.Y, middle.Z + z);
                            if (ring > 0 && !FindTop(ref soil)) continue;
                            int before = CropField.FarmlandTier(soil);
                            if (before >= tier) continue;
                            if (!hud.PlayerInventory.CanConsume(essence, 1)) return laid;
                            if (!CropField.TryEnrich(soil, tier)) continue;
                            if (before >= 0) back[before]++;
                            laid++;
                            hud.PlayerInventory.Consume(essence, 1);
                        }
            }
            finally
            {
                for (int t = 0; t < back.Length; t++)
                {
                    int old = t;
                    if (back[t] > 0) Farm.Guard("Old farmland", delegate { Gameplay.Drop(Gameplay.Make(Farm.FirstTierEssenceId + old, back[old]), middle); });
                }
            }
            return laid;
        }

        /// <summary>The open soil of a column: at the same height, or one step up or down. Soil below other blocks is left alone.</summary>
        static bool FindTop(ref IntVector3 soil)
        {
            for (int i = 0; i < 3; i++)
            {
                IntVector3 at = new IntVector3(soil.X, soil.Y + (i == 2 ? -1 : i), soil.Z);
                if (!CropField.IsLoaded(at) || !IsSoil(at) || BlockTerrain.Instance.GetBlockWithChanges(CropField.Above(at)) != BlockTypeEnum.Empty) continue;
                soil = at;
                return true;
            }
            return false;
        }

        static bool IsSoil(IntVector3 at)
        {
            BlockTypeEnum type = BlockTerrain.Instance.GetBlockWithChanges(at);
            return type == BlockTypeEnum.Dirt || type == BlockTypeEnum.Grass;
        }

        /// <summary>After Gameplay's own patch, which takes the clicks on crops and machines away.</summary>
        [HarmonyPatch(typeof(CastleMinerZControllerMapping), "ProcessInput")]
        [HarmonyPriority(Priority.Low)]
        static class PickPatch
        {
            static void Postfix(CastleMinerZControllerMapping __instance)
            {
                if (!CropField.Active) { _ownPress = false; return; }
                if (_ownPress || __instance.Activate.Pressed || __instance.Shoulder.Pressed) Run(__instance);
            }

            static void Run(CastleMinerZControllerMapping c) { Farm.Guard("Hoe", delegate { RightClick(c); }); }
        }

        static void RightClick(CastleMinerZControllerMapping c)
        {
            InGameHUD hud = InGameHUD.Instance;
            if (!Gameplay.IsPlaying(CastleMinerZGame.Instance, hud) || !IsHoe(hud.ActiveInventoryItem)) { _ownPress = false; return; }
            bool pressed = c.Activate.Pressed || c.Shoulder.Pressed;
            if (pressed)
            {
                // Doors, crates and the like still open.
                ConstructionProbeClass probe = hud.ConstructionProbe;
                _ownPress = !probe._collides || IsSoil(probe._worldIndex);
                if (_ownPress)
                {
                    int next = NextCarried(Picked(hud), delegate(int t) { return Carried(hud, t); });
                    if (next >= 0) { _essence = next; Gameplay.Play("Click"); }
                }
            }
            if (!_ownPress) return;
            bool down = pressed || c.Activate.Held || c.Shoulder.Held;
            c.Activate = new Trigger();
            c.Shoulder = new Trigger();
            if (!down) _ownPress = false;
        }

        static bool IsHoe(InventoryItem item) { return item != null && (int)item.ItemClass.ID == HoeId; }

        // ---- shears and leaves ----

        /// <summary>The game gives nothing for leaves. Its own check of what may be dug comes after ours, so ours is the same.</summary>
        [HarmonyPatch(typeof(InGameHUD), "Dig")]
        static class ShearPatch
        {
            static void Prefix(InGameHUD __instance, InventoryItem tool, bool effective, out bool __state)
            {
                bool cuts = false;
                if (effective && CropField.Active && tool != null && (int)tool.ItemClass.ID == ShearsId)
                    Farm.Guard("Shears", delegate
                    {
                        ConstructionProbeClass probe = __instance.ConstructionProbe;
                        cuts = !__instance.LocalPlayer.FinalSaveRegistered && probe._collides && Sickles.IsSoft(InGameHUD.GetBlock(probe._worldIndex)) && BlockTerrain.Instance.OkayToBuildHere(probe._worldIndex);
                    });
                __state = cuts;
            }

            static void Postfix(InGameHUD __instance, bool __state)
            {
                if (__state) Farm.Guard("Shears", delegate { Gameplay.DropAt(Gameplay.Make(LeafBlockId, 1), IntVector3.ToVector3(__instance.ConstructionProbe._worldIndex) + new Vector3(0.5f)); });
            }
        }

        /// <summary>Lets the game build with all of its own checks, but leaves, for which it has no item. It must not get a class of its own: the game
        /// would then give that item for leaves dug with anything.</summary>
        sealed class LeafBuilder : BlockInventoryItem
        {
            public bool Placed;
            public LeafBuilder() : base((BlockInventoryItemClass)InventoryItem.GetClass(InventoryItemIDs.DirtBlock), 1) { }
            public override BlockTypeEnum GetConstructedBlockType(BlockFace face, IntVector3 position) { return BlockTypeEnum.Leaves; }

            public override void AlterBlock(Player player, IntVector3 addSpot, BlockFace inFace)
            {
                base.AlterBlock(player, addSpot, inFace);
                Placed = true;
            }
        }

        /// <summary>True if one was placed; the caller consumes it.</summary>
        static bool PlaceLeaves(InGameHUD hud)
        {
            if (Gameplay.FarmingIsOff() || !Gameplay.MayUse(hud) || !hud.ConstructionProbe.AbleToBuild) return false;
            LeafBuilder builder = new LeafBuilder();
            hud.Build(builder);
            return builder.Placed;
        }

        // ---- on-screen text ----

        static string _hoeText;
        static int _textTier = -2, _textCount, _textReach;

        static string HoeText(InGameHUD hud)
        {
            int tier = Picked(hud), count = tier < 0 ? 0 : Carried(hud, tier), wide = Reach * 2 + 1;
            if (_hoeText != null && tier == _textTier && count == _textCount && wide == _textReach) return _hoeText;
            _textTier = tier; _textCount = count; _textReach = wide;
            return _hoeText = tier < 0 ? "No essence to lay" : Farm.TierNames[tier] + " Essence: " + count + ", " + wide + "x" + wide;
        }

        [HarmonyPatch(typeof(InGameHUD), "OnDraw")]
        static class TextPatch
        {
            static void Postfix(InGameHUD __instance, SpriteBatch spriteBatch, bool ____hideUI)
            {
                if (!CropField.Active || ____hideUI || !IsHoe(__instance.ActiveInventoryItem) && !Fishing.HasText) return;
                Run(__instance, spriteBatch);
            }

            static void Run(InGameHUD hud, SpriteBatch batch)
            {
                Farm.Guard("Hand tool text", delegate
                {
                    if (!Gameplay.IsPlaying(CastleMinerZGame.Instance, hud)) return;
                    Color color = Color.White;
                    // Text about devices can have several lines, and a hoe does nothing to them.
                    if (IsHoe(hud.ActiveInventoryItem) && Devices.LookedAt(hud) != null) return;
                    Write(batch, IsHoe(hud.ActiveInventoryItem) ? HoeText(hud) : Fishing.Text(out color), color);
                });
            }
        }

        /// <summary>One line, below the text about crops.</summary>
        static void Write(SpriteBatch batch, string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            SpriteFont font = CastleMinerZGame.Instance._medFont;
            float scale = Screen.Adjuster.ScaleFactor.Y;
            Rectangle screen = Screen.Adjuster.ScreenRect;
            Vector2 at = new Vector2((int)(screen.Center.X - font.MeasureString(text).X * scale / 2), (int)(screen.Center.Y + 40 * scale + font.LineSpacing * scale));
            batch.Begin();
            try { DrawingTools.DrawOutlinedText(batch, font, text, at, color, Color.Black, 1, scale, 0f, Vector2.Zero); }
            finally { batch.End(); }
        }
    }
}

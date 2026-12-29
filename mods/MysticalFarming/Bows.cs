using System;
using System.Runtime.CompilerServices;
using System.Text;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Kinds are part of the item IDs: never renumber.</summary>
    public enum BowKind { Bow, Crossbow }

    /// <summary>Part of the item IDs: never renumber.</summary>
    public enum ArrowKind { Plain, Essence, Explosive }

    /// <summary>
    /// A bow and a crossbow in every tier. A bow is drawn while left click is held and shoots when it is released. A crossbow loads by itself
    /// while it is held and shoots with a click. An arrow leaves the inventory only when it flies, so nothing about it has to be saved with the weapon.
    /// </summary>
    public static class Bows
    {
        public const int FirstBowId = 1576;     // + kind * 6 + tier index
        public const int FirstArrowId = 1588;   // + ArrowKind
        public const int Tiers = Farm.AllTiers;

        // By kind, then tier. With reloading, the essence rifles do about 4, 11, 25, 53, 102 and 190 a second. These do 15 to 35% less with plain arrows.
        public static readonly float[][] Damage = { new[] { 4f, 9f, 18f, 36f, 62f, 100f }, new[] { 8f, 18f, 36f, 70f, 115f, 180f } };
        public static readonly double[] DrawSeconds = { 1.0, 0.95, 0.85, 0.80, 0.70, 0.60 };
        public static readonly double[] LoadSeconds = { 2.1, 2.0, 1.9, 1.8, 1.6, 1.4 };
        public const double BetweenShots = 0.15;    // from the release of a bow until it can be drawn again
        public const float LeastDraw = 0.15f;       // less than this does not shoot
        public const float SlowestArrow = 14f, FastestArrow = 48f, BoltSpeed = 95f;     // blocks a second
        public const float ArrowGravity = 14f, BoltGravity = 6f;

        public static readonly string[] ArrowNames = { "Arrow", "Essence Arrow", "Explosive Arrow" };
        public static readonly Color[] ArrowColors = { new Color(205, 210, 220), new Color(120, 230, 60), new Color(255, 110, 50) };
        public static readonly float[] ArrowDamage = { 1f, 1.25f, 1.25f };
        public const int ArrowStack = 100;

        const int BowIngots = 3, CrossbowIngots = 4, WeaponEssence = 4, BowSticks = 6, CrossbowIron = 6;

        static readonly Texture2D[] BowIcons = new Texture2D[2 * Tiers], ArrowIcons = new Texture2D[3];

        public static int Id(BowKind kind, int tier) { return FirstBowId + (int)kind * Tiers + tier; }
        public static int ArrowId(ArrowKind kind) { return FirstArrowId + (int)kind; }

        public static bool Find(InventoryItem.InventoryItemClass item, out BowKind kind, out int tier)
        {
            int n = item == null ? -1 : (int)item.ID - FirstBowId;
            kind = (BowKind)(n / Tiers);
            tier = n % Tiers;
            return n >= 0 && n < 2 * Tiers;
        }

        /// <summary>Part of the full damage, by how far the bow is drawn. Many short shots do less than one long one.</summary>
        internal static float Strength(float draw) { return 0.2f * draw + 0.8f * draw * draw; }

        internal static float Speed(float draw) { return MathHelper.Lerp(SlowestArrow, FastestArrow, draw); }

        // ---- items ----

        /// <summary>Call before Art.Build.</summary>
        public static void PaintIcons()
        {
            for (int i = 0; i < BowIcons.Length; i++)
            {
                int n = i;
                Art.Paint(delegate { return BowShapes.Icon((BowKind)(n / Tiers), Farm.TierColors[n % Tiers]); }, delegate(Texture2D made) { BowIcons[n] = made; });
            }
            for (int i = 0; i < ArrowIcons.Length; i++)
            {
                int n = i;
                Art.Paint(delegate { return BowShapes.ArrowIcon((ArrowKind)n); }, delegate(Texture2D made) { ArrowIcons[n] = made; });
            }
        }

        public static void Register(CastleMinerZGame game)
        {
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            for (int tier = 0; tier < Tiers; tier++)
                for (int k = 0; k < 2; k++)
                {
                    BowClass bow = new BowClass((BowKind)k, tier, lump);
                    bow.Icon = BowIcons[k * Tiers + tier];
                    CustomItems.Register(bow);
                }
            string[] texts =
            {
                "For bows and crossbows. Walk over it to pick it up again. May break when it hits a monster.",
                "Hits harder than a plain arrow, and never breaks.",
                "Hits every monster near the place it strikes. Leaves blocks alone, but sets off TNT and C4."
            };
            for (int k = 0; k < texts.Length; k++)
            {
                ArrowClass arrow = new ArrowClass((ArrowKind)k, lump, texts[k]);
                arrow.Icon = ArrowIcons[k];
                CustomItems.Register(arrow);
            }
        }

        /// <summary>Call after every other recipe. A tier without its ingot gets no recipes.</summary>
        public static void AddRecipes()
        {
            for (int k = 0; k < 2; k++)
                for (int tier = 0; tier < Tiers; tier++)
                {
                    int ingot = Farm.FirstIngotId + tier, essence = Farm.FirstTierEssenceId + tier, made = Id((BowKind)k, tier);
                    if (InventoryItem.GetClass((InventoryItemIDs)ingot) == null || InventoryItem.GetClass((InventoryItemIDs)essence) == null) continue;
                    FarmRecipes.AddTo("Essence tools", k == 0 ? "Bows" : "Crossbows", made, 1, FarmRecipes.Of(ingot, k == 0 ? BowIngots : CrossbowIngots), FarmRecipes.Of(essence, WeaponEssence),
                        tier > 0 ? FarmRecipes.Of(made - 1, 1) : k == 0 ? FarmRecipes.Of(InventoryItemIDs.Stick, BowSticks) : FarmRecipes.Of(InventoryItemIDs.Iron, CrossbowIron));
                }
            int plain = ArrowId(ArrowKind.Plain);
            FarmRecipes.AddTo("Essence tools", "Arrows", plain, 8, FarmRecipes.Of(InventoryItemIDs.Stick, 2), FarmRecipes.Of(InventoryItemIDs.RockBlock, 2));
            FarmRecipes.AddTo("Essence tools", "Arrows", ArrowId(ArrowKind.Essence), 8, FarmRecipes.Of(plain, 8), FarmRecipes.Of(Farm.FirstTierEssenceId, 1));
            FarmRecipes.AddTo("Essence tools", "Arrows", ArrowId(ArrowKind.Explosive), 4, FarmRecipes.Of(plain, 4), FarmRecipes.Of(InventoryItemIDs.ExplosivePowder, 1));
        }

        internal sealed class BowClass : CustomItemClass
        {
            public readonly BowKind Kind;
            public readonly int Tier;

            public BowClass(BowKind kind, int tier, Model model)
                : base(Id(kind, tier), model, Farm.TierNames[tier] + (kind == BowKind.Bow ? " Bow" : " Crossbow"),
                    kind == BowKind.Bow ? "Hold left click to draw it, let go to shoot. " + Damage[0][tier] + " damage when fully drawn. R changes the arrow."
                        : "Shoots fast and straight for " + Damage[1][tier] + " damage, but loads slowly. R changes the arrow.", 1, Farm.TierColors[tier])
            {
                Kind = kind;
                Tier = tier;
                _playerMode = PlayerMode.Pick;
                EnemyDamage = Damage[(int)kind][tier];
                EnemyDamageType = DamageType.BULLET;        // aliens and skeletons shrug off most of what the game calls piercing
                OnUse = delegate { return false; };         // so that it neither digs nor hits; InputPatch does the rest
            }

            public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
            {
                return use == ItemUse.UI ? base.CreateEntity(use, attachedToLocalPlayer) : new BowEntity(_model, use, attachedToLocalPlayer, Kind, Tier);
            }
        }

        sealed class ArrowClass : CustomItemClass
        {
            readonly ArrowKind _kind;

            public ArrowClass(ArrowKind kind, Model model, string text) : base(ArrowId(kind), model, ArrowNames[(int)kind], text, ArrowStack, ArrowColors[(int)kind])
            {
                _kind = kind;
                _playerMode = PlayerMode.Pick;
            }

            public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
            {
                return use == ItemUse.UI ? base.CreateEntity(use, attachedToLocalPlayer) : new HeldEntity(_model, use, attachedToLocalPlayer, BowShapes.Arrow(_kind), ToolColor);
            }
        }

        // ---- shooting ----

        /// <summary>How far a crossbow is loaded, 0 to 1. Not saved: no arrow is in it before the shot.</summary>
        sealed class Load { public float Part; }
        static readonly ConditionalWeakTable<InventoryItem, Load> _loads = new ConditionalWeakTable<InventoryItem, Load>();

        static InventoryItem _held;
        static ArrowKind _chosen;
        static float _draw;         // 0 to 1
        static double _wait;        // seconds until the next draw
        static bool _pressed;       // left click went down while this bow was held, and has not been used yet
        static bool _drawing;
        static int _idle;           // updates since the last input: a menu is open

        /// <summary>For the model in the hand: how far the string is drawn, and which arrow lies on it (null for none).</summary>
        internal static float Pull(BowKind kind, out ArrowKind? arrow)
        {
            arrow = null;
            BowKind held;
            int tier;
            if (_held == null || !Find(_held.ItemClass, out held, out tier) || held != kind) return 0;
            float pull = kind == BowKind.Bow ? _draw : _loads.GetOrCreateValue(_held).Part;
            if (kind == BowKind.Bow ? _drawing : pull >= 1) arrow = _chosen;
            return pull;
        }

        internal static void Forget()
        {
            _held = null;
            _draw = 0;
            _wait = 0;
            _pressed = _drawing = false;
        }

        /// <summary>Once for every update of the world.</summary>
        internal static void Tick(float seconds)
        {
            if (_wait > 0) _wait -= seconds;
            // Letting go in a menu must not shoot.
            if (++_idle > 2) { _pressed = _drawing = false; }
            if (_drawing)
            {
                BowKind kind;
                int tier;
                if (Find(_held.ItemClass, out kind, out tier)) _draw = Math.Min(1, _draw + seconds / (float)DrawSeconds[tier]);
            }
            else _draw = Math.Max(0, _draw - seconds * 12);
            if (_idle > 2 || _held == null) return;
            BowKind k;
            int t;
            if (!Find(_held.ItemClass, out k, out t) || k != BowKind.Crossbow) return;
            Load load = _loads.GetOrCreateValue(_held);
            if (load.Part >= 1 || !_hasArrow) return;
            load.Part = Math.Min(1, load.Part + seconds / (float)LoadSeconds[t]);
            if (load.Part >= 1) Gameplay.Play("Click");
        }

        static bool _hasArrow;
        static int _told = Environment.TickCount - 10000;     // when the player last heard why nothing flies

        /// <summary>The chosen arrow, or the first kind there is. Null = none. With endless resources there is always one.</summary>
        internal static ArrowKind? NextArrow(Func<ArrowKind, int> count, ArrowKind chosen, bool endless)
        {
            if (endless || count(chosen) > 0) return chosen;
            for (int k = 0; k < ArrowNames.Length; k++)
                if (count((ArrowKind)k) > 0) return (ArrowKind)k;
            return null;
        }

        /// <summary>The next kind after this one that there is.</summary>
        internal static ArrowKind Change(Func<ArrowKind, int> count, ArrowKind chosen, bool endless)
        {
            for (int i = 1; i < ArrowNames.Length; i++)
            {
                ArrowKind next = (ArrowKind)(((int)chosen + i) % ArrowNames.Length);
                if (endless || count(next) > 0) return next;
            }
            return chosen;
        }

        static int Count(PlayerInventory inventory, ArrowKind kind) { return inventory.CountItems(InventoryItem.GetClass((InventoryItemIDs)ArrowId(kind))); }

        internal static void Input(InGameHUD hud, bool pressed, bool held, bool reload)
        {
            BowKind kind = BowKind.Bow;
            int tier = 0;
            InventoryItem item = hud.ActiveInventoryItem;
            if (item == null || hud.LocalPlayer.Dead || hud.LocalPlayer.FinalSaveRegistered || !Find(item.ItemClass, out kind, out tier))
            {
                if (_held != null) Forget();
                return;
            }
            _idle = 0;
            if (!ReferenceEquals(item, _held))
            {
                Forget();
                _held = item;
            }

            PlayerInventory inventory = hud.PlayerInventory;
            bool endless = CastleMinerZGame.Instance.InfiniteResourceMode;
            Func<ArrowKind, int> count = delegate(ArrowKind k) { return Count(inventory, k); };
            if (reload)
            {
                ArrowKind next = Change(count, _chosen, endless);
                if (next != _chosen) Gameplay.Play("Click");
                _chosen = next;
            }
            ArrowKind? arrow = NextArrow(count, _chosen, endless);
            _hasArrow = arrow != null && CropField.Active;
            if (arrow != null) _chosen = arrow.Value;
            if (pressed)
            {
                _pressed = _hasArrow;
                if (!_hasArrow && unchecked(Environment.TickCount - _told) > 3000)
                {
                    _told = Environment.TickCount;
                    Console.WriteLine(CropField.Active ? "You have no arrows." : "Bows only shoot in a saved single-player world.");
                }
            }

            if (kind == BowKind.Crossbow)
            {
                Load load = _loads.GetOrCreateValue(item);
                if (_pressed && _hasArrow && load.Part >= 1)
                {
                    load.Part = 0;
                    Shoot(hud, (BowClass)item.ItemClass, _chosen, 1, endless);
                }
                _pressed = false;
                return;
            }

            if (_drawing && !_hasArrow) _drawing = false;
            if (held)
            {
                if (!_pressed || _wait > 0 || _drawing) return;
                _pressed = false;
                _drawing = true;
                _draw = 0;
                return;
            }
            _pressed = false;
            if (!_drawing) return;
            _drawing = false;
            if (_draw < LeastDraw) return;
            _wait = BetweenShots;
            Shoot(hud, (BowClass)item.ItemClass, _chosen, _draw, endless);
        }

        static void Shoot(InGameHUD hud, BowClass bow, ArrowKind kind, float draw, bool endless)
        {
            Matrix eye = hud.LocalPlayer.FPSCamera.LocalToWorld;
            bool bolt = bow.Kind == BowKind.Crossbow;
            FlyingArrow arrow = new FlyingArrow();
            arrow.Kind = kind;
            arrow.Bow = bow;
            arrow.Damage = Damage[(int)bow.Kind][bow.Tier] * ArrowDamage[(int)kind] * (bolt ? 1 : Strength(draw));
            arrow.Position = eye.Translation;
            arrow.Velocity = Vector3.Normalize(eye.Forward) * (bolt ? BoltSpeed : Speed(draw));
            arrow.Gravity = bolt ? BoltGravity : ArrowGravity;
            arrow.Shift = eye.Right * 0.12f - eye.Up * 0.10f;
            arrow.Free = endless;
            // The arrow flies first and is paid for then, so that no error can take it away. If it cannot be paid for, it is gone again.
            Arrows.Add(arrow);
            bool paid = false;
            try { paid = hud.PlayerInventory.Consume(InventoryItem.GetClass((InventoryItemIDs)ArrowId(kind)), 1); }
            finally { if (!paid) Arrows.Remove(arrow); }
            if (!paid) return;
            CastleMinerZGame.Instance.PlayerStats.GetItemStats(bow.ID).Used++;
            Gameplay.Play("arrow");
            if (bolt) hud.LocalPlayer.ApplyRecoil(DNA.Angle.FromDegrees(3f));
        }

        // ---- patches ----

        /// <summary>The game gives its input to the held item here, and only while no menu is open. That is what a release needs to be told from a click elsewhere.</summary>
        [HarmonyPatch(typeof(InGameHUD), "OnPlayerInput")]
        static class InputPatch
        {
            static void Postfix(InGameHUD __instance)
            {
                InventoryItem item = __instance.ActiveInventoryItem;
                if (_held != null || item != null && item.ItemClass is BowClass) Run(__instance);
            }

            static void Run(InGameHUD hud)
            {
                Farm.Guard("Bows", delegate
                {
                    CastleMinerZControllerMapping c = CastleMinerZGame.Instance._controllerMapping;
                    Input(hud, c.Use.Pressed, c.Use.Held, c.Reload.Pressed);
                });
            }
        }

        /// <summary>The arrows, in the place where the game shows the bullets of a gun.</summary>
        [HarmonyPatch(typeof(InventoryItem), "GetDisplayText")]
        static class TextPatch
        {
            static void Postfix(InventoryItem __instance, StringBuilder builder)
            {
                BowClass bow = __instance.ItemClass as BowClass;
                if (bow != null) Write(__instance, bow, builder);
            }

            static void Write(InventoryItem item, BowClass bow, StringBuilder builder)
            {
                Farm.Guard("Text of a bow", delegate
                {
                    InGameHUD hud = InGameHUD.Instance;
                    if (hud == null || hud.PlayerInventory == null) return;
                    builder.Append("  ").Append(ArrowNames[(int)_chosen]).Append(": ").Append(Count(hud.PlayerInventory, _chosen));
                    if (bow.Kind == BowKind.Crossbow && _hasArrow && ReferenceEquals(_held, item)) builder.Append(_loads.GetOrCreateValue(item).Part >= 1 ? " - loaded" : " - loading");
                });
            }
        }
    }
}

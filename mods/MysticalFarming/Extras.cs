using System;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Sickles, paxels, essence coal, essence apples and the crop analyzer: everything with item IDs 1600 to 1649.</summary>
    static class Extras
    {
        internal static void Paint() { Sickles.Paint(); EssenceCoal.Paint(); Apples.Paint(); Analyzer.Paint(); }

        internal static void Register(CastleMinerZGame game)
        {
            Sickles.Register(game);
            EssenceCoal.Register(game);
            Apples.Register(game);
            Analyzer.Register(game);
        }

        internal static void AddRecipes() { Sickles.AddRecipes(); EssenceCoal.AddRecipes(); Apples.AddRecipes(); Analyzer.AddRecipes(); }
    }

    /// <summary>Coal soaked with essence. The machines burn it longer than coal.</summary>
    public static class EssenceCoal
    {
        public const int FirstId = 1620, Tiers = 6;     // + tier index
        public const int PerCraft = 4;                  // pieces made better by one essence
        static readonly int[] Worth = { 2, 4, 8, 16, 32, 64 };
        static readonly Texture2D[] Icons = new Texture2D[Tiers];

        /// <summary>For machines: how many pieces of coal an item burns as long as. 1 for coal, 0 for anything that is no fuel.</summary>
        public static int CoalsIn(int itemId)
        {
            if (itemId == (int)InventoryItemIDs.Coal) return 1;
            int tier = itemId - FirstId;
            return itemId == Insanium.CoalId ? Insanium.CoalWorth : tier >= 0 && tier < Tiers ? Worth[tier] : 0;
        }

        internal static void Paint()
        {
            for (int i = 0; i < Tiers; i++)
            {
                int tier = i;
                Art.Paint(delegate { return IconPainter.EssenceCoal(Farm.TierColors[tier]); }, delegate(Texture2D t) { Icons[tier] = t; });
            }
        }

        internal static void Register(CastleMinerZGame game)
        {
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            for (int tier = 0; tier < Tiers; tier++)
                FarmItems.Add(lump, FirstId + tier, Farm.TierNames[tier] + " Coal", "Fuel for machines. Burns as long as " + Worth[tier] + " coal.",
                    Color.Lerp(Farm.TierColors[tier], Color.Black, 0.5f), Icons[tier], null);
        }

        internal static void AddRecipes()
        {
            for (int tier = 0; tier < Tiers; tier++)
                if (InventoryItem.GetClass((InventoryItemIDs)Extra.Essence(tier)) != null)
                    FarmRecipes.AddTo("Farming", "Essence Coal", FirstId + tier, PerCraft, FarmRecipes.Of(Extra.Essence(tier), 1),
                        tier == 0 ? FarmRecipes.Of(InventoryItemIDs.Coal, PerCraft) : FarmRecipes.Of(FirstId + tier - 1, PerCraft));
        }
    }

    static class Extra
    {
        /// <summary>The essence of a tier index, also of the awakened one.</summary>
        internal static int Essence(int tier) { return Farm.FirstTierEssenceId + tier; }
    }

    /// <summary>
    /// Essence apples. The game heals the player only after three seconds without a hit, so an apple is for fights:
    /// it heals a part at once and goes on healing while the hits come in, and keeps the stamina up.
    /// </summary>
    public static class Apples
    {
        public const int FirstId = 1630, Tiers = 6;     // + tier index
        public const int PerCraft = 2;
        const int MaxStack = 64;
        const double EatSeconds = 1;                    // between two apples

        /// <summary>Shares of the full health: at once, and for each second after that.</summary>
        public static readonly float[] AtOnce = { 0.10f, 0.15f, 0.20f, 0.30f, 0.40f, 0.50f, 0.70f }, PerSecond = { 0.04f, 0.06f, 0.08f, 0.11f, 0.14f, 0.20f, 0.28f };
        public static readonly double[] Seconds = { 8, 10, 12, 15, 20, 30, 45 };      // the last one of all is the Insanium Apple
        const float StaminaPerSecond = 0.25f;           // as fast as the game's own

        static readonly Texture2D[] Icons = new Texture2D[Tiers + 1];
        static int _tier;
        static Texture2D _eaten;                        // its icon: fish work in the same way
        static double _left;                            // seconds; 0 = no apple works now
        static WorldInfo _world;

        internal static void Paint()
        {
            for (int i = 0; i < Tiers; i++)
            {
                int tier = i;
                Art.Paint(delegate { return IconPainter.Apple(Farm.TierColors[tier]); }, delegate(Texture2D t) { Icons[tier] = t; });
            }
            Insanium.Small(delegate { return IconPainter.Apple(Insanium.Color); }, delegate(Texture2D t) { Icons[Tiers] = t; });
        }

        sealed class AppleClass : CustomItemClass
        {
            public AppleClass(int id, Model model, string name, string description, Color color) : base(id, model, name, description, MaxStack, color)
            {
                _coolDownTime = TimeSpan.FromSeconds(EatSeconds);
            }
        }

        internal static void Register(CastleMinerZGame game)
        {
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            for (int i = 0; i <= Tiers; i++)
            {
                int tier = i;
                AppleClass apple = new AppleClass(tier == Tiers ? Insanium.AppleId : FirstId + tier, lump, (tier == Tiers ? Insanium.Name : Farm.TierNames[tier]) + " Apple",
                    "Left click to eat. Heals " + Percent(AtOnce[tier]) + ", then " + Percent(PerSecond[tier]) + " a second for " + Seconds[tier] + " s, even in a fight.", tier == Tiers ? Insanium.Color : Farm.TierColors[tier]);
                apple.Icon = Icons[tier];
                apple.OnUse = delegate(InGameHUD hud) { return Eat(hud, tier, Icons[tier]); };
                CustomItems.Register(apple);
            }
        }

        internal static string Percent(float share) { return Math.Round(share * 100) + "%"; }

        internal static void AddRecipes()
        {
            for (int tier = 0; tier < Tiers; tier++)
                if (InventoryItem.GetClass((InventoryItemIDs)Extra.Essence(tier)) != null)
                    FarmRecipes.AddTo("Farming", "Apples", FirstId + tier, PerCraft, FarmRecipes.Of(Extra.Essence(tier), 2),
                        tier == 0 ? FarmRecipes.Of(Farm.FertilizedEssenceId, 1) : FarmRecipes.Of(FirstId + tier - 1, PerCraft));
        }

        /// <summary>True if it was eaten; the caller consumes it. While an apple works, only one that is better or a nearly finished one can be followed.</summary>
        internal static bool Eat(InGameHUD hud, int tier, Texture2D icon)
        {
            if (Gameplay.FarmingIsOff() || hud.LocalPlayer.Dead || hud.LocalPlayer.FinalSaveRegistered) return false;
            Forget(hud);
            if (!MayEat(tier, _tier, _left)) return false;
            hud.PlayerHealth = Math.Min(1, hud.PlayerHealth + AtOnce[tier]);
            _tier = tier;
            _eaten = icon;
            _left = Seconds[tier];
            _world = CastleMinerZGame.Instance.CurrentWorld;
            Gameplay.Play("Place");
            return true;
        }

        internal static bool MayEat(int tier, int working, double left) { return left <= 2 || tier > working; }

        /// <summary>An apple stops at death and when another world is entered.</summary>
        static void Forget(InGameHUD hud)
        {
            if (hud.LocalPlayer.Dead || _world != CastleMinerZGame.Instance.CurrentWorld || !CropField.Active) _left = 0;
        }

        static void Heal(InGameHUD hud, double seconds)
        {
            Forget(hud);
            if (_left <= 0) return;
            seconds = Math.Min(seconds, _left);
            _left -= seconds;
            hud.PlayerHealth = Math.Min(1, hud.PlayerHealth + PerSecond[_tier] * (float)seconds);
            hud.PlayerStamina = Math.Min(1, hud.PlayerStamina + StaminaPerSecond * (float)seconds);
        }

        [HarmonyPatch(typeof(InGameHUD), "OnUpdate")]
        static class HealPatch
        {
            static void Postfix(InGameHUD __instance, GameTime gameTime)
            {
                if (_left > 0) Run(__instance, gameTime);
            }

            static void Run(InGameHUD hud, GameTime time) { Farm.Guard("Apple", delegate { Heal(hud, time.ElapsedGameTime.TotalSeconds); }); }
        }

        /// <summary>The apple that works now and its seconds, under the bars at the top of the screen.</summary>
        /// <summary>Where the apple, or the brews to the right of it, are drawn: under the game's bars, or in the middle of the top edge if another mod has moved those.</summary>
        internal static Vector2 Row(int brews)
        {
            const int apple = 84, brew = 46;        // widths, with the time beside or under the icon
            float scale = Screen.Adjuster.ScaleFactor.Y;
            Rectangle screen = Screen.Adjuster.ScreenRect;
            float x = brews == 0 ? -36 : 60;
            if (PlayerHud.Replaced) x = ((Works ? apple : 0) + ElementBrews.Count * brew) / -2f + (brews > 0 && Works ? apple : 0);
            return new Vector2((int)(screen.Center.X + x * scale), screen.Top + (PlayerHud.Replaced ? 8 : 62) * scale);
        }

        internal static void Draw(SpriteBatch batch)
        {
            if (_left <= 0 || _eaten == null || _eaten.IsDisposed) return;
            CastleMinerZGame game = CastleMinerZGame.Instance;
            float scale = Screen.Adjuster.ScaleFactor.Y;
            int size = (int)(36 * scale);
            Vector2 at = Row(0);
            batch.Draw(_eaten, new Rectangle((int)at.X, (int)at.Y, size, size), Color.White);
            DNA.Drawing.DrawingTools.DrawOutlinedText(batch, game._smallFont, Math.Ceiling(_left).ToString("0") + " s", at + new Vector2(size + 4 * scale, size * 0.2f),
                Color.LightGreen, Color.Black, 1, scale, 0f, Vector2.Zero);
        }

        internal static bool Works { get { return _left > 0; } }
        internal static float HealsNow { get { return _left > 0 ? PerSecond[_tier] : 0; } }
    }
}

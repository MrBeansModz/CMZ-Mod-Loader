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
    /// <summary>The items of the elemental crops: agglomeratios, brews and honey, item IDs 1680 to 1690. The order is that of the crops from 50 on and is in save files.</summary>
    static class Elements
    {
        public const int FirstCrop = 50, Kinds = 5;
        public const int Air = 0, Earth = 1, Fire = 2, Water = 3, Nature = 4, Honey = 5;
        public const int FirstMixId = 1680, FirstBrewId = 1685, HoneyId = 1690;
        const int MixesMade = 2, BrewsMade = 2, HoneyMade = 2, MaxStack = 64;
        const double DrinkSeconds = 1;

        static readonly string[] Names = { "Air", "Earth", "Fire", "Water", "Nature" };
        static readonly string[] Effects =
        {
            "Jump " + Augments.All[(int)AugmentKind.JumpBoost].Values[ElementBrews.AirJump - 1] + " higher and fall slowly",
            "Take " + Math.Round(ElementBrews.EarthShield * 100) + "% less damage",
            "Lava does no damage",
            "Use " + Augments.All[(int)AugmentKind.Endurance].Values[ElementBrews.WaterEndurance - 1] + " less stamina, breathe and swim well in water",
            "Heal " + Math.Round(ElementBrews.NatureHealing * 100) + "% a second, even in a fight"
        };

        internal static readonly string[] GuidePage =
        {
            "8  Elements and brews", "Mix an agglomeratio for the first seeds. After that the essence makes it.", "Agglomeratio, sand and essence make brews: air, earth, fire, water, nature.",
            "All five can work at once, " + ElementBrews.Seconds / 60 + " minutes each. A second one adds its time, up to " + ElementBrews.Most / 60 + " minutes.",
            "Honey makes every brew that works last " + ElementBrews.HoneySeconds / 60 + " minutes longer.", "Of a brew and an augment only the stronger counts."
        };

        static readonly Texture2D[] Mixes = new Texture2D[Kinds];
        internal static readonly Texture2D[] Brews = new Texture2D[Kinds];
        static Texture2D _honey;

        static CropDef Crop(int kind) { return Farm.CropAt(FirstCrop + kind); }

        internal static void Paint()
        {
            for (int i = 0; i < Kinds; i++)
            {
                int kind = i;
                Art.Paint(delegate { return IconPainter.Halve(IconPainter.Agglomeratio(kind), 128); }, delegate(Texture2D t) { Mixes[kind] = t; });
                Art.Paint(delegate { return IconPainter.Halve(IconPainter.Brew(kind), 128); }, delegate(Texture2D t) { Brews[kind] = t; });
            }
            Art.Paint(delegate { return IconPainter.Halve(IconPainter.HoneyJar(), 128); }, delegate(Texture2D t) { _honey = t; });
        }

        sealed class DrinkClass : CustomItemClass
        {
            public DrinkClass(int id, Model model, string name, string description, Color color) : base(id, model, name, description, MaxStack, color)
            {
                _coolDownTime = TimeSpan.FromSeconds(DrinkSeconds);
            }
        }

        internal static void Register(CastleMinerZGame game)
        {
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            for (int i = 0; i < Kinds; i++)
            {
                int kind = i;
                FarmItems.Add(lump, FirstMixId + kind, Names[kind] + " Agglomeratio", "Mixed materials. Makes " + Names[kind] + " Seeds and brews.", Crop(kind).Color, Mixes[kind], null);
                Drink(lump, FirstBrewId + kind, Names[kind] + " Brew", "Left click to drink. " + Effects[kind] + " for " + ElementBrews.Seconds / 60 + " min.", Crop(kind).Color, Brews[kind],
                    delegate { return ElementBrews.TryDrink(kind); });
            }
            Drink(lump, HoneyId, "Honey", "Left click to eat. Every brew that works now lasts " + ElementBrews.HoneySeconds / 60 + " min longer.", Crop(Honey).Color, _honey, ElementBrews.TryHoney);
        }

        static void Drink(Model model, int id, string name, string text, Color color, Texture2D icon, Func<bool> drink)
        {
            DrinkClass item = new DrinkClass(id, model, name, text, color);
            item.Icon = icon;
            item.OnUse = delegate(InGameHUD hud)
            {
                if (Gameplay.FarmingIsOff() || !Armor.Active || hud.LocalPlayer.Dead || hud.LocalPlayer.FinalSaveRegistered || !drink()) return false;
                Gameplay.Play("Place");
                return true;
            };
            CustomItems.Register(item);
        }

        internal static void AddRecipes()
        {
            Mix(Air, FarmRecipes.Of(InventoryItemIDs.Snow, 4), FarmRecipes.Of(InventoryItemIDs.Stick, 8));
            Mix(Earth, FarmRecipes.Of(InventoryItemIDs.DirtBlock, 8), FarmRecipes.Of(InventoryItemIDs.SandBlock, 8), FarmRecipes.Of(InventoryItemIDs.RockBlock, 8));
            Mix(Fire, FarmRecipes.Of(InventoryItemIDs.Coal, 4), FarmRecipes.Of(InventoryItemIDs.Torch, 4), FarmRecipes.Of(InventoryItemIDs.ExplosivePowder, 1));
            Mix(Water, FarmRecipes.Of(InventoryItemIDs.Ice, 8), FarmRecipes.Of(InventoryItemIDs.Snow, 4));
            Mix(Nature, FarmRecipes.Of(InventoryItemIDs.LogBlock, 8), FarmRecipes.Of(InventoryItemIDs.DirtBlock, 8), FarmRecipes.Of(Farm.FertilizedEssenceId, 1));
            FarmRecipes.AddTo("Farming", "Brews", HoneyId, HoneyMade, FarmRecipes.Of(InventoryItemIDs.LogBlock, 4), FarmRecipes.Of(InventoryItemIDs.Slime, 1), FarmRecipes.Of(Farm.FertilizedEssenceId, 2));
            for (int kind = 0; kind < Kinds; kind++)
                FarmRecipes.AddTo("Farming", "Brews", FirstBrewId + kind, BrewsMade, FarmRecipes.Of(FirstMixId + kind, 2), FarmRecipes.Of(InventoryItemIDs.SandBlock, 2), Essence(kind));
        }

        static void Mix(int kind, params InventoryItem[] cost)
        {
            Array.Resize(ref cost, cost.Length + 1);
            cost[cost.Length - 1] = Essence(kind);
            FarmRecipes.AddTo("Farming", "Agglomeratios", FirstMixId + kind, MixesMade, cost);
        }

        static InventoryItem Essence(int kind) { return FarmRecipes.Of(Farm.FirstTierEssenceId + Crop(kind).Tier - 1, 1); }
    }

    /// <summary>
    /// The brews that work now. Most of them count as augments of a certain level: Augments.Level takes the better one of what is worn and what was drunk,
    /// so the two never add up. They end at death and on leaving the world, and are not saved.
    /// </summary>
    static class ElementBrews
    {
        public const int Seconds = 240, HoneySeconds = 120, Most = 600;
        public const int AirJump = 2, WaterSwim = 2, WaterEndurance = 2;        // levels of the augments
        public const float EarthShield = 0.30f, NatureHealing = 0.03f;          // healing: health in a second, as much as a full set of awakened armor
        const double Warning = 10;

        static readonly double[] Left = new double[Elements.Kinds];
        static readonly string[] Texts = new string[Elements.Kinds];
        static readonly int[] TextOf = new int[Elements.Kinds];
        static bool _any;

        internal static bool Works { get { return _any; } }
        internal static double LeftOf(int kind) { return Left[kind]; }

        /// <summary>The level of an augment that a brew stands in for. Asked for every item in every frame, so it has to be quick.</summary>
        internal static int Level(AugmentKind kind)
        {
            if (!_any) return 0;
            switch (kind)
            {
                case AugmentKind.JumpBoost: return Left[Elements.Air] > 0 ? AirJump : 0;
                case AugmentKind.SlowFalling: return Left[Elements.Air] > 0 ? 1 : 0;
                case AugmentKind.FireResistance: return Left[Elements.Fire] > 0 ? 1 : 0;
                case AugmentKind.WaterBreathing: return Left[Elements.Water] > 0 ? 1 : 0;
                case AugmentKind.SwiftSwimming: return Left[Elements.Water] > 0 ? WaterSwim : 0;
                case AugmentKind.Endurance: return Left[Elements.Water] > 0 ? WaterEndurance : 0;
                default: return 0;
            }
        }

        /// <summary>The share of the damage that is taken away, instead of the Health Boost augment's if that is less.</summary>
        internal static float Shield { get { return Left[Elements.Earth] > 0 ? EarthShield : 0; } }

        /// <summary>False if some of its time would be lost.</summary>
        internal static bool TryDrink(int kind)
        {
            if (Left[kind] + Seconds > Most) return false;
            Left[kind] += Seconds;
            return _any = true;
        }

        /// <summary>False if no brew gets the whole time from it.</summary>
        internal static bool TryHoney()
        {
            if (!Array.Exists(Left, delegate(double left) { return left > 0 && left + HoneySeconds <= Most; })) return false;
            for (int i = 0; i < Left.Length; i++) if (Left[i] > 0) Left[i] = Math.Min(Most, Left[i] + HoneySeconds);
            return true;
        }

        internal static void Forget()
        {
            Array.Clear(Left, 0, Left.Length);
            _any = false;
        }

        /// <summary>Counts down. The air brew holds on to somebody who is in the air when it ends. True if one of them is about to end.</summary>
        internal static bool Pass(double seconds, bool inAir)
        {
            bool warn = false, any = false;
            for (int i = 0; i < Left.Length; i++)
            {
                double before = Left[i];
                if (before <= 0) continue;
                Left[i] = Math.Max(i == Elements.Air && inAir ? 0.001 : 0, before - seconds);
                if (before > Warning && Left[i] <= Warning) warn = true;
                if (Left[i] > 0) any = true;
            }
            _any = any;
            return warn;
        }

        static void Update(InGameHUD hud, double seconds)
        {
            if (hud.LocalPlayer == null || hud.LocalPlayer.Dead || !Armor.Active) { Forget(); return; }
            if (Pass(seconds, !hud.LocalPlayer.InContact && !hud.LocalPlayer.FlyMode && !hud.LocalPlayer.InWater)) Gameplay.Play("Beep");
            if (Left[Elements.Nature] <= 0 || hud.PlayerHealth <= 0 || hud.PlayerHealth >= 1) return;
            int health = hud.HealthRecoverTimer.Expired ? Augments.Level(AugmentKind.Health) : 0;
            float more = Healing(Apples.HealsNow, Armor.FullSet ? MoreAugments.SetHealing : 0, Augments.HealBonus[health] * hud.HealthRecoverRate);
            hud.PlayerHealth = Math.Min(1, hud.PlayerHealth + more * (float)seconds);
        }

        /// <summary>An apple, the awakened set and the augment heal by themselves. The brew adds only what the best of them lacks.</summary>
        internal static float Healing(float apple, float armor, float augment) { return Math.Max(0, NatureHealing - Math.Max(apple, Math.Max(armor, augment))); }

        [HarmonyPatch(typeof(InGameHUD), "OnUpdate")]
        static class TimePatch
        {
            static void Postfix(InGameHUD __instance, GameTime gameTime)
            {
                if (_any) Run(__instance, gameTime);
            }

            static void Run(InGameHUD hud, GameTime time) { Farm.Guard("Brews", delegate { Update(hud, time.ElapsedGameTime.TotalSeconds); }); }
        }

        internal static int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Left.Length; i++) if (Left[i] > 0) n++;
                return n;
            }
        }

        /// <summary>A row of small bottles with their time under them, to the right of the apple.</summary>
        internal static void Draw(SpriteBatch batch)
        {
            if (!_any) return;
            float scale = Screen.Adjuster.ScaleFactor.Y;
            int size = (int)(32 * scale);
            Vector2 at = Apples.Row(1);
            SpriteFont font = CastleMinerZGame.Instance._smallFont;
            for (int i = 0; i < Left.Length; i++)
            {
                Texture2D icon = Elements.Brews[i];
                if (Left[i] <= 0 || icon == null || icon.IsDisposed) continue;
                int seconds = (int)Math.Ceiling(Left[i]);
                if (Texts[i] == null || TextOf[i] != seconds) { TextOf[i] = seconds; Texts[i] = Analyzer.Clock(seconds); }
                batch.Draw(icon, new Rectangle((int)at.X, (int)at.Y, size, size), Color.White);
                float width = font.MeasureString(Texts[i]).X * scale * 0.8f;
                DNA.Drawing.DrawingTools.DrawOutlinedText(batch, font, Texts[i], new Vector2((int)(at.X + (size - width) / 2), (int)(at.Y + size)),
                    Left[i] <= Warning ? Color.Orange : Color.LightGreen, Color.Black, 1, scale * 0.8f, 0f, Vector2.Zero);
                at.X += 46 * scale;
            }
        }
    }
}

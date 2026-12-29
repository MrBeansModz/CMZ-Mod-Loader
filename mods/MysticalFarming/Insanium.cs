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
    /// What lies above the awakened tier: Insanium Essence, what bosses leave behind, the two star crops, the cruxes that they need,
    /// and the few things that are made of all this. It is not a seventh tier: there are no Insanium tools, armor, farmland or accelerators.
    /// </summary>
    public static class Insanium
    {
        public const string Name = "Insanium";
        public const int EssenceId = 1650, InfernalCruxId = 1651, DragonCruxId = 1652, ScaleId = 1653, SoulId = 1654, CoalId = 1655, AppleId = 1656, PaxelId = 1657, StarId = 1658, RebirthId = 1659;

        public static readonly Color Color = new Color(98, 52, 236);
        static readonly Color SoulColor = new Color(226, 30, 58), StarColor = new Color(255, 98, 30), ScaleColor = new Color(32, 158, 116), RebirthColor = new Color(255, 214, 110);

        public const double GrowMinutes = 40;           // of the star crops
        public const int CoalWorth = 128;               // in coal, twice the awakened one
        const float PaxelDamage = 10, PaxelSpeed = 4.5f;
        const double PaxelSwing = 0.10;

        /// <summary>By the game's dragon types from the weakest (fire) to the strongest (undead): at least, and up to this many more.</summary>
        static readonly int[] Scales = { 2, 2, 3, 4, 5 }, ScalesMore = { 1, 2, 2, 2, 3 };
        const int LordSouls = 3, LordSoulsMore = 2;     // from the Hell Lord, the game's boss in Hell
        const double DemonSoul = 0.04;                  // from any other demon

        public const float RebirthHealth = 0.6f;
        const int RebirthMs = 3000;                     // nothing hurts for this long, or lava would kill at once again

        static readonly Random Rng = new Random();
        static readonly Texture2D[] Icons = new Texture2D[10];

        internal static CropDef Star(int index, string name, int r, int g, int b, int makes, int yield, int crux)
        {
            CropDef c = Farm.Crop(index, name, Farm.AwakenedTier + 1, r, g, b, (InventoryItemIDs)makes, yield, 0);
            c.Crux = crux;
            return c;
        }

        // ---- items ----

        /// <summary>Icons of 64 pixels, because memory is short.</summary>
        internal static void Small(Func<Color[]> paint, Action<Texture2D> keep) { Art.Paint(delegate { return IconPainter.Halve(paint(), IconPainter.Size); }, keep); }

        static void Icon(int id, Func<Color[]> paint) { Small(paint, delegate(Texture2D t) { Icons[id - EssenceId] = t; }); }

        internal static void Paint()
        {
            Icon(EssenceId, IconPainter.InsaniumEssence);
            Icon(InfernalCruxId, delegate { return IconPainter.InsaniumCrux(StarColor); });
            Icon(DragonCruxId, delegate { return IconPainter.InsaniumCrux(ScaleColor); });
            Icon(ScaleId, delegate { return IconPainter.InsaniumScale(ScaleColor); });
            Icon(SoulId, delegate { return IconPainter.InsaniumSoul(SoulColor); });
            Icon(CoalId, delegate { return IconPainter.EssenceCoal(Color); });
            Icon(PaxelId, delegate { return IconPainter.Paxel(Color); });
            Icon(StarId, delegate { return IconPainter.InsaniumStar(StarColor, false); });
            Icon(RebirthId, delegate { return IconPainter.InsaniumStar(RebirthColor, true); });
        }

        internal static void Register(CastleMinerZGame game)
        {
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model"), gem = game.Content.Load<Model>(@"Props\Items\Gems\Model");
            Add(lump, EssenceId, Name + " Essence", "Beyond Awakened Supremium. Makes cruxes, star seeds and a few great things.", Color);
            Crux(lump, InfernalCruxId, "Infernal Crux", StarColor);
            Crux(lump, DragonCruxId, "Dragon Crux", ScaleColor);
            Add(lump, ScaleId, "Dragon Scale", "Left behind by dragons that you kill. Turns Awakened Supremium into Insanium.", ScaleColor);
            Add(lump, SoulId, "Infernal Soul", "The Hell Lord leaves some behind, other demons rarely one.", SoulColor);
            Add(lump, CoalId, Name + " Coal", "Fuel for machines. Burns as long as " + CoalWorth + " coal.", Color.Lerp(Color, Color.Black, 0.5f));
            Add(gem, StarId, "Infernal Star", "Grown from an Infernal Star crop. Makes the best things of all.", StarColor);

            CustomItemClass rebirth = new CustomItemClass(RebirthId, gem, "Star of Rebirth", "Carry it: a hit that would kill you breaks the star instead, and you live on.", 16, RebirthColor);
            rebirth.Icon = Icons[RebirthId - EssenceId];
            CustomItems.Register(rebirth);

            SwungToolClass paxel = new SwungToolClass(PaxelId, game.Content.Load<Model>(@"Props\Tools\PickAxe\Model"), Name + " Paxel", "Pickaxe, spade and axe in one, faster than any other. Never wears out.", Color, PaxelDamage);
            paxel.Icon = Icons[PaxelId - EssenceId];
            paxel.SwingSeconds = PaxelSwing;
            paxel.DigsLikeAny = Sickles.PaxelLikes[Farm.AwakenedTier];
            paxel.DigSpeed = PaxelSpeed;
            CustomItems.Register(paxel);
        }

        static void Add(Model model, int id, string name, string text, Color color) { FarmItems.Add(model, id, name, text, color, Icons[id - EssenceId], null); }

        static void Crux(Model model, int id, string name, Color color)
        {
            CropDef crop = Array.Find(Farm.Crops, delegate(CropDef c) { return c.Crux == id; });
            FarmItems.Add(model, id, name, "Left click soil to bury it. " + crop.Name + " crops grow only above one. It is never used up.", color, Icons[id - EssenceId], delegate(InGameHUD hud) { return Gameplay.UseCrux(hud, id); });
        }

        internal static string NameOf(int id)
        {
            InventoryItem.InventoryItemClass c = InventoryItem.GetClass((InventoryItemIDs)id);
            return c == null ? "Crux" : c.Name;
        }

        internal static string NameWithArticle(int crux)
        {
            string name = NameOf(crux);
            return ("AEIOU".IndexOf(name[0]) >= 0 ? "an " : "a ") + name;
        }

        internal static string SeedText(CropDef crop)
        {
            return "Needs " + Farm.TierNames[crop.Tier - 1] + " farmland with " + NameWithArticle(crop.Crux) + " under it. No fertilizer. Ready in " + GrowMinutes + " min.";
        }

        internal static readonly string[] GuidePage =
        {
            "7  Insanium", "Dragon Scales turn Awakened Supremium into Insanium Essence.", "Two star crops need awakened farmland and a crux under it: bury it with a left click, take it back with a right click while you hold one.",
            "No fertilizer works on them and they never give a second seed. Accelerators and water help.", "Infernal Souls for the Infernal Crux come from the Hell Lord, rarely from other demons.",
            "Carry a Star of Rebirth to survive a hit that would kill you."
        };

        // ---- recipes ----

        internal static void Recipes()
        {
            const string farming = "Farming";
            int awakened = Farm.FirstTierEssenceId + Farm.AwakenedTier;
            FarmRecipes.AddTo(farming, "Essence", EssenceId, 1, FarmRecipes.Of(awakened, 4), FarmRecipes.Of(ScaleId, 1));
            FarmRecipes.AddTo(farming, "Essence", EssenceId, 8, FarmRecipes.Of(awakened, 16), FarmRecipes.Of(StarId, 1));

            FarmRecipes.AddTo("Crops", "Star crops", InfernalCruxId, 1, FarmRecipes.Of(EssenceId, 4), FarmRecipes.Of(SoulId, 3), FarmRecipes.Of(InventoryItemIDs.BloodStoneBlock, 16), FarmRecipes.Of(InventoryItemIDs.Diamond, 4));
            FarmRecipes.AddTo("Crops", "Star crops", DragonCruxId, 1, FarmRecipes.Of(EssenceId, 4), FarmRecipes.Of(ScaleId, 8), FarmRecipes.Of(InventoryItemIDs.Gold, 16), FarmRecipes.Of(InventoryItemIDs.Diamond, 4));
            foreach (CropDef c in Farm.Crops)
            {
                if (c.Crux == 0) continue;
                // Not back into essence like other seeds: that would be a way around the crux.
                FarmRecipes.AddTo("Crops", "Star crops", c.SeedId, 1, FarmRecipes.Of(Farm.SeedBaseId, 1), FarmRecipes.Of(EssenceId, 4), c.Crux == InfernalCruxId ? FarmRecipes.Of(SoulId, 3) : FarmRecipes.Of(ScaleId, 4));
                FarmRecipes.AddTo("Crops", "Resources", (int)c.Resource, c.ResourceYield, FarmRecipes.Of(c.EssenceId, 4));
            }

            FarmRecipes.AddTo("Crops", "Star crops", RebirthId, 1, FarmRecipes.Of(StarId, 1), FarmRecipes.Of(EssenceId, 2), FarmRecipes.Of(ScaleId, 4));
            FarmRecipes.AddTo(farming, "Essence Coal", CoalId, EssenceCoal.PerCraft, FarmRecipes.Of(EssenceId, 1), FarmRecipes.Of(EssenceCoal.FirstId + EssenceCoal.Tiers - 1, EssenceCoal.PerCraft));
            FarmRecipes.AddTo(farming, "Apples", AppleId, Apples.PerCraft, FarmRecipes.Of(EssenceId, 2), FarmRecipes.Of(Apples.FirstId + Apples.Tiers - 1, Apples.PerCraft));
            FarmRecipes.AddTo("Essence tools", "Paxels", PaxelId, 1, FarmRecipes.Of(EssenceId, 8), FarmRecipes.Of(StarId, 1), FarmRecipes.Of(Sickles.FirstPaxelId + Farm.AwakenedTier, 1));
        }

        /// <summary>On an altar seven essences and two scales make three. Only for the recipe with scales, or null.</summary>
        internal static AltarRecipe Infusion(System.Collections.Generic.List<Pile> cost)
        {
            if (!cost.Exists(delegate(Pile p) { return p.Id == ScaleId; })) return null;
            int awakened = Farm.FirstTierEssenceId + Farm.AwakenedTier;
            return AltarRecipes.Lay(awakened, new[] { new Pile(awakened, 6), new Pile(ScaleId, 2) }, new Pile(EssenceId, 3));
        }

        // ---- what bosses leave behind ----

        public static int ScalesFrom(DragonTypeEnum type, Random rng)
        {
            int i = Math.Max(0, Math.Min(Scales.Length - 1, (int)type));
            return Scales[i] + rng.Next(ScalesMore[i] + 1);
        }

        public static int SoulsFrom(EnemyTypeEnum type, Random rng)
        {
            if (type == EnemyTypeEnum.HELL_LORD) return LordSouls + rng.Next(LordSoulsMore + 1);
            return type == EnemyTypeEnum.FELGUARD && rng.NextDouble() < DemonSoul ? 1 : 0;
        }

        /// <summary>Called once for a kill, only in the game of the player who made it.</summary>
        [HarmonyPatch(typeof(BaseZombie), "CreatePickup")]
        static class InfernalSoulPatch
        {
            static void Postfix(BaseZombie __instance)
            {
                Farm.Guard("Infernal Soul", delegate
                {
                    if (!CropField.Active || CastleMinerZGame.Instance.LocalPlayer.FinalSaveRegistered) return;
                    int souls = SoulsFrom(__instance.EType.EType, Rng);
                    if (souls > 0) Gameplay.DropAt(Gameplay.Make(SoulId, souls), __instance.LocalPosition + Vector3.Up);
                });
            }
        }

        // ---- the Star of Rebirth ----

        static int _reborn = unchecked(Environment.TickCount - 10 * RebirthMs);

        /// <summary>What is left of a hit for the player. If it would kill, a star breaks instead.</summary>
        internal static float Rebirth(InGameHUD hud, float damage)
        {
            if (hud.LocalPlayer.Dead || hud.LocalPlayer.FinalSaveRegistered) return damage;
            if (unchecked(Environment.TickCount - _reborn) < RebirthMs) return 0;
            if (damage < hud.PlayerHealth) return damage;
            InventoryItem.InventoryItemClass star = InventoryItem.GetClass((InventoryItemIDs)RebirthId);
            if (star == null || hud.PlayerInventory.CountItems(star) == 0 || !hud.PlayerInventory.Consume(star, 1)) return damage;
            _reborn = Environment.TickCount;
            hud.PlayerHealth = RebirthHealth;
            Console.WriteLine("Your Star of Rebirth broke and saved you.");
            Gameplay.Play("Teleport");
            return 0;
        }

        /// <summary>After armor, all augments and the shield, which is the very last of those.</summary>
        [HarmonyPatch(typeof(InGameHUD), "ApplyDamage")]
        [HarmonyPriority(-100)]
        static class RebirthPatch
        {
            static void Prefix(InGameHUD __instance, ref float damageAmount)
            {
                if (damageAmount <= 0 || !CropField.Active) return;
                float left = damageAmount;
                Farm.Guard("Star of Rebirth", delegate { left = Rebirth(__instance, left); });
                damageAmount = left;
            }
        }

        // ---- in the hand ----

        static HeldShape _crux, _scale, _soul, _star;

        /// <summary>Null = the item keeps the model of the game.</summary>
        internal static HeldShape Held(int id)
        {
            switch (id)
            {
                case InfernalCruxId: case DragonCruxId: return _crux ?? (_crux = HeldItems.Item(InsaniumModels.CruxTint, InsaniumModels.CruxPlain));
                case ScaleId: return _scale ?? (_scale = HeldItems.Item(InsaniumModels.ScaleTint, InsaniumModels.ScalePlain));
                case SoulId: return _soul ?? (_soul = HeldItems.Item(InsaniumModels.SoulTint, InsaniumModels.SoulPlain));
                case StarId: case RebirthId: return _star ?? (_star = HeldItems.Item(InsaniumModels.StarTint, InsaniumModels.StarPlain));
                default: return null;
            }
        }
    }
}

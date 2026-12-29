using System;
using System.Collections.Generic;
using System.Text;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Drawing.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// The Mystical Guide. While it is in the hand, a panel tells everything about the crop, soil or machine the player looks at,
    /// and otherwise shows a page of the guide. Left click turns the page.
    /// </summary>
    static class Analyzer
    {
        public const int ItemId = 1640;
        const int RefreshMs = 250, FieldReach = 5, PanelWidth = 430;

        static Texture2D _icon;
        static int _page;
        static int _madeAt;                 // when the text was last made, in ticks
        static bool _made;
        static string _title;
        static Color _color;
        static readonly List<string> Lines = new List<string>();        // already cut to the width of the panel

        internal static void Paint() { Art.Paint(IconPainter.Guide, delegate(Texture2D t) { _icon = t; }); }

        internal static void Register(CastleMinerZGame game)
        {
            CustomItemClass guide = new CustomItemClass(ItemId, game.Content.Load<Model>(@"Props\Items\Ore\Model"), "Mystical Guide",
                "Hold it and look at a crop, soil or machine to learn all about it. Left click turns the page.", 1, new Color(120, 70, 170));
            guide.Icon = _icon;
            guide.OnUse = delegate(InGameHUD hud) { Gameplay.FarmingIsOff(); _page = (_page + 1) % Pages.Length; _made = false; return false; };      // never used up
            CustomItems.Register(guide);
        }

        internal static void AddRecipes()
        {
            FarmRecipes.AddTo("Farming", "Tools", ItemId, 1, FarmRecipes.Of(Farm.FirstTierEssenceId, 1), FarmRecipes.Of(InventoryItemIDs.WoodBlock, 2));
        }

        // ---- the guide ----

        /// <summary>A title and its lines. Only plain letters: the font of the game has no others.</summary>
        internal static readonly string[][] Pages =
        {
            new[] { "Mystical Guide", "Look at a crop, at soil or at a machine to read about it here.", "Left click: next page.", "1  Essence   2  Growing   3  Faster and richer", "4  Tools   5  Monsters   6  Coal and apples", "7  Insanium   8  Elements and brews", "9  Fields and fishing   10  Machines for crates", "11  Bows and arrows   12  Enchanter", "13  Vault, core and lamps   14  Automation" },
            new[] { "1  Essence", "Inferium Essence is found in ore, in grass and on zombies.", "4 essence of one tier make 1 of the next: Inferium, Prudentium, Tertium, Imperium, Supremium.", "Prosperity Shards from ore make essence into ingots." },
            new[] { "2  Growing", "A Seed Base, 4 essence and some of a resource make a seed. Left click the top of dirt or grass to plant it.",
                "Right click a ripe crop. It grows again by itself.", "4 essence of a crop make its resource.", "A seed that you do not need can be crafted back into essence." },
            new[] { "3  Faster and richer", "Left click soil with an essence to make farmland. Seeds come more often on it, most when it has the tier of the crop. Inferium crops give more.",
                "Growth accelerators go under the soil: left click with one. Four fit. Right click with one in your hand takes the last one back.", "Watering cans: hold left click on a crop. A left click in the air lets them water around you by themselves.", "Fertilized Essence grows a crop by one stage." },
            new[] { "4  Tools", "Scythes harvest a whole field with one right click.", "Sickles cut all leaves around the one you hit. Sticks and Inferium Essence fall out of some.",
                "Paxels are pickaxe, spade and axe in one.", "Spears reach further than swords and hit every monster in a line, but are slower.", "Mining AOE lets essence tools dig more at once, and sickles reach further. The reload key pauses it." },
            new[] { "5  Monsters", "Soulium Dust comes from bloodstone in Hell.", "Carry empty Soul Jars and kill monsters with a Soulium Dagger to fill them.", "Full jars make the seeds of monster crops. They can be crafted back into empty ones.", "Soulium crops make Soulium Dust." },
            new[] { "6  Coal and apples", "Essence Coal burns much longer than coal in machines.", "Essence Apples heal a part at once and go on healing while you are being hit. You run longer too.",
                "One apple works at a time. A better one takes over at once, the same one only when the first is nearly done." },
            Insanium.GuidePage,
            Elements.GuidePage,
            new[] { "9  Fields and fishing", "An Essence Hoe makes 3x3 farmland with one left click, for one essence each block. Right click soil to pick the essence. Tilling AOE makes it wider.",
                "Shears give leaves as blocks.", "Fishing needs a world with water. Left click casts at water, and again when the float goes under. Fish work like apples." },
            new[] { "10  Machines for crates", "They work on what is in a crate beside them, and need coal. Look at one to read more.", "Seed Reprocessor: 2 spare seeds into 5 essence.",
                "Essence Furnace: ore into bars. The better its upgrade, the more often one bar more.", "Ore Infuser: stone and essence into coal, ore or diamonds.",
                "Soul Extractor: 4 monster essence and an empty Soul Jar into a full one." },
            new[] { "11  Bows and arrows", "Bow: hold left click to draw it, let go to shoot. Fully drawn it hits hardest.", "Crossbow: it loads by itself while you hold it. Left click shoots a fast, straight bolt.",
                "R changes the arrow. Walk over arrows to get them back.", "Explosive Arrows hit all monsters around, but break no blocks.", "The melee augments Strength and Attack AOE do nothing for them. Enchantments for guns do." },
            new[] { "12  Enchanter", "Right click it with an essence tool or weapon. Each click shows the next enchantment. Then right click with the essence it asks for.",
                "All your tools of that kind get it, also the ones you make later. Guns, bows and crossbows are one kind.", "Each kind of tool can have " + Enchanting.MostPerGear + ".",
                "To take one off, right click twice with an empty hand. Half of its essence comes back." },
            new[] { "13  Vault, core and lamps", "An Essence Vault holds " + EssenceVault.Digits(VaultStore.Most) + " of each essence. All vaults of a world open the same store, and machines beside one use it.",
                "Near a Witherproof Core, up to " + WitherproofCore.Protects + " blocks away, explosions and dragons break no blocks. They still hurt you.",
                "Crystal Lamps are decoration. Right click with an empty hand changes their shape. Put one on a lantern for real light." },
            new[] { "14  Automation", "Altarnator: does the work of both altars, out of the crates beside it. Right click it with what it should make, or with an empty hand to clear that.",
                "Essence Garden: a crop in a box. Right click it with seeds and with the essence of a tier for its soil. Star crops need their crux in it." }
        };

        // ---- what the player looks at ----

        static void Make(InGameHUD hud)
        {
            Lines.Clear();
            List<string> text = new List<string>();
            _color = Color.White;
            IntVector3 soil;
            Device device = Devices.LookedAt(hud);
            if (Gameplay.FindCrop(hud, out soil)) AboutCrop(CropField.Get(soil), soil, text);
            else if (device != null) AboutDevice(device, text);
            else if (!AboutSoil(hud, text))
            {
                _title = Pages[_page][0];
                for (int i = 1; i < Pages[_page].Length; i++) text.Add(Pages[_page][i]);
            }
            SpriteFont font = CastleMinerZGame.Instance._smallFont;
            foreach (string line in text) Wrap(line, PanelWidth - 32, delegate(string s) { return font.MeasureString(s).X; }, Lines);
        }

        internal static void AboutCrop(Crop crop, IntVector3 soil, List<string> text)
        {
            CropDef def = crop.Def;
            int farmland = CropField.FarmlandTier(soil);
            Boost boost = CropField.GetBoost(soil);
            _title = def.Name + " crop, tier " + def.Tier;
            _color = Color.Lerp(def.Color, Color.White, 0.45f);

            double speed = boost == null ? 1 : boost.Speed;
            if (crop.Ready) text.Add("Ripe: right click to harvest.");
            else text.Add((int)(100 * crop.Age / def.GrowSeconds) + "% grown, ripe in " + Clock((def.GrowSeconds - crop.Age) / speed) + ". A whole growth takes " + Clock(def.GrowSeconds / speed) + ".");
            text.Add(boost == null ? "No accelerators under it. Up to " + Farm.MaxAccelerators + " fit."
                : boost.Tiers.Count + " of " + Farm.MaxAccelerators + (boost.Tiers.Count == 1 ? " accelerator: " : " accelerators: ") + boost.SpeedText + " growth.");
            string best = def.Index == 0 ? Farm.TierNames[Farm.AwakenedTier] : Farm.TierNames[def.Tier - 1];
            bool isBest = farmland >= 0 && Farm.TierNames[farmland] == best;
            text.Add((farmland < 0 ? "Plain soil. " : Farm.TierNames[farmland] + " farmland. ") + (isBest ? "The best for it." : "Best on " + best + " farmland."));

            if (def.Crux != 0) text.Add(crop.Stuck ? "It does not grow: " + ItemName(def.Crux) + " is missing under it." : ItemName(def.Crux) + " lies under it, as it must.");

            text.Add("");
            if (def.Crux != 0) text.Add("A harvest gives " + Farm.HarvestAmount(def, farmland) + " " + ItemName(def.EssenceId) + ", never a seed. No fertilizer works on it, but accelerators and water do.");
            else text.Add("A harvest gives " + Farm.HarvestAmount(def, farmland) + " " + ItemName(def.EssenceId) + ", " + Percent(Farm.SeedChance(def, farmland)) + " a seed"
                + (def.Index == 0 ? "." : " and " + Percent(Farm.FertilizedChance) + " Fertilized Essence."));
            foreach (string line in Uses(def)) text.Add(line);

            int all = 0, ripe = 0;
            foreach (IntVector3 at in CropField.Around(soil, FieldReach))
            {
                Crop other = CropField.Get(at);
                if (other == null) continue;
                all++;
                if (other.Ready) ripe++;
            }
            text.Add("");
            text.Add("Field around it: " + ripe + " of " + all + (all == 1 ? " crop" : " crops") + " ripe.");
        }

        /// <summary>What the essence makes and what the seed needs, out of the real recipes, so that it is right for every crop.</summary>
        static List<string> Uses(CropDef def)
        {
            List<string> found;
            if (Known.TryGetValue(def.Index, out found)) return found;
            Known[def.Index] = found = new List<string>();
            string seed = null;
            foreach (Recipe r in Recipe.CookBook)
            {
                int made = (int)r.Result.ItemClass.ID;
                if (made == def.SeedId && seed == null) seed = "Its seed: " + Parts(r) + ".";
                if (def.Index != 0 && r.Ingredients.Count == 1 && (int)r.Ingredients[0].ItemClass.ID == def.EssenceId)
                    found.Add(r.Ingredients[0].StackCount + " essence make " + r.Result.StackCount + " " + r.Result.Name + ".");
            }
            if (def.Index == 0) found.Add("Its essence starts everything: seeds, tools and the next tier.");
            if (seed != null) found.Add(seed);
            return found;
        }

        static readonly Dictionary<int, List<string>> Known = new Dictionary<int, List<string>>();

        static string Parts(Recipe r)
        {
            StringBuilder s = new StringBuilder();
            for (int i = 0; i < r.Ingredients.Count; i++)
                s.Append(i == 0 ? "" : i + 1 == r.Ingredients.Count ? " and " : ", ").Append(r.Ingredients[i].StackCount).Append(' ').Append(r.Ingredients[i].Name);
            return s.ToString();
        }

        static void AboutDevice(Device device, List<string> text)
        {
            _title = device.Kind.Name;
            _color = Color.LightSkyBlue;
            string says = device.Kind.Text(device);
            // Each line on its own: the panel counts rows.
            if (!string.IsNullOrEmpty(says))
                foreach (string line in says.Split('\n')) if (line.Length > 0 && line != _title) text.Add(line);
            Machine machine = device.Kind as Machine;
            if (machine != null && machine.Guide(device) != null) text.Add(machine.Guide(device));
            if (device.Kind.Help != null) { text.Add(device.Kind.Help); return; }
            SortedDictionary<int, int> inside = new SortedDictionary<int, int>();
            foreach (KeyValuePair<int, int> kv in device.Kind.Contents(device))
            {
                int before;
                inside.TryGetValue(kv.Key, out before);
                inside[kv.Key] = before + kv.Value;
            }
            text.Add(inside.Count == 0 ? "Empty." : "Holds:");
            int shown = 0;
            foreach (KeyValuePair<int, int> kv in inside)
            {
                if (++shown > 8) { text.Add("and " + (inside.Count - 8) + " more"); break; }
                text.Add("  " + kv.Value + " " + ItemName(kv.Key));
            }
            text.Add("Dig it up to take it away. All that is inside comes out.");
        }

        /// <summary>Only the top of soil, so that the guide can be read in most places.</summary>
        static bool AboutSoil(InGameHUD hud, List<string> text)
        {
            ConstructionProbeClass probe = hud.ConstructionProbe;
            if (!probe._collides || probe.HitZombie || probe.HitPlayer) return false;
            int farmland = CropField.FarmlandTier(probe._worldIndex);
            Boost boost = CropField.GetBoost(probe._worldIndex);
            BuriedCrux crux = CropField.GetCrux(probe._worldIndex);
            if (farmland < 0 && boost == null && crux == null) return false;
            _title = farmland < 0 ? "Soil" : Farm.TierNames[farmland] + " farmland";
            _color = farmland < 0 ? Color.White : Color.Lerp(Farm.TierColors[farmland], Color.White, 0.35f);
            if (farmland >= 0)
            {
                text.Add("Crops of tier " + (farmland + 1) + " give a seed in " + Percent(Farm.ExtraSeedChance + Farm.MatchingFarmlandSeedChance) + " of harvests, others in "
                    + Percent(Farm.ExtraSeedChance + Farm.FarmlandSeedChance) + ".");
                text.Add("Inferium crops give " + Farm.HarvestAmount(Farm.Crops[0], farmland) + " essence.");
                if (farmland < Farm.AwakenedTier) text.Add("A better essence makes it better, and gives this one back.");
            }
            text.Add(boost == null ? "No accelerators under it. Up to " + Farm.MaxAccelerators + " fit." : boost.Tiers.Count + " of " + Farm.MaxAccelerators + " accelerators: " + boost.SpeedText + " growth.");
            if (crux != null) text.Add(ItemName(crux.ItemId) + " lies under it. Right click with one in your hand to take it back.");
            return true;
        }

        // ---- text ----

        static string ItemName(int id)
        {
            InventoryItem.InventoryItemClass c = InventoryItem.GetClass((InventoryItemIDs)id);
            return c == null ? "item " + id : c.Name;
        }

        static string Percent(double share) { return Math.Round(share * 100) + "%"; }

        internal static string Clock(double seconds)
        {
            int s = (int)Math.Ceiling(Math.Max(0, seconds));
            return s / 60 + ":" + (s % 60).ToString("00");
        }

        /// <summary>Cuts a line at its spaces. The rest of it starts further in.</summary>
        internal static void Wrap(string line, float width, Func<string, float> measure, List<string> to)
        {
            string now = line.Substring(0, line.Length - line.TrimStart(' ').Length);
            foreach (string word in line.Trim(' ').Split(' '))
            {
                string longer = now.Trim().Length == 0 ? now + word : now + " " + word;
                if (now.Trim().Length == 0 || measure(longer) <= width) { now = longer; continue; }
                to.Add(now);
                now = "  " + word;
            }
            to.Add(now);
        }

        static void Draw(InGameHUD hud, SpriteBatch batch)
        {
            CastleMinerZGame game = CastleMinerZGame.Instance;
            if (!Gameplay.IsPlaying(game, hud)) return;
            InventoryItem held = hud.ActiveInventoryItem;
            bool guide = held != null && (int)held.ItemClass.ID == ItemId;
            if (!guide) _made = false;
            if (!guide && !Apples.Works && !ElementBrews.Works) return;
            if (guide && (!_made || unchecked(Environment.TickCount - _madeAt) > RefreshMs))
            {
                Make(hud);
                _made = true;
                _madeAt = Environment.TickCount;
            }
            batch.Begin();
            try
            {
                Apples.Draw(batch);
                ElementBrews.Draw(batch);
                if (guide) DrawPanel(game, batch);
            }
            finally { batch.End(); }
        }

        static void DrawPanel(CastleMinerZGame game, SpriteBatch batch)
        {
            float scale = Screen.Adjuster.ScaleFactor.Y;
            Rectangle screen = Screen.Adjuster.ScreenRect;
            float row = game._smallFont.LineSpacing * scale, head = game._medFont.LineSpacing * scale, pad = 16 * scale;
            int height = (int)(head + row * Lines.Count + pad * 2);
            Rectangle box = new Rectangle(screen.Left + (int)(20 * scale), Math.Max(screen.Top + (int)pad, screen.Center.Y - height / 2), (int)(PanelWidth * scale), height);
            batch.Draw(game.DummyTexture, box, new Color(12, 14, 22) * 0.78f);
            batch.Draw(game.DummyTexture, new Rectangle(box.X, box.Y, Math.Max(1, (int)(4 * scale)), box.Height), _color);
            Vector2 at = new Vector2(box.X + pad, box.Y + pad);
            batch.DrawString(game._medFont, _title, at, _color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            at.Y += head;
            foreach (string line in Lines)
            {
                if (line.Length > 0) batch.DrawString(game._smallFont, line, at, new Color(225, 228, 235), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                at.Y += row;
            }
        }

        [HarmonyPatch(typeof(InGameHUD), "OnDraw")]
        static class PanelPatch
        {
            static void Postfix(InGameHUD __instance, SpriteBatch spriteBatch, bool ____hideUI)
            {
                if (CropField.Active && !____hideUI) Run(__instance, spriteBatch);
            }

            static void Run(InGameHUD hud, SpriteBatch batch) { Farm.Guard("Mystical Guide", delegate { Draw(hud, batch); }); }
        }
    }
}

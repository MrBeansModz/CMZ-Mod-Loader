using System;
using System.Collections.Generic;
using System.Reflection;
using DNA;
using DNA.Audio;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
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
    /// <summary>Player actions, drops and on-screen text.</summary>
    public static partial class Gameplay
    {
        static readonly Random Rng = new Random();
        static WorldInfo _toldOff;      // the world in which "farming is off" was already said
        static int _watered = Environment.TickCount - 10000;    // when a can was last used
        static bool _ownPress;          // the current right-click started on a crop, so the game must not see it

        /// <summary>Left click with a seed. True if planted; the caller consumes one seed.</summary>
        public static bool UseSeed(InGameHUD hud, CropDef def)
        {
            if (FarmingIsOff() || !MayUse(hud)) return false;
            ConstructionProbeClass probe = hud.ConstructionProbe;
            if (!probe.AbleToBuild || probe._inFace != BlockFace.POSY) return false;
            if (!CropField.TryPlant(probe._worldIndex, def))
            {
                if (CropField.LacksFarmland(probe._worldIndex, def))
                    Console.WriteLine(def.Name + " Seeds grow only on " + Farm.TierNames[def.Tier - 1] + " farmland. Left click the soil with that essence first.");
                else if (CropField.LacksCrux(probe._worldIndex, def))
                    Console.WriteLine(def.Name + " Seeds grow only above " + Insanium.NameWithArticle(def.Crux) + ". Left click the farmland with one first.");
                return false;
            }
            Play("Place");
            return true;
        }

        /// <summary>Left click with fertilizer or Fertilized Essence. True if used; the caller consumes one.</summary>
        public static bool UseFertilizer(InGameHUD hud, bool fully)
        {
            if (FarmingIsOff() || !MayUse(hud)) return false;
            IntVector3 soil;
            if (!FindCrop(hud, out soil)) return false;
            if (RefusesFertilizer(soil) || !CropField.TryFertilize(soil, fully)) return false;
            Play("Place");
            return true;
        }

        /// <summary>Left click with an accelerator. True if buried; the caller consumes one.</summary>
        public static bool UseAccelerator(InGameHUD hud, int tier)
        {
            if (FarmingIsOff() || !MayUse(hud)) return false;
            IntVector3 soil;
            if (!FindSoil(hud, out soil) || !CropField.TryBury(soil, tier)) return false;
            Play("Place");
            return true;
        }

        /// <summary>Left click with a tier essence. True if the soil became better farmland; the caller consumes one.</summary>
        public static bool UseEssence(InGameHUD hud, int tier)
        {
            if (FarmingIsOff() || !MayUse(hud)) return false;
            IntVector3 soil;
            if (!FindSoil(hud, out soil)) return false;
            int before = CropField.FarmlandTier(soil);
            if (!CropField.TryEnrich(soil, tier)) return false;
            if (before >= 0) Farm.Guard("Old farmland", delegate { Drop(Make(Farm.FirstTierEssenceId + before, 1), soil); });
            Play("Place");
            return true;
        }

        /// <summary>Holding left click with a watering can.</summary>
        public static bool UseCan(InGameHUD hud, int tier)
        {
            IntVector3 soil;
            if (FarmingIsOff()) return false;
            if (!FindCrop(hud, out soil)) { Comfort.ClickCan(hud); return false; }
            if (!CropField.Water(soil, Farm.ToolReach[tier], Farm.CanSpeed[tier] * Farm.UseSeconds)) return false;
            _watered = Environment.TickCount;
            return true;
        }

        /// <summary>The soil of the crop the player looks at, or the block whose top they look at.</summary>
        internal static bool FindSoil(InGameHUD hud, out IntVector3 soil)
        {
            if (FindCrop(hud, out soil)) return true;
            ConstructionProbeClass probe = hud.ConstructionProbe;
            if (!probe.AbleToBuild || probe._inFace != BlockFace.POSY) return false;
            soil = probe._worldIndex;
            return true;
        }

        /// <summary>After Quit is chosen the game runs on for a second with the inventory already saved.</summary>
        static bool InventoryIsFinal(InGameHUD hud) { return hud.LocalPlayer.FinalSaveRegistered; }

        /// <summary>While the game saves, our files are written already and the inventory is not: nothing may go from it into the ground.</summary>
        internal static bool MayUse(InGameHUD hud) { return !InventoryIsFinal(hud) && !Devices.Saving; }

        internal static bool FarmingIsOff()
        {
            if (CropField.Active) return false;
            WorldInfo world = CastleMinerZGame.Instance.CurrentWorld;
            if (_toldOff != world)
            {
                _toldOff = world;
                Console.WriteLine("Crops only grow in a saved single-player world.");
            }
            return true;
        }

        // By reflection, because the return type is in an XNA assembly that mods are not compiled against.
        static readonly MethodInfo PlaySound = AccessTools.Method(typeof(SoundManager), "PlayInstance", new Type[] { typeof(string) });

        /// <summary>A sound problem must never undo an action, or the item used for it would be free.</summary>
        internal static void Play(string cue)
        {
            Farm.Guard("Sound " + cue, delegate { PlaySound.Invoke(SoundManager.Instance, new object[] { cue }); });
        }

        // ---- aiming ----

        /// <summary>The crop the player looks at: its soil block, or the plant itself.</summary>
        internal static bool FindCrop(InGameHUD hud, out IntVector3 soil)
        {
            soil = IntVector3.Zero;
            ConstructionProbeClass probe = hud.ConstructionProbe;
            if (probe == null || !CropField.Active || probe.HitZombie || probe.HitPlayer) return false;

            // The game's own aim passes through plants, because they are not blocks. Walk along it up to the hit.
            Vector3 path = (probe._end - probe._start) * (probe._collides ? probe._inT : 1f);
            int steps = (int)(path.Length() / 0.1f);
            for (int i = 0; i < steps; i++)
            {
                Vector3 point = probe._start + path * ((float)i / steps);
                IntVector3 cell = IntVector3.FromVector3(point);
                IntVector3 below = new IntVector3(cell.X, cell.Y - 1, cell.Z);
                Crop crop = CropField.Get(below);
                if (crop == null) continue;

                // Only the plant counts, not the air around it: the player may be aiming at a crate behind it.
                Vector3 inside = point - IntVector3.ToVector3(cell);
                float height = 0.2f + 0.7f * crop.Stage / (Farm.Stages - 1);
                if (inside.Y > height || inside.X < 0.15f || inside.X > 0.85f || inside.Z < 0.15f || inside.Z > 0.85f) continue;
                soil = below;
                return true;
            }

            if (!probe._collides || CropField.Get(probe._worldIndex) == null) return false;
            soil = probe._worldIndex;
            return true;
        }

        /// <summary>Soil with accelerators but no crop. Returns its accelerators, or null.</summary>
        static Boost FindBareSoil(InGameHUD hud, out IntVector3 soil)
        {
            ConstructionProbeClass probe = hud.ConstructionProbe;
            soil = probe._worldIndex;
            return probe._collides && !probe.HitZombie && !probe.HitPlayer ? CropField.GetBoost(soil) : null;
        }

        internal static bool IsPlaying(CastleMinerZGame game, InGameHUD hud)
        {
            GameScreen screen = game.GameScreen;
            return screen != null && hud != null && screen.HUD == hud && screen._uiGroup.CurrentScreen == hud
                && !hud.IsChatting && hud.LocalPlayer != null && !hud.LocalPlayer.Dead;
        }

        // ---- harvesting ----

        static void RightClick(CastleMinerZControllerMapping c)
        {
            if (!CropField.Active) { _ownPress = false; return; }
            InGameHUD hud = InGameHUD.Instance;
            if (!IsPlaying(CastleMinerZGame.Instance, hud) || InventoryIsFinal(hud)) { _ownPress = false; return; }

            IntVector3 soil;
            bool pressed = c.Activate.Pressed || c.Shoulder.Pressed;
            if (pressed)
            {
                Device device = Devices.LookedAt(hud);
                _ownPress = FindCrop(hud, out soil);
                int scythe = Tools.ScytheTier(hud.ActiveInventoryItem);
                if (!_ownPress && device != null) _ownPress = !InventoryIsFinal(hud) && device.Kind.RightClick(hud, device);
                else if (_ownPress && scythe >= 0) Devices.WhenSaved(delegate { HarvestAround(soil, Farm.ToolReach[scythe]); });
                else if (_ownPress && CropField.Get(soil).Ready) Devices.WhenSaved(delegate { Harvest(soil); });
                else if (HoldsAccelerator(hud) && (_ownPress || FindBareSoil(hud, out soil) != null))
                {
                    _ownPress = true;
                    Devices.WhenSaved(delegate { TakeBack(hud, soil); });
                }
                else if (HoldsCrux(hud) && LooksAtCrux(hud, out soil))
                {
                    _ownPress = true;
                    Devices.WhenSaved(delegate { TakeCrux(hud, soil); });
                }
            }
            if (!_ownPress) return;

            bool down = pressed || c.Activate.Held || c.Shoulder.Held;
            c.Activate = new Trigger();
            c.Shoulder = new Trigger();
            if (!down) _ownPress = false;
        }

        /// <summary>What a ripe crop gives this time. Every way to harvest uses this. It does not change the crop.</summary>
        internal static void Roll(Crop crop, int farmland, IDictionary<int, int> found)
        {
            Count(found, crop.Def.EssenceId, Farm.HarvestAmount(crop.Def, farmland));
            if (Rng.NextDouble() < Farm.SeedChance(crop.Def, farmland)) Count(found, crop.Def.SeedId, 1);
            if (crop.Def.Index != 0 && Rng.NextDouble() < Farm.FertilizedChance) Count(found, Farm.FertilizedEssenceId, 1);
        }

        /// <summary>Harvests one crop if it is ripe and adds what it gives. The caller must have room for MostOf.</summary>
        internal static bool TryReap(IntVector3 soil, IDictionary<int, int> found)
        {
            Crop crop = CropField.Get(soil);
            if (crop == null || !crop.Ready) return false;
            int farmland = CropField.FarmlandTier(soil);
            if (!CropField.TryHarvest(soil)) return false;
            Roll(crop, farmland, found);
            return true;
        }

        /// <summary>The most that one harvest of this crop can give.</summary>
        internal static KeyValuePair<int, int>[] MostOf(Crop crop, int farmland)
        {
            if (crop.Def.Crux != 0) return new[] { new KeyValuePair<int, int>(crop.Def.EssenceId, Farm.HarvestAmount(crop.Def, farmland)), new KeyValuePair<int, int>(Farm.FertilizedEssenceId, 1) };
            KeyValuePair<int, int> essence = new KeyValuePair<int, int>(crop.Def.EssenceId, Farm.HarvestAmount(crop.Def, farmland)), seed = new KeyValuePair<int, int>(crop.Def.SeedId, 1);
            return crop.Def.Index == 0 ? new[] { essence, seed } : new[] { essence, seed, new KeyValuePair<int, int>(Farm.FertilizedEssenceId, 1) };
        }

        static void Harvest(IntVector3 soil)
        {
            Crop crop = CropField.Get(soil);
            if (crop == null || !crop.Ready) return;

            // Make the items first: if that fails, the crop stays ready.
            SortedDictionary<int, int> found = new SortedDictionary<int, int>();
            Roll(crop, CropField.FarmlandTier(soil), found);
            List<InventoryItem> items = new List<InventoryItem>();
            foreach (KeyValuePair<int, int> kv in found) items.Add(Make(kv.Key, kv.Value));
            if (!CropField.TryHarvest(soil)) return;

            foreach (InventoryItem item in items) Drop(item, soil);
            Play("Place");
        }

        /// <summary>Everything ripe around a crop. The items are added up first, so a big field does not drop hundreds.</summary>
        static void HarvestAround(IntVector3 middle, int reach)
        {
            SortedDictionary<int, int> found = new SortedDictionary<int, int>();
            foreach (IntVector3 soil in CropField.Around(middle, reach)) TryReap(soil, found);
            EnchantEffects.Reap(found);
            foreach (KeyValuePair<int, int> kv in found)
            {
                int most = InventoryItem.GetClass((InventoryItemIDs)kv.Key).MaxStackCount;
                for (int left = kv.Value; left > 0; left -= most) Drop(Make(kv.Key, Math.Min(left, most)), middle);
            }
            if (found.Count > 0) Play("Place");
        }

        static void Count(IDictionary<int, int> found, int id, int count)
        {
            int before;
            found.TryGetValue(id, out before);
            found[id] = before + count;
        }

        // ---- accelerators ----

        static bool HoldsAccelerator(InGameHUD hud)
        {
            InventoryItem held = hud.ActiveInventoryItem;
            if (held == null) return false;
            int tier = (int)held.ItemClass.ID - Farm.FirstAcceleratorId;
            return tier >= 0 && tier < Farm.AcceleratorSpeed.Length;
        }

        static void TakeBack(InGameHUD hud, IntVector3 soil)
        {
            Boost boost = CropField.GetBoost(soil);
            if (boost == null || InventoryIsFinal(hud) || hud.LocalPlayer.Dead) return;

            // Make the item first: if that fails, the accelerator stays in the ground.
            InventoryItem item = Make(Farm.FirstAcceleratorId + boost.Tiers[boost.Tiers.Count - 1], 1);
            if (!CropField.TryDigOutLast(soil)) return;
            hud.PlayerInventory.AddInventoryItem(item, false);  // drops it at the player's feet if there is no room
            Play("Place");
        }

        static void OnUnearthed(IntVector3 soil, Boost boost)
        {
            for (int tier = 0; tier < Farm.AcceleratorSpeed.Length; tier++)
            {
                int count = 0;
                foreach (int t in boost.Tiers) if (t == tier) count++;
                if (count > 0) Drop(Make(Farm.FirstAcceleratorId + tier, count), soil);
            }
        }

        static void OnRuined(IntVector3 soil, Farmland land) { Drop(Make(Farm.FirstTierEssenceId + land.Tier, 1), soil); }

        /// <summary>The soil was dug up or built over: nothing that was invested is lost.</summary>
        static void OnLost(IntVector3 soil, Crop crop)
        {
            Drop(Make(crop.Def.SeedId, 1), soil);
            if (crop.Ready) Drop(Make(crop.Def.EssenceId, Farm.HarvestAmount(crop.Def, -1)), soil);
        }

        // ---- drops ----

        internal static InventoryItem Make(int id, int count)
        {
            return InventoryItem.CreateItem((InventoryItemIDs)id, count);
        }

        /// <summary>Drops an item in the first free cell above a block.</summary>
        internal static void Drop(InventoryItem item, IntVector3 block)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            IntVector3 cell = new IntVector3(block.X, block.Y + 1, block.Z);
            for (int i = 0; i < 4 && terrain.GetBlockWithChanges(cell) != BlockTypeEnum.Empty; i++) cell.Y++;
            DropAt(item, IntVector3.ToVector3(cell));
        }

        internal static void DropAt(InventoryItem item, Vector3 position)
        {
            PickupManager pickups = PickupManager.Instance;
            if (pickups != null) { pickups.CreatePickup(item, position, false, false); return; }
            InGameHUD hud = InGameHUD.Instance;
            if (hud != null && hud.PlayerInventory != null) hud.PlayerInventory.AddInventoryItem(item, true);
        }

        static bool Chance(double chance) { return CropField.Active && Rng.NextDouble() < chance; }

        // ---- on-screen text ----

        static void DrawCropText(InGameHUD hud, GraphicsDevice device, SpriteBatch batch)
        {
            CastleMinerZGame game = CastleMinerZGame.Instance;
            IntVector3 soil;
            if (!IsPlaying(game, hud)) return;

            string text;
            Color color = Color.White;
            int farmland;
            if (FindCrop(hud, out soil))
            {
                Crop crop = CropField.Get(soil);
                farmland = CropField.FarmlandTier(soil);
                string speed = crop.Boost == null ? "" : " (" + crop.Boost.SpeedText + ")";
                if (crop.Ready)
                {
                    text = crop.Def.Name + speed + " - ready, right-click to harvest";
                    color = Color.LightGreen;
                }
                else text = crop.Def.Name + " " + Math.Min(99, (int)(100 * crop.Age / crop.Def.GrowSeconds)) + "%" + speed;
                if (!crop.Ready && (CropField.IsWatered(crop) || unchecked(Environment.TickCount - _watered) < 500)) color = Color.LightSkyBlue;
                if (crop.Stuck && !crop.Ready)
                {
                    text += " - does not grow without " + Insanium.NameWithArticle(crop.Def.Crux);
                    color = Color.Orange;
                }
                else if (farmland >= 0 && !crop.Ready) text += ", " + Farm.TierNames[farmland] + " farmland";
            }
            else
            {
                Boost boost = FindBareSoil(hud, out soil);
                ConstructionProbeClass probe = hud.ConstructionProbe;
                farmland = probe._collides && !probe.HitZombie && !probe.HitPlayer ? CropField.FarmlandTier(soil) : -1;
                Device looked = Devices.LookedAt(hud);
                // The panel of the guide says it already, and long lines would cross it.
                if (looked != null && hud.ActiveInventoryItem != null && (int)hud.ActiveInventoryItem.ItemClass.ID == Analyzer.ItemId) return;
                BuriedCrux crux = probe._collides && !probe.HitZombie && !probe.HitPlayer ? CropField.GetCrux(probe._worldIndex) : null;
                if (boost == null && farmland < 0 && looked == null && crux == null) return;
                text = looked != null ? looked.Kind.Text(looked) ?? "" : farmland < 0 ? "" : Farm.TierNames[farmland] + " farmland";
                if (boost != null) text += (farmland < 0 ? "" : ", ") + boost.Tiers.Count + (boost.Tiers.Count == 1 ? " accelerator, " : " accelerators, ") + boost.SpeedText + " growth";
                if (crux != null) text += (text.Length == 0 ? "" : ", ") + Insanium.NameOf(crux.ItemId);
            }

            SpriteFont font = game._medFont;
            float scale = Screen.Adjuster.ScaleFactor.Y;
            Rectangle screen = Screen.Adjuster.ScreenRect;
            Vector2 size = font.MeasureString(text) * scale;
            float top = screen.Center.Y + 40 * scale, most = screen.Width * 0.96f;
            if (size.X > most) { scale *= most / size.X; size *= most / size.X; }   // long lines on narrow screens
            Vector2 at = new Vector2((int)(screen.Center.X - size.X / 2), (int)top);

            batch.Begin();
            try
            {
                DrawingTools.DrawOutlinedText(batch, font, text, at, color, Color.Black, 1,
                    scale, 0f, Vector2.Zero);
            }
            finally { batch.End(); }
        }

        // ---- patches ----

        [HarmonyPatch(typeof(GameScreen), "Inialize")]
        static class ListenForLostCrops
        {
            static void Postfix()
            {
                _ownPress = false;
                CropField.Lost -= OnLost;   // once, however many worlds are entered
                CropField.Lost += OnLost;
                CropField.Unearthed -= OnUnearthed;
                CropField.Unearthed += OnUnearthed;
                CropField.Ruined -= OnRuined;
                CropField.Ruined += OnRuined;
            }
        }

        [HarmonyPatch(typeof(CastleMinerZControllerMapping), "ProcessInput")]
        static class RightClickPatch
        {
            static void Postfix(CastleMinerZControllerMapping __instance)
            {
                Farm.Guard("Harvesting", delegate { RightClick(__instance); });
            }
        }

        /// <summary>Called once for every block the local player digs up.</summary>
        [HarmonyPatch(typeof(CastleMinerZPlayerStats), "DugBlock")]
        static class DigPatch
        {
            static void Postfix(BlockTypeEnum type)
            {
                Farm.Guard("Digging", delegate
                {
                    double chance;
                    Vector3 place = IntVector3.ToVector3(InGameHUD.Instance.ConstructionProbe._worldIndex);
                    int luck = Augments.Level(AugmentKind.Luck);
                    double more = 1 + Augments.LuckDrops[luck];
                    if (type == BlockTypeEnum.BloodStone && Souls.IsInHell(place) && Chance(Farm.SouliumChance * more)) DropAt(Make(Farm.SouliumDustId, 1), place);
                    switch (type)
                    {
                        case BlockTypeEnum.GoldOre:
                        case BlockTypeEnum.IronOre:
                        case BlockTypeEnum.CopperOre:
                        case BlockTypeEnum.CoalOre:
                        case BlockTypeEnum.DiamondOre: chance = Farm.OreEssenceChance; break;
                        case BlockTypeEnum.Grass: chance = Farm.GrassEssenceChance; break;
                        default: return;
                    }
                    if (Chance(chance * more)) DropAt(Make(Farm.FirstTierEssenceId, 1), place);
                    if (type == BlockTypeEnum.Grass) return;
                    if (Chance(Farm.ShardChance * more)) DropAt(Make(Farm.ShardId, Rng.Next(1, Farm.MostShards + 1)), place);
                    if (!Chance(Augments.LuckOre[luck])) return;
                    InventoryItem extra = InGameHUD.Instance.ActiveInventoryItem.CreatesWhenDug(type, InGameHUD.Instance.ConstructionProbe._worldIndex);
                    if (extra != null) DropAt(extra, place);
                });
            }
        }

        /// <summary>Called once for a kill, only in the game of the player who made it.</summary>
        [HarmonyPatch(typeof(BaseZombie), "CreatePickup")]
        static class KillPatch
        {
            static void Postfix(BaseZombie __instance)
            {
                Farm.Guard("Soul", delegate { Souls.Killed(__instance); });
                Farm.Guard("Zombie drop", delegate
                {
                    if (Chance(Farm.KillEssenceChance))
                        DropAt(Make(Farm.FirstTierEssenceId, 1), __instance.LocalPosition + Vector3.Up);
                });
            }
        }

        [HarmonyPatch(typeof(InGameHUD), "OnDraw")]
        static class CropTextPatch
        {
            static void Postfix(InGameHUD __instance, GraphicsDevice device, SpriteBatch spriteBatch, bool ____hideUI)
            {
                if (!CropField.Active || ____hideUI) return;
                Farm.Guard("Crop text", delegate { DrawCropText(__instance, device, spriteBatch); });
            }
        }
    }
}

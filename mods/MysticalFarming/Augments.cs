using System;
using System.Collections.Generic;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Input;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>What an augment does. The number is part of the item ID: never renumber or reorder.</summary>
    public enum AugmentKind
    {
        Speed, JumpBoost, NoFallDamage, NightVision, Haste, Strength, Mining, FireResistance, Sweep, Luck, SlowFalling, Health, Flight,
        Absorption, StepAssist, Endurance, WaterBreathing, SwiftSwimming, Magnet, Tilling
    }

    public sealed class AugmentDef
    {
        public AugmentKind Kind;
        public string Name, Group, Text;        // {0} in the text is the value of the level
        public string[] Values;                 // one for each level
        public int[] Tiers;                     // the tier of the ingots and essence, by level
        public InventoryItemIDs Theme;          // the extra ingredient of the first level
        public int ThemeCount;

        /// <summary>The levels whose recipes are on the game's own list of structures. It has no room for more, so Augments.AddRecipes adds the others.</summary>
        public int FirstLevels { get { return Kind > AugmentKind.Flight ? 0 : Math.Min(Levels, 3); } }

        static readonly string[] Roman = { "I", "II", "III", "IV", "V" };

        public int Levels { get { return Tiers.Length; } }
        public int Id(int level) { return Farm.FirstAugmentId + (int)Kind * Augments.MostLevels + level - 1; }
        public string NameOf(int level) { return Name + " Augment" + (Levels == 1 ? "" : " " + Roman[level - 1]); }
        public string TextOf(int level) { return string.Format(Text, Values[level - 1]) + " Goes in an augment slot."; }
    }

    /// <summary>
    /// Augments: each armor slot has a small augment slot, which works while armor is worn there. Armor keeps and
    /// saves them, so all of this only works where armor does. The best one of a kind counts, they do not add up.
    /// </summary>
    public static class Augments
    {
        public const int MostLevels = 5;        // room in the item IDs

        static readonly int[] Three = { 2, 3, 4 };
        static readonly string[] None = { "" };

        public static readonly AugmentDef[] All =
        {
            Def(AugmentKind.Speed, "Speed", "Movement", "Walk and sprint {0} faster.", new[] { "15%", "30%", "45%" }, Three, InventoryItemIDs.Copper, 8),
            Def(AugmentKind.JumpBoost, "Jump Boost", "Movement", "Jump {0} higher.", new[] { "30%", "70%", "110%" }, Three, InventoryItemIDs.Slime, 2),
            Def(AugmentKind.NoFallDamage, "No Fall Damage", "Survival", "Falling does no damage.", None, new[] { 2 }, InventoryItemIDs.Snow, 16),
            Def(AugmentKind.NightVision, "Night Vision", "Survival", "See in the dark.", None, new[] { 1 }, InventoryItemIDs.LanternBlock, 4),
            Def(AugmentKind.Haste, "Haste", "Digging", "Dig and swing {0} faster.", new[] { "20%", "40%", "60%" }, Three, InventoryItemIDs.Gold, 4),
            Def(AugmentKind.Strength, "Strength", "Fighting", "Melee hits do {0} more damage.", new[] { "25%", "50%", "100%" }, Three, InventoryItemIDs.Diamond, 2),
            Def(AugmentKind.Mining, "Mining AOE", "Digging", "Essence tools dig {0} blocks. The reload key pauses it.", new[] { "3x3", "5x5", "7x7", "9x9" }, new[] { 2, 3, 4, 5 }, InventoryItemIDs.TNT, 2),
            Def(AugmentKind.FireResistance, "Fire Resistance", "Survival", "Lava does no damage.", None, new[] { 2 }, InventoryItemIDs.Ice, 16),
            Def(AugmentKind.Sweep, "Attack AOE", "Fighting", "Melee hits monsters within {0} blocks.", new[] { "2", "3", "4" }, Three, InventoryItemIDs.Grenade, 4),
            Def(AugmentKind.Luck, "Luck", "Digging", "Ore gives one more in {0} of cases, and more essence.", new[] { "20%", "35%", "50%" }, Three, InventoryItemIDs.Diamond, 4),
            Def(AugmentKind.SlowFalling, "Slow Falling", "Movement", "Fall slowly, without damage.", None, new[] { 3 }, InventoryItemIDs.Stick, 16),
            Def(AugmentKind.Health, "Health Boost", "Survival", "Take {0} less damage and heal faster.", new[] { "5%", "10%", "15%", "20%", "25%" }, new[] { 2, 3, 4, 5, 5 }, InventoryItemIDs.BloodStoneBlock, 2),
            Def(AugmentKind.Flight, "Flight", "Movement", "Press the fly key to fly.", None, new[] { 4 }, InventoryItemIDs.SpaceRockInventory, 8),
            Def(AugmentKind.Absorption, "Absorption", "Survival", "A shield worth {0} of your health takes damage first. Refills after 6 quiet seconds.", new[] { "10%", "15%", "20%", "30%", "40%" }, new[] { 1, 2, 3, 4, 5 }, InventoryItemIDs.Gold, 4),
            Def(AugmentKind.StepAssist, "Step Assist", "Movement", "Run up blocks at full speed, without jumping.", None, new[] { 1 }, InventoryItemIDs.WoodBlock, 16),
            Def(AugmentKind.Endurance, "Endurance", "Movement", "Sprinting and jumping use {0} less stamina.", new[] { "25%", "45%", "60%" }, new[] { 1, 2, 3 }, InventoryItemIDs.Coal, 8),
            Def(AugmentKind.WaterBreathing, "Water Breathing", "Survival", "Your air lasts forever under water.", None, new[] { 2 }, InventoryItemIDs.Ice, 8),
            Def(AugmentKind.SwiftSwimming, "Swift Swimming", "Movement", "Swim {0} faster.", new[] { "40%", "80%", "120%" }, new[] { 1, 2, 3 }, InventoryItemIDs.Slime, 1),
            Def(AugmentKind.Magnet, "Magnet", "Digging", "Items within {0} blocks fly to you, but nothing you dropped.", new[] { "4", "6", "8" }, Three, InventoryItemIDs.Iron, 8),
            Def(AugmentKind.Tilling, "Tilling AOE", "Digging", "An Essence Hoe lays {0} blocks at once.", new[] { "5x5", "7x7", "9x9" }, new[] { 1, 2, 3 }, InventoryItemIDs.DirtBlock, 32)
        };

        public static readonly float[] SpeedBonus = { 0, 0.15f, 0.30f, 0.45f }, JumpBonus = { 0, 0.15f, 0.30f, 0.45f }, HasteBonus = { 0, 0.2f, 0.4f, 0.6f },
            StrengthBonus = { 0, 0.25f, 0.5f, 1f }, SweepReach = { 0, 2f, 3f, 4f }, HealthShield = { 0, 0.05f, 0.10f, 0.15f, 0.20f, 0.25f }, HealBonus = { 0, 0.5f, 1f, 1.5f, 2f, 2.5f };
        public static readonly double[] LuckOre = { 0, 0.20, 0.35, 0.50 }, LuckDrops = { 0, 0.5, 1, 1.5 };
        const float SlowFallSpeed = 5;
        const float DarkLight = 8;              // the torch light that night vision puts everywhere, of 15

        static AugmentDef Def(AugmentKind kind, string name, string group, string text, string[] values, int[] tiers, InventoryItemIDs theme, int count)
        {
            AugmentDef d = new AugmentDef();
            d.Kind = kind; d.Name = name; d.Group = group; d.Text = text; d.Values = values; d.Tiers = tiers; d.Theme = theme; d.ThemeCount = count;
            return d;
        }

        // ---- items ----

        public static AugmentDef Find(int id, out int level)
        {
            int n = id - Farm.FirstAugmentId;
            level = n < 0 ? 0 : n % MostLevels + 1;
            if (n < 0 || n / MostLevels >= All.Length) return null;
            AugmentDef d = All[n / MostLevels];
            return level <= d.Levels ? d : null;
        }

        public static bool IsAugment(int id) { int level; return Find(id, out level) != null; }

        public static bool SameKind(int a, int b)
        {
            int level;
            AugmentDef d = Find(a, out level);
            return d != null && d == Find(b, out level);
        }

        public static void Register(CastleMinerZGame game)
        {
            Model model = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            foreach (AugmentDef def in All)
                for (int level = 1; level <= def.Levels; level++)
                {
                    int id = def.Id(level);
                    CustomItemClass item = new CustomItemClass(id, model, def.NameOf(level), def.TextOf(level), 1, Farm.TierColors[def.Tiers[level - 1]]);
                    item.Icon = Art.AugmentIcons[(int)def.Kind][level - 1];
                    item.OnUse = delegate(InGameHUD hud) { Armor.WearFromHand(hud, id); return false; };
                    CustomItems.Register(item);
                }
        }

        /// <summary>The recipes that FarmRecipes leaves out. A second level of the same tier costs twice as much.</summary>
        public static void AddRecipes()
        {
            foreach (AugmentDef a in All)
                for (int level = a.FirstLevels + 1; level <= a.Levels; level++)
                {
                    int t = a.Tiers[level - 1], much = level > 1 && a.Tiers[level - 2] == t ? 2 : 1;
                    FarmRecipes.AddTo("Augments", a.Group, a.Id(level), 1, FarmRecipes.Of(Farm.FirstTierEssenceId + t, 4 * much), FarmRecipes.Of(Farm.FirstIngotId + t, 2 * much),
                        level == 1 ? FarmRecipes.Of(a.Theme, a.ThemeCount) : FarmRecipes.Of(a.Id(level - 1), 1));
                }
        }

        /// <summary>The best level of a kind that works now, worn or drunk as a brew, or 0.</summary>
        public static int Level(AugmentKind kind)
        {
            if (!Armor.Active) return 0;
            int best = ElementBrews.Level(kind), level;
            for (int slot = Armor.Pieces; slot < Armor.Slots; slot++)
            {
                AugmentDef d = Find(Armor.Worn(slot), out level);
                if (d != null && d.Kind == kind && Armor.Works(slot)) best = Math.Max(best, level);
            }
            return best;
        }

        internal static bool Has(AugmentKind kind) { return Level(kind) > 0; }

        // ---- moving ----

        internal static bool IsMe(Player player) { return player == CastleMinerZGame.Instance.LocalPlayer; }

        /// <summary>The game sets the sideways speed anew in every frame just before this, on land and in water. Up and down it adds up, so that is left alone.</summary>
        [HarmonyPatch(typeof(Player), "UpdateAnimation")]
        [HarmonyPriority(Priority.Low)]
        static class SpeedPatch
        {
            static void Postfix(Player __instance, float walkAmount, float strafeAmount)
            {
                if (Math.Max(Math.Abs(walkAmount), Math.Abs(strafeAmount)) < 0.1f) return;
                Farm.Guard("Speed", delegate
                {
                    if (!IsMe(__instance) || __instance.FlyMode) return;
                    float faster = 1 + (__instance.InWater ? MoreAugments.SwimBonus[Level(AugmentKind.SwiftSwimming)]
                        : SpeedBonus[Level(AugmentKind.Speed)] + (Armor.FullSet ? MoreAugments.SetSpeed : 0));
                    if (faster == 1) return;
                    Vector3 v = __instance.PlayerPhysics.LocalVelocity;
                    __instance.PlayerPhysics.LocalVelocity = new Vector3(v.X * faster, v.Y, v.Z * faster);
                });
            }
        }

        [HarmonyPatch(typeof(Player), "Jump")]
        static class JumpPatch
        {
            static void Prefix(Player __instance, out float __state)
            {
                float normal = __state = __instance.JumpImpulse;
                Farm.Guard("Jump", delegate
                {
                    if (IsMe(__instance) && !__instance.FlyMode) __instance.JumpImpulse = normal * (1 + JumpBonus[Level(AugmentKind.JumpBoost)]);
                });
            }

            static void Finalizer(Player __instance, float __state) { __instance.JumpImpulse = __state; }
        }

        /// <summary>On leaving a world. A player that is kept would keep the whole old world in memory.</summary>
        internal static void Forget() { _flyer = null; MoreAugments.Forget(); ElementBrews.Forget(); }

        static Player _flyer;       // the player whom the augment lets fly, not Creative mode

        static void Fly(Player player, bool pressed)
        {
            if (CastleMinerZGame.Instance.GameMode == GameModeTypes.Creative) return;
            bool can = Has(AugmentKind.Flight);
            if (can && pressed)
            {
                player.FlyMode = !player.FlyMode;
                _flyer = player.FlyMode ? player : null;
            }
            else if (!can && _flyer == player)
            {
                player.FlyMode = false;
                _flyer = null;
            }
        }

        [HarmonyPatch(typeof(Player), "ProcessInput")]
        static class InputPatch
        {
            static void Postfix(Player __instance, FPSControllerMapping controller)
            {
                Farm.Guard("Flying and falling", delegate
                {
                    if (!IsMe(__instance)) return;
                    CastleMinerZControllerMapping keys = controller as CastleMinerZControllerMapping;
                    Fly(__instance, keys != null && keys.FlyMode.Pressed && !__instance.Dead);
                    if (__instance.FlyMode || !Has(AugmentKind.SlowFalling)) return;
                    Vector3 v = __instance.PlayerPhysics.WorldVelocity;
                    if (v.Y < -SlowFallSpeed) __instance.PlayerPhysics.WorldVelocity = new Vector3(v.X, -SlowFallSpeed, v.Z);
                });
            }
        }

        // ---- damage ----

        /// <summary>What is left of some damage. The game tells falls and lava apart only by the place the damage comes from.</summary>
        internal static float Lessen(float damage, Vector3 from, Vector3 local, Vector3 world)
        {
            if (from == local - Vector3.UnitY)
            {
                if (Has(AugmentKind.NoFallDamage) || Has(AugmentKind.SlowFalling)) return 0;
                // A higher jump must not hurt by itself.
                damage -= 0.08f * Level(AugmentKind.JumpBoost);
            }
            else if (from == world - new Vector3(0, 10, 0) && Has(AugmentKind.FireResistance)) return 0;
            return Math.Max(0, damage) * (1 - Math.Max(HealthShield[Level(AugmentKind.Health)], ElementBrews.Shield));
        }

        [HarmonyPatch(typeof(InGameHUD), "ApplyDamage")]
        [HarmonyPriority(Priority.First)]
        static class DamagePatch
        {
            static bool Prefix(InGameHUD __instance, ref float damageAmount, Vector3 damageSource)
            {
                float left = damageAmount;
                if (left <= 0 || !Armor.Active) return true;
                Farm.Guard("Damage", delegate { left = Lessen(left, damageSource, __instance.LocalPlayer.LocalPosition, __instance.LocalPlayer.WorldPosition); });
                damageAmount = left;
                return left > 0;        // no damage: no sound and no red flash either
            }
        }

        [HarmonyPatch(typeof(InGameHUD), "OnUpdate")]
        static class HealPatch
        {
            static void Postfix(InGameHUD __instance, GameTime gameTime)
            {
                Farm.Guard("Healing", delegate
                {
                    NightVision.Update();
                    MoreAugments.Update(__instance, (float)gameTime.ElapsedGameTime.TotalSeconds);
                    int level = Level(AugmentKind.Health);
                    if (level == 0 || __instance.LocalPlayer.Dead || __instance.PlayerHealth >= 1 || !__instance.HealthRecoverTimer.Expired) return;
                    __instance.PlayerHealth = Math.Min(1, __instance.PlayerHealth + HealBonus[level] * __instance.HealthRecoverRate * (float)gameTime.ElapsedGameTime.TotalSeconds);
                });
            }
        }

        // ---- fighting ----

        /// <summary>The item class holds the damage, so it is changed only while the hit lasts. Finalizers run after every postfix, so also after the sweep.</summary>
        [HarmonyPatch(typeof(InGameHUD), "Melee")]
        static class StrengthPatch
        {
            static void Prefix(InventoryItem tool, out float __state)
            {
                float normal = __state = tool.ItemClass.EnemyDamage;
                Farm.Guard("Strength", delegate { tool.ItemClass.EnemyDamage = normal * (1 + StrengthBonus[Level(AugmentKind.Strength)]); });
            }

            static void Finalizer(InventoryItem tool, float __state) { tool.ItemClass.EnemyDamage = __state; }
        }

        // ---- digging ----

        /// <summary>Runs the clocks of the held tool faster. Guns use the same clock between shots, so they are left out.</summary>
        [HarmonyPatch(typeof(InventoryItem), "Update")]
        static class HastePatch
        {
            static readonly System.Reflection.MethodInfo CoolDown = AccessTools.PropertyGetter(typeof(InventoryItem), "CoolDownTimer");

            // For every item in the inventory in every frame, so nothing is allocated unless there is something to do.
            static void Postfix(InventoryItem __instance, GameTime gameTime)
            {
                int level = Level(AugmentKind.Haste);
                if (level > 0) Run(__instance, gameTime, level);
            }

            static void Run(InventoryItem __instance, GameTime gameTime, int level)
            {
                Farm.Guard("Haste", delegate
                {
                    if (!__instance.ItemClass.IsMeleeWeapon || __instance is GunInventoryItem) return;
                    TimeSpan more = TimeSpan.FromSeconds(gameTime.ElapsedGameTime.TotalSeconds * HasteBonus[level]);
                    if (__instance.DigTime > TimeSpan.Zero) __instance.DigTime += more;
                    ((DNA.Timers.OneShotTimer)CoolDown.Invoke(__instance, null)).Update(more);
                });
            }
        }

        static bool _digging;       // while the blocks around are dug, which must not start this again

        /// <summary>Only what the world is made of, so that nothing somebody built is torn down by accident.</summary>
        static bool IsNatural(BlockTypeEnum type)
        {
            switch (type)
            {
                case BlockTypeEnum.Dirt: case BlockTypeEnum.Grass: case BlockTypeEnum.Sand: case BlockTypeEnum.Snow: case BlockTypeEnum.Ice:
                case BlockTypeEnum.Rock: case BlockTypeEnum.Log: case BlockTypeEnum.Leaves: case BlockTypeEnum.CoalOre: case BlockTypeEnum.CopperOre:
                case BlockTypeEnum.IronOre: case BlockTypeEnum.GoldOre: case BlockTypeEnum.DiamondOre: case BlockTypeEnum.BloodStone:
                case BlockTypeEnum.SpaceRock: case BlockTypeEnum.Slime: return true;
                default: return false;
            }
        }

        /// <summary>The other blocks of a square around a block, in the plane of the face that was hit.</summary>
        public static IEnumerable<IntVector3> Square(IntVector3 middle, BlockFace face, int reach)
        {
            for (int a = -reach; a <= reach; a++)
                for (int b = -reach; b <= reach; b++)
                {
                    if (a == 0 && b == 0) continue;
                    if (face == BlockFace.POSY || face == BlockFace.NEGY) yield return new IntVector3(middle.X + a, middle.Y, middle.Z + b);
                    else if (face == BlockFace.POSX || face == BlockFace.NEGX) yield return new IntVector3(middle.X, middle.Y + a, middle.Z + b);
                    else yield return new IntVector3(middle.X + a, middle.Y + b, middle.Z);
                }
        }

        /// <summary>The More Blocks mod keeps its blocks as rock, sand or wood with a mark: slabs, stairs, cobblestone and bricks are never natural.</summary>
        static bool IsBuilt(IntVector3 at, BlockTypeEnum type)
        {
            const int Cobblestone = 9, CrackedBricks = 13;      // the numbers of More Blocks, which never change
            if (type != BlockTypeEnum.Rock && type != BlockTypeEnum.Sand) return false;
            int look, shape;
            BlockLooks.Get(at.X, at.Y, at.Z, out look, out shape);
            return shape != 0 || look >= Cobblestone && look <= CrackedBricks;
        }

        internal static bool IsEssenceTool(InventoryItem tool)
        {
            int kind, tier;
            return Tools.Find((int)tool.ItemClass.ID, out kind, out tier) && kind < Farm.ToolsLike.Length || Sickles.PaxelTier(tool) >= 0;     // sickles have an area of their own
        }

        /// <summary>Digs the blocks around with the game's own method, by moving its aim to each of them for a moment.</summary>
        static void DigAround(InGameHUD hud, InventoryItem tool, BlockTypeEnum dug)
        {
            ConstructionProbeClass probe = hud.ConstructionProbe;
            BlockTerrain terrain = BlockTerrain.Instance;
            IntVector3 middle = probe._worldIndex;
            // Nothing that takes much longer than the block that was dug.
            TimeSpan longest = tool.TimeToDig(dug) + TimeSpan.FromSeconds(0.5);
            _digging = true;
            try
            {
                foreach (IntVector3 at in Square(middle, probe._inFace, Comfort.MiningLevel))
                {
                    if (!terrain.IsIndexValid(IntVector3.Subtract(at, terrain._worldMin))) continue;
                    BlockTypeEnum type = terrain.GetBlockWithChanges(at);
                    if (!IsNatural(type) || tool.TimeToDig(type) > longest || IsBuilt(at, type)) continue;
                    if (CropField.Get(at) != null || CropField.GetBoost(at) != null || CropField.GetCrux(at) != null || CropField.FarmlandTier(at) >= 0 || Devices.At(at) != null) continue;
                    probe._worldIndex = at;
                    hud.Dig(tool, true);
                }
            }
            finally
            {
                probe._worldIndex = middle;
                _digging = false;
            }
        }

        [HarmonyPatch(typeof(InGameHUD), "Dig")]
        static class MiningPatch
        {
            static void Prefix(InGameHUD __instance, InventoryItem tool, bool effective, out BlockTypeEnum __state)
            {
                BlockTypeEnum type = BlockTypeEnum.Empty;
                if (effective && !_digging)
                    Farm.Guard("Mining", delegate
                    {
                        if (__instance.ConstructionProbe._collides && IsEssenceTool(tool) && Comfort.MiningLevel > 0)
                            type = BlockTerrain.Instance.GetBlockWithChanges(__instance.ConstructionProbe._worldIndex);
                    });
                __state = type;
            }

            static void Postfix(InGameHUD __instance, InventoryItem tool, BlockTypeEnum __state)
            {
                if (_digging || !IsNatural(__state)) return;
                Farm.Guard("Mining around", delegate { DigAround(__instance, tool, __state); });
            }
        }

        /// <summary>One sound and one puff of dust are enough for a whole square.</summary>
        [HarmonyPatch(typeof(DigMessage), "Send")]
        static class QuietPatch
        {
            static bool Prefix() { return !_digging; }
        }

        // ---- night vision ----

        /// <summary>
        /// The light of the world is built into its geometry. So everything counts as lit a little while this is
        /// on, and switching it makes the game build the geometry again, a few chunks at a time, nearest first.
        /// Monsters and saved worlds do not notice.
        /// </summary>
        static class NightVision
        {
            const int AtOnce = 8;
            static volatile bool _on;
            static BlockTerrain _terrain;
            static List<IntVector3> _left = new List<IntVector3>();     // corners of the chunks still to do

            internal static void Update()
            {
                BlockTerrain terrain = BlockTerrain.Instance;
                bool on = Has(AugmentKind.NightVision);
                if (terrain == null || on == _on && _left.Count == 0) return;
                if (on != _on || terrain != _terrain)
                {
                    _on = on;
                    _terrain = terrain;
                    _left = Corners(terrain);
                }
                Rebuild(terrain);
            }

            static List<IntVector3> Corners(BlockTerrain terrain)
            {
                List<IntVector3> all = new List<IntVector3>();
                for (int i = 0; i < terrain._chunks.Length; i++) all.Add(IntVector3.Add(terrain._worldMin, terrain.MakeIndexVectorFromChunkIndex(i)));
                Vector3 eye = CastleMinerZGame.Instance.LocalPlayer.WorldPosition;
                Comparison<IntVector3> nearest = delegate(IntVector3 a, IntVector3 b) { return Far(a, eye).CompareTo(Far(b, eye)); };
                all.Sort(nearest);
                return all;
            }

            static float Far(IntVector3 corner, Vector3 eye)
            {
                float x = corner.X + 8 - eye.X, z = corner.Z + 8 - eye.Z;
                return x * x + z * z;
            }

            /// <summary>Only between the game's own jobs, the same way it queues a chunk after lighting it.</summary>
            static void Rebuild(BlockTerrain terrain)
            {
                if (!terrain.IsReady || terrain.Calculating) return;
                BlockTerrain.ChunkActionPool pool = (BlockTerrain.ChunkActionPool)AccessTools.Field(typeof(BlockTerrain), "_computeGeometryPool").GetValue(terrain);
                if (!pool.Empty) return;
                int count = 0;
                for (int i = 0; i < _left.Count && count < AtOnce; i++)
                {
                    IntVector3 at = IntVector3.Subtract(_left[i], terrain._worldMin);
                    if (terrain.IsIndexValid(at))
                    {
                        int chunk = terrain.MakeChunkIndexFromIndexVector(at);
                        // One that is not there yet is lit correctly when it is loaded. A busy one waits.
                        if (terrain._chunks[chunk]._action == BlockTerrain.NextChunkAction.NONE)
                        {
                            if (terrain._chunks[chunk]._numUsers.Value != 0) continue;
                            terrain._chunks[chunk]._numUsers.Increment();
                            pool.Add(chunk);
                            count++;
                        }
                        else if (terrain._chunks[chunk]._action > BlockTerrain.NextChunkAction.COMPUTING_LIGHTING) continue;
                    }
                    _left.RemoveAt(i--);
                }
                if (count > 0) pool.Drain();
            }

            static void Brighten(float[] torch, float least)
            {
                if (!_on) return;
                for (int i = 0; i < torch.Length; i++) if (torch[i] >= 0 && torch[i] < least) torch[i] = least;    // below 0: solid
            }

            // Both run on the game's worker threads.
            [HarmonyPatch(typeof(BlockTerrain), "FillFaceLightTable")]
            static class BlocksPatch
            {
                static void Postfix(ref float[] torch) { Brighten(torch, DarkLight); }
            }

            [HarmonyPatch(typeof(BlockTerrain), "FillCubeLightTable")]
            static class FiguresPatch
            {
                static void Postfix(ref float[] torch) { Brighten(torch, DarkLight / 15); }
            }
        }
    }
}

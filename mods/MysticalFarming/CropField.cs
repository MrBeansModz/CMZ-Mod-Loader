using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>What belongs to one block of the world, and what becomes of it when that block is another one.</summary>
    public abstract class Rooted
    {
        internal int BadChecks;         // in a row with the wrong block. Above 0 it is not drawn
        internal bool Dug;              // its block was changed during play, but the player was too far away for the drop
        /// <summary>It is kept, but as good as not there.</summary>
        internal bool Asleep { get { return BadChecks >= 2; } }

        /// <summary>About once a second. True if it was dug up and still has to come out.</summary>
        internal bool Check(bool loaded, bool good)
        {
            if (!loaded) { if (!Asleep) BadChecks = 0; return false; }
            if (good) { BadChecks = 0; Dug = false; return false; }
            if (!Asleep) BadChecks++;
            return Asleep && Dug;
        }
    }

    public class Crop : Rooted
    {
        public CropDef Def;
        public double Age;      // seconds of play time
        public int Stage;
        public bool Ready { get { return Stage >= Farm.Stages - 1; } }

        internal Boost Boost;   // the accelerators below, or null
        internal BuriedCrux Crux;       // under the soil, or null
        /// <summary>It is a star crop and its crux is not there: nothing makes it grow.</summary>
        public bool Stuck { get { return Def.Crux != 0 && (Crux == null || Crux.ItemId != Def.Crux); } }
        internal double Watered;        // growth from water in the round of ticks WaterRound, see CropField.Moisten
        internal int WaterRound;

        internal void Tick(double seconds) { Grow(Boost == null ? seconds : seconds * Boost.Speed); }

        internal void Grow(double seconds) { if (!Stuck) Restore(Age + seconds); }

        internal void Restore(double age)
        {
            Age = Math.Min(age, Def.GrowSeconds);
            Stage = StageAt(Age, Def.GrowSeconds);
        }

        internal void SetStage(int stage)
        {
            Stage = stage;
            Age = Def.GrowSeconds * stage / (Farm.Stages - 1);
        }

        /// <summary>The last stage is reached exactly at growSeconds. The epsilon absorbs rounding in SetStage.</summary>
        internal static int StageAt(double age, double growSeconds)
        {
            int stage = (int)Math.Floor(age / growSeconds * (Farm.Stages - 1) + 1e-6);
            return Math.Max(0, Math.Min(Farm.Stages - 1, stage));
        }
    }

    /// <summary>The growth accelerators under one block of soil, in the order they were buried. Never empty while in use.</summary>
    public class Boost : Rooted
    {
        readonly List<int> _tiers = new List<int>();

        public IList<int> Tiers { get { return _tiers; } }
        public double Speed = 1;        // of the crop above: 1 = normal
        public int TopTier;             // index of the best one
        public string SpeedText;        // kept ready, because it is drawn every frame

        internal void Add(int tier)
        {
            _tiers.Add(tier);
            Refresh();
        }

        internal void RemoveLast()
        {
            _tiers.RemoveAt(_tiers.Count - 1);
            Refresh();
        }

        void Refresh()
        {
            Speed = 1;
            TopTier = 0;
            foreach (int tier in _tiers)
            {
                Speed += Farm.AcceleratorSpeed[tier];
                TopTier = Math.Max(TopTier, tier);
            }
            SpeedText = Speed.ToString("0.0#", CultureInfo.InvariantCulture) + "x";
        }
    }

    /// <summary>Soil that was given an essence. It stays farmland until it is dug up.</summary>
    public class Farmland : Rooted
    {
        public int Tier;                // index, 0-5
    }

    /// <summary>For tables by block. The game's own hash of a position is the same for a whole row of blocks in a field, and comparing it
    /// allocates memory, which adds up with a thousand crops that are looked up in every frame.</summary>
    sealed class BlockComparer : IEqualityComparer<IntVector3>
    {
        public static readonly BlockComparer One = new BlockComparer();
        public bool Equals(IntVector3 a, IntVector3 b) { return a.X == b.X && a.Y == b.Y && a.Z == b.Z; }
        public int GetHashCode(IntVector3 p) { return unchecked((p.X * 73856093) ^ (p.Y * 19349663) ^ (p.Z * 83492791)); }
    }

    /// <summary>All crops, accelerators and farmland of the current world. Positions are the SOIL block; the plant stands in the cell above. Main thread only.</summary>
    public static partial class CropField
    {
        const double TickSeconds = 0.5;
        const double SoilCheckSeconds = 1.0;
        const double MaxFrameSeconds = 0.25;    // a long hitch does not grow crops
        const double GrowthSaveSeconds = 60.0;  // planting and harvesting are saved sooner
        const float DropDistance = 24f;         // items on the ground vanish after 30 seconds, so the player must be near

        struct BlockChange
        {
            public IntVector3 Position;
            public BlockTypeEnum Type;
        }

        static readonly ConcurrentQueue<BlockChange> Changes = new ConcurrentQueue<BlockChange>();
        static volatile CropState _state;       // null = farming is off
        static double _sinceTick, _sinceSoilCheck, _sinceSave;

        /// <summary>True only in a persisted, offline, hosted world.</summary>
        public static bool Active { get { return _state != null; } }

        /// <summary>Raised after a crop is destroyed because its soil went away or its cell was filled.</summary>
        public static event Action<IntVector3, Crop> Lost;

        /// <summary>Raised after accelerators came out of the ground because their soil went away.</summary>
        public static event Action<IntVector3, Boost> Unearthed;

        /// <summary>Raised after farmland is gone because its soil went away.</summary>
        public static event Action<IntVector3, Farmland> Ruined;

        internal static Dictionary<IntVector3, Farmland> AllFarmland
        {
            get { CropState s = _state; return s == null ? null : s.Farmland; }
        }

        internal static Dictionary<IntVector3, Crop> All
        {
            get { CropState s = _state; return s == null ? null : s.Crops; }
        }

        internal static Dictionary<IntVector3, Boost> AllBoosts
        {
            get { CropState s = _state; return s == null ? null : s.Boosts; }
        }

        /// <summary>The crop there, or null. One that sleeps does not count (see CheckSoil).</summary>
        public static Crop Get(IntVector3 soil)
        {
            Crop crop;
            CropState s = _state;
            return s != null && s.Crops.TryGetValue(soil, out crop) && !crop.Asleep ? crop : null;
        }

        /// <summary>Whether the only thing missing for this crop is its own farmland.</summary>
        public static bool LacksFarmland(IntVector3 soil, CropDef def)
        {
            return def.NeedsFarmland && FarmlandTier(soil) != def.Tier - 1 && Get(soil) == null && IsLoaded(soil) && IsLoaded(Above(soil)) && SoilAndCellAreGood(soil);
        }

        /// <summary>Checks soil type, farmland for the crops that need it, loaded chunk, free cell. Does not touch inventory.</summary>
        public static bool TryPlant(IntVector3 soil, CropDef def)
        {
            CropState s = _state;
            if (s == null || def == null || s.Crops.ContainsKey(soil)) return false;
            if (!IsLoaded(soil) || !IsLoaded(Above(soil)) || !SoilAndCellAreGood(soil)) return false;

            if (def.NeedsFarmland && FarmlandTier(soil) != def.Tier - 1) return false;

            Crop crop = new Crop();
            crop.Def = def;
            s.Cruxes.TryGetValue(soil, out crop.Crux);
            if (crop.Stuck) return false;
            s.Boosts.TryGetValue(soil, out crop.Boost);
            s.Crops[soil] = crop;
            s.Dirty = true;
            return true;
        }

        /// <summary>If ready: back to stage 0 and returns true.</summary>
        public static bool TryHarvest(IntVector3 soil)
        {
            Crop crop = Get(soil);
            if (crop == null || !crop.Ready) return false;
            crop.SetStage(0);
            _state.Dirty = true;
            return true;
        }

        /// <summary>Advances one stage, or to the end. False if there is no crop or it is ready.</summary>
        public static bool TryFertilize(IntVector3 soil, bool fully)
        {
            Crop crop = Get(soil);
            if (crop == null || crop.Ready || crop.Def.Crux != 0) return false;
            crop.SetStage(fully ? Farm.Stages - 1 : crop.Stage + 1);
            _state.Dirty = true;
            return true;
        }

        /// <summary>Grows every crop around a block. False if there is none that can still grow. Not a change worth
        /// saving at once: like all growth it is written once a minute.</summary>
        public static bool Water(IntVector3 middle, int reach, double seconds)
        {
            bool any = false;
            foreach (IntVector3 soil in Around(middle, reach))
            {
                Crop crop = Get(soil);
                if (crop == null || crop.Ready || crop.Stuck) continue;
                Pour(crop, seconds);
                any = true;
            }
            return any;
        }

        /// <summary>A square of blocks, one step up and down, so terraces count too.</summary>
        internal static IEnumerable<IntVector3> Around(IntVector3 middle, int reach)
        {
            for (int y = -1; y <= 1; y++)
                for (int z = -reach; z <= reach; z++)
                    for (int x = -reach; x <= reach; x++) yield return new IntVector3(middle.X + x, middle.Y + y, middle.Z + z);
        }

        /// <summary>The tier index of the farmland there, or -1 for plain soil.</summary>
        public static int FarmlandTier(IntVector3 soil)
        {
            Farmland land;
            CropState s = _state;
            if (s == null || !s.Farmland.TryGetValue(soil, out land)) return -1;
            return IsSoil(BlockTerrain.Instance.GetBlockWithChanges(soil)) ? land.Tier : -1;
        }

        /// <summary>Makes soil into farmland, or into better farmland. Does not touch inventory.</summary>
        public static bool TryEnrich(IntVector3 soil, int tier)
        {
            CropState s = _state;
            if (s == null || !IsLoaded(soil) || !IsSoil(BlockTerrain.Instance.GetBlockWithChanges(soil))) return false;
            Farmland land;
            if (!s.Farmland.TryGetValue(soil, out land)) s.Farmland[soil] = land = new Farmland();
            else if (land.Tier >= tier) return false;
            land.Tier = tier;
            s.Dirty = true;
            return true;
        }

        /// <summary>The accelerators under a block that is still soil, or null.</summary>
        public static Boost GetBoost(IntVector3 soil)
        {
            Boost boost;
            CropState s = _state;
            if (s == null || !s.Boosts.TryGetValue(soil, out boost)) return null;
            return IsSoil(BlockTerrain.Instance.GetBlockWithChanges(soil)) ? boost : null;
        }

        /// <summary>Checks soil type, loaded chunk and free room. Does not touch inventory.</summary>
        public static bool TryBury(IntVector3 soil, int tier)
        {
            CropState s = _state;
            if (s == null || !IsLoaded(soil) || !IsSoil(BlockTerrain.Instance.GetBlockWithChanges(soil))) return false;
            Boost boost;
            if (!s.Boosts.TryGetValue(soil, out boost)) boost = new Boost();
            if (boost.Tiers.Count >= Farm.MaxAccelerators) return false;

            boost.Add(tier);
            s.Boosts[soil] = boost;
            Crop crop;
            if (s.Crops.TryGetValue(soil, out crop)) crop.Boost = boost;
            s.Dirty = true;
            return true;
        }

        /// <summary>Takes out the accelerator that was buried last. False if there is none.</summary>
        public static bool TryDigOutLast(IntVector3 soil)
        {
            Boost boost = GetBoost(soil);
            if (boost == null) return false;
            boost.RemoveLast();
            if (boost.Tiers.Count == 0)
            {
                _state.Boosts.Remove(soil);
                Crop crop;
                if (_state.Crops.TryGetValue(soil, out crop)) crop.Boost = null;
            }
            _state.Dirty = true;
            return true;
        }

        internal static IntVector3 Above(IntVector3 p) { return new IntVector3(p.X, p.Y + 1, p.Z); }
        static IntVector3 Below(IntVector3 p) { return new IntVector3(p.X, p.Y - 1, p.Z); }

        static bool IsSoil(BlockTypeEnum type)
        {
            return type == BlockTypeEnum.Dirt || type == BlockTypeEnum.Grass;
        }

        /// <summary>Whether the block data there is real. Unloaded positions read as empty, which must never kill a crop.</summary>
        internal static bool IsLoaded(IntVector3 p)
        {
            BlockTerrain t = BlockTerrain.Instance;
            if (t == null || !t.IsReady) return false;
            int i = t.MakeChunkIndexFromWorldIndexVector(p);
            return i >= 0 && t._chunks[i]._action > BlockTerrain.NextChunkAction.COMPUTING_BLOCKS;
        }

        static bool SoilAndCellAreGood(IntVector3 soil)
        {
            BlockTerrain t = BlockTerrain.Instance;
            return IsSoil(t.GetBlockWithChanges(soil)) && t.GetBlockWithChanges(Above(soil)) == BlockTypeEnum.Empty;
        }

        // ---- world lifetime ----

        internal static void EnterWorld(GameScreen screen)
        {
            LeaveWorld();

            CastleMinerZGame game = CastleMinerZGame.Instance;
            WorldInfo world = game.CurrentWorld;
            if (game.GameMode == GameModeTypes.Endurance || world == null || world.SavePath == null) return;
            if (game.IsOnlineGame || game.MyNetworkGamer == null || !game.MyNetworkGamer.IsHost) return;

            CropState state = CropStore.Load(PathFor(world));
            if (state == null || !CruxStore.Load(FileFor(world, ".cruxes"), state)) return;          // the reason is in the log

            BlockChange stale;
            while (Changes.TryDequeue(out stale)) { }
            _sinceTick = _sinceSoilCheck = _sinceSave = 0;
            _sleepers = _sleepersFor = 0;
            _toldSleepers = false;
            screen.mainScene.Children.Add(new CropRenderer());
            _state = state;
            Devices.EnterWorld(FileFor(world, ".devices"), screen);
            Arrows.EnterWorld(screen);
            Farm.Guard("Comfort settings", delegate { Comfort.EnterWorld(FileFor(world, ".comfort")); });
            Log.Info("[MysticalFarming] " + state.Crops.Count + " crop(s) and " + state.Boosts.Count + " accelerated and " + state.Farmland.Count + " farmland block(s) in this world");
        }

        /// <summary>Saves and switches farming off. The renderer goes away with the world's scene.</summary>
        internal static void LeaveWorld()
        {
            try { Save(true); }
            finally
            {
                Farm.Guard("Leaving the devices", Devices.LeaveWorld);
                Farm.Guard("Leaving the arrows", Arrows.LeaveWorld);
                Augments.Forget();
                _state = null;
            }
        }

        /// <summary>The game saves every 10 seconds. Growth alone is written once a minute.</summary>
        internal static void Save(bool force)
        {
            CropState s = _state;
            if (s == null) return;
            if (!s.Dirty && !(s.Crops.Count > 0 && (force ? _sinceSave > 0 : _sinceSave >= GrowthSaveSeconds))) return;
            CropStore.Save(s);
            CruxStore.Save(s);
            s.Dirty = false;
            _sinceSave = 0;
        }

        /// <summary>
        /// Closing the window does not save the inventory. What was planted, buried or taken since the last save
        /// is then left out here too, or it would be lost or doubled in the next session.
        /// </summary>
        internal static void SaveOnExit(bool inventorySaved)
        {
            CropState s = _state;
            if (s == null) return;
            Farm.Guard("Saving devices on exit", delegate { Devices.SaveOnExit(inventorySaved); });
            if (inventorySaved || !s.Dirty) Save(true);
        }

        internal static void WorldDeleted(WorldInfo world)
        {
            if (world != null && world.SavePath != null) 
            {
                CropStore.SetAside(PathFor(world), "deleted");
                CropStore.SetAside(FileFor(world, ".devices"), "deleted");
                CropStore.SetAside(FileFor(world, ".cruxes"), "deleted");
                CropStore.SetAside(FileFor(world, ".comfort"), "deleted");
            }
        }

        static string PathFor(WorldInfo world) { return FileFor(world, ".crops"); }

        /// <summary>The mod's own file of this kind for a world.</summary>
        internal static string FileFor(WorldInfo world, string extension)
        {
            return Path.Combine(Path.Combine(MysticalFarmingMod.Instance.Info.Folder, "worlds"),
                Path.GetFileName(world.SavePath) + extension);
        }

        // ---- per frame ----

        /// <summary>May be called from any thread.</summary>
        internal static void BlockChanged(IntVector3 position, BlockTypeEnum type)
        {
            if (_state == null) return;
            BlockChange c;
            c.Position = position;
            c.Type = type;
            Changes.Enqueue(c);
        }

        internal static void Update(GameTime time)
        {
            CropState s = _state;
            if (s == null) return;

            // What drops now must be gone from our files too. While the game saves, and after Quit, that is not so: it waits.
            bool wait = Devices.Saving || CastleMinerZGame.Instance.LocalPlayer.FinalSaveRegistered;
            BlockChange c;
            while (!wait && Changes.TryDequeue(out c))
            {
                Devices.BlockChanged(c.Position, c.Type);
                if (!IsSoil(c.Type))
                {
                    Destroy(s, c.Position);
                    Unearth(s, c.Position);
                    Ruin(s, c.Position);
                    Uproot(s, c.Position);
                }
                if (c.Type != BlockTypeEnum.Empty) Destroy(s, Below(c.Position));
            }

            double seconds = Math.Max(0, Math.Min(MaxFrameSeconds, time.ElapsedGameTime.TotalSeconds));
            Devices.Update(seconds);
            _sinceTick += seconds;
            _sinceSoilCheck += seconds;
            _sinceSave += seconds;

            if (_sinceTick >= TickSeconds)
            {
                foreach (Crop crop in s.Crops.Values) if (!crop.Asleep) crop.Tick(_sinceTick);
                s.PlaySeconds += _sinceTick;
                _sinceTick = 0;
            }
            if (_sinceSoilCheck >= SoilCheckSeconds && !wait)
            {
                _sinceSoilCheck = 0;
                CheckSoil(s);
            }
        }

        /// <summary>
        /// Finds what has the wrong block under it. Only a change that was seen during play takes anything out of the ground (see Dug).
        /// Everything else sleeps: it is hidden, does nothing, stays in the file, and is back as soon as its block is. Another mod that makes
        /// the land may have been switched off, and then a whole farm is over the wrong blocks. Needs two bad checks in a row,
        /// because the loaded window can move while it is being read.
        /// </summary>
        static void CheckSoil(CropState s)
        {
            List<IntVector3> gone = null;
            int crops = 0;
            foreach (KeyValuePair<IntVector3, Crop> kv in s.Crops)
            {
                if (Check(kv.Key, kv.Value, true)) (gone ?? (gone = new List<IntVector3>())).Add(kv.Key);
                if (kv.Value.Asleep && !kv.Value.Dug) crops++;
            }
            if (gone != null) foreach (IntVector3 p in gone) Destroy(s, p);

            // The cell above does not matter to accelerators: they stay under a block that is built there.
            gone = null;
            foreach (KeyValuePair<IntVector3, Boost> kv in s.Boosts)
                if (Check(kv.Key, kv.Value, false)) (gone ?? (gone = new List<IntVector3>())).Add(kv.Key);
            if (gone != null) foreach (IntVector3 p in gone) Unearth(s, p);

            gone = null;
            foreach (KeyValuePair<IntVector3, Farmland> kv in s.Farmland)
                if (Check(kv.Key, kv.Value, false)) (gone ?? (gone = new List<IntVector3>())).Add(kv.Key);
            if (gone != null) foreach (IntVector3 p in gone) Ruin(s, p);

            gone = null;
            foreach (KeyValuePair<IntVector3, BuriedCrux> kv in s.Cruxes)
                if (Check(kv.Key, kv.Value, false)) (gone ?? (gone = new List<IntVector3>())).Add(kv.Key);
            if (gone != null) foreach (IntVector3 p in gone) Uproot(s, p);

            TellSleepers(crops, Devices.Sleeping);
        }

        /// <summary>True if it was dug up and still has to come out.</summary>
        static bool Check(IntVector3 at, Rooted thing, bool cellToo)
        {
            bool loaded = IsLoaded(at);
            return thing.Check(loaded, loaded && (cellToo ? SoilAndCellAreGood(at) : IsSoil(BlockTerrain.Instance.GetBlockWithChanges(at))));
        }

        static int _sleepers, _sleepersFor;
        static bool _toldSleepers;

        /// <summary>Once in each world, when their number has been the same for a few seconds.</summary>
        static void TellSleepers(int crops, int devices)
        {
            int all = crops + devices;
            _sleepersFor = all == _sleepers ? _sleepersFor + 1 : 0;
            _sleepers = all;
            if (_toldSleepers || all == 0 || _sleepersFor < 5) return;
            _toldSleepers = true;
            Log.Warn("[MysticalFarming] " + crops + " crop(s) and " + devices + " device(s) sleep, because other blocks are under them now. They stay in the file.");
            Console.WriteLine(all + " of your crops and machines are hidden, because the land under them is different.");
            Console.WriteLine("They are safe. Turn the mod that made the land back on, or put their blocks back.");
        }

        static bool TooFarToDrop(IntVector3 soil)
        {
            Vector3 player = CastleMinerZGame.Instance.LocalPlayer.WorldPosition;
            return Vector3.DistanceSquared(player, IntVector3.ToVector3(soil)) > DropDistance * DropDistance;
        }

        /// <summary>Gives the essence back. Far from the player it waits, like the accelerators.</summary>
        static void Ruin(CropState s, IntVector3 soil)
        {
            Farmland land;
            if (!s.Farmland.TryGetValue(soil, out land)) return;
            land.Dug = true;
            if (TooFarToDrop(soil)) return;
            s.Farmland.Remove(soil);
            s.Dirty = true;
            Action<IntVector3, Farmland> ruined = Ruined;
            if (ruined != null) Farm.Guard("CropField.Ruined", delegate { ruined(soil, land); });
        }

        /// <summary>Gives the accelerators back as items. Far from the player they stay recorded, and CheckSoil tries again.</summary>
        static void Unearth(CropState s, IntVector3 soil)
        {
            Boost boost;
            if (!s.Boosts.TryGetValue(soil, out boost)) return;
            boost.Dug = true;
            if (TooFarToDrop(soil)) return;

            s.Boosts.Remove(soil);
            s.Dirty = true;
            Action<IntVector3, Boost> unearthed = Unearthed;
            if (unearthed != null) Farm.Guard("CropField.Unearthed", delegate { unearthed(soil, boost); });
        }

        /// <summary>Gives the seed back. Far from the player the crop waits, like the accelerators.</summary>
        static void Destroy(CropState s, IntVector3 soil)
        {
            Crop crop;
            if (!s.Crops.TryGetValue(soil, out crop)) return;
            crop.Dug = true;
            if (TooFarToDrop(soil)) return;
            s.Crops.Remove(soil);
            s.Dirty = true;
            Action<IntVector3, Crop> lost = Lost;
            if (lost != null) Farm.Guard("CropField.Lost", delegate { lost(soil, crop); });
        }
    }

    [HarmonyPatch(typeof(GameScreen), "Inialize")]
    static class CropWorldEnterPatch
    {
        static void Postfix(GameScreen __instance)
        {
            Farm.Guard("Entering a world", delegate { CropField.EnterWorld(__instance); });
        }
    }

    [HarmonyPatch(typeof(GameScreen), "Update")]
    static class CropUpdatePatch
    {
        static void Postfix(GameScreen __instance, GameTime gameTime)
        {
            // Update can end the game itself, so make sure this is still the live screen.
            if (!CropField.Active || CastleMinerZGame.Instance.GameScreen != __instance) return;
            Farm.Guard("Growing crops", delegate { CropField.Update(gameTime); });
        }
    }

    [HarmonyPatch(typeof(BlockTerrain), "SetBlock")]
    static class CropBlockPatch
    {
        static void Postfix(IntVector3 worldIndex, BlockTypeEnum type)
        {
            Farm.Guard("Block change", delegate { CropField.BlockChanged(worldIndex, type); });
        }
    }

    [HarmonyPatch(typeof(CastleMinerZGame), "SaveData")]
    static class CropSavePatch
    {
        static void Prefix(bool ____saving)
        {
            // The game skips this save if the last one is still running. Do the same, to stay in step with the inventory.
            if (!____saving) Farm.Guard("Saving crops", delegate { CropField.Save(false); });
            if (!____saving) Farm.Guard("Saving devices", delegate { Devices.Save(false); });
        }
    }

    [HarmonyPatch(typeof(CastleMinerZGame), "EndGame")]
    static class CropWorldExitPatch
    {
        static void Prefix() { Farm.Guard("Saving crops on leaving", CropField.LeaveWorld); }
    }

    [HarmonyPatch(typeof(CastleMinerZGame), "OnExiting")]
    static class CropGameExitPatch
    {
        static void Prefix(CastleMinerZGame __instance)
        {
            Farm.Guard("Saving crops on exit", delegate
            {
                CropField.SaveOnExit(__instance.LocalPlayer != null && __instance.LocalPlayer.FinalSaveRegistered);
            });
        }
    }

    [HarmonyPatch(typeof(WorldManager), "Delete")]
    static class CropWorldDeletePatch
    {
        static void Prefix(WorldInfo info) { Farm.Guard("Deleting a world", delegate { CropField.WorldDeleted(info); }); }
    }
}

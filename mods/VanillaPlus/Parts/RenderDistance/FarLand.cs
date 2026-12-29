using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.Terrain.WorldBuilders;
using DNA.Drawing.Noise;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace RenderDistance
{
    /// <summary>
    /// The surface of one chunk, in cells of 2 x 2 blocks. Heights count from the bottom of the world; 0 is nothing at all.
    /// </summary>
    class Tile
    {
        public const int Cells = 8;
        public readonly byte[] Height = new byte[Cells * Cells];
        public readonly byte[] Top = new byte[Cells * Cells];       // block picture
        public readonly byte[] Side = new byte[Cells * Cells];
        /// <summary>How deep the water over a cell is, or null if the whole chunk is dry.</summary>
        public byte[] Depth;
        public readonly byte[] Low = new byte[Cells * Cells];       // the lowest of the four columns
    }

    /// <summary>A finished square of land on its way to the graphics card.</summary>
    class RegionMesh
    {
        public int X, Z;                // in regions
        public bool Coarse;
        public FarVertex[] Corners;
        public int[] Starts;            // the first corner of every chunk, and the end
        public int Low, High;
        public FarWaterVertex[] Water;  // or null
        public int[] WaterStarts;
    }

    /// <summary>
    /// Works out the surface of the land around the player on a thread of its own. It asks the world's own builder, so the land
    /// is the real one, but it builds into a small terrain that nobody else sees. Nothing is sent, saved or put into the world.
    /// </summary>
    class FarLand
    {
        public const int RegionChunks = 4, RegionSize = RegionChunks * 16;
        public const int CoarseFrom = 320, FineBelow = 288;
        const int Height = 128, Row = 16 * Height, Slice = 384 * Height;    // how BlockTerrain lays out its blocks

        /// <summary>True on the thread that builds far land. The patches below do nothing on all others.</summary>
        [ThreadStatic] static bool _working;

        static readonly int[] TopPicture = new int[(int)BlockTypeEnum.NumberOfBlocks + 1], SidePicture = new int[(int)BlockTypeEnum.NumberOfBlocks + 1];

        readonly BlockTerrain _terrain, _scratch;
        readonly Dictionary<long, Tile> _tiles = new Dictionary<long, Tile>();
        readonly Dictionary<long, bool> _made = new Dictionary<long, bool>();       // region: is it coarse
        readonly Queue<RegionMesh> _finished = new Queue<RegionMesh>();
        readonly List<long> _lost = new List<long>();
        readonly Color[] _colors;
        readonly int _fresh;
        readonly Thread _thread;
        volatile bool _stop;
        volatile int _eyeX, _eyeZ, _distance, _near;
        MethodInfo _land, _floor;
        FieldInfo _floors;
        object _recipe;
        volatile float _waterLevel;
        readonly List<FarVertex> _corners = new List<FarVertex>(32768);
        int _built;
        double _buildSeconds;

        /// <summary>Set once if the thread had to give up.</summary>
        public volatile Exception Failure;

        /// <param name="colors">The average color of each of the game's 64 block pictures. Alpha as in FarLand.fx.</param>
        public FarLand(BlockTerrain terrain, Color[] colors)
        {
            _terrain = terrain;
            _colors = colors;
            for (int i = 0; i < TopPicture.Length; i++)
            {
                BlockType type = i < (int)BlockTypeEnum.NumberOfBlocks ? BlockType.GetType((BlockTypeEnum)i) : null;
                TopPicture[i] = type == null ? -1 : type[BlockFace.POSY];
                SidePicture[i] = type == null ? -1 : type[BlockFace.POSX];
            }
            // Without its constructor, which would take 150 MB and replace the game's own terrain.
            _scratch = (BlockTerrain)FormatterServices.GetUninitializedObject(typeof(BlockTerrain));
            _scratch._blocks = new int[17 * Slice];
            _fresh = Block.SetType(0, BlockTypeEnum.NumberOfBlocks);        // what the game puts into a chunk before it is built
            _scratch.WorldInfo = terrain.WorldInfo;

            // New Worlds knows its lakes. It has no water blocks.
            Type worlds = AccessTools.TypeByName("NewWorlds.Worlds"), recipe = AccessTools.TypeByName("NewWorlds.Recipe");
            if (worlds != null && recipe != null)
            {
                _land = worlds.GetMethod("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(BlockTerrain) }, null);
                _floor = recipe.GetMethod("Floor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(int), typeof(int) }, null);
                _floors = AccessTools.Field(recipe, "_floors");
            }
            GuardLooks();

            _thread = new Thread(Run);
            _thread.Name = "Far land";
            _thread.IsBackground = true;
            _thread.Priority = ThreadPriority.BelowNormal;
        }

        /// <param name="near">Blocks around the player that are sure to be drawn by the game.</param>
        public void Look(Vector3 eye, int distance, int near)
        {
            _eyeX = (int)Math.Floor(eye.X);
            _eyeZ = (int)Math.Floor(eye.Z);
            _distance = distance;
            _near = near;
        }

        public void Start() { _thread.Start(); }

        public void Stop() { _stop = true; }

        /// <summary>Only for the moment before the patches below are taken away. Without them the thread must not build.</summary>
        public void Join()
        {
            _stop = true;
            if (_thread.IsAlive) _thread.Join(2000);
        }

        public RegionMesh Take()
        {
            lock (_finished) return _finished.Count == 0 ? null : _finished.Dequeue();
        }

        /// <summary>Blocks from the player to the nearest point of a region.</summary>
        public static float Away(int rx, int rz, float x, float z)
        {
            float dx = Math.Max(Math.Max(rx * RegionSize - x, x - (rx + 1) * RegionSize), 0), dz = Math.Max(Math.Max(rz * RegionSize - z, z - (rz + 1) * RegionSize), 0);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The game draws a square around the player. A region well inside of it is never seen.</summary>
        public static bool Hidden(int rx, int rz, int x, int z, int near)
        {
            int left = rx * RegionSize - x, top = rz * RegionSize - z;
            return Math.Max(Math.Max(-left, left + RegionSize), Math.Max(-top, top + RegionSize)) < near - 32;
        }

        public static long Key(int x, int z) { return ((long)x << 32) | (uint)z; }

        // ---- the thread ----

        void Run()
        {
            _working = true;
            Stopwatch watch = Stopwatch.StartNew();
            bool told = false;
            int errors = 0;
            while (!_stop)
            {
                try
                {
                    int rx, rz;
                    if (!Ready() || !Next(out rx, out rz))
                    {
                        if (!told && _built > 0 && Ready())
                        {
                            told = true;
                            Log.Info("[RenderDistance] far land ready after " + watch.Elapsed.TotalSeconds.ToString("0.0") + " s: " + _built + " chunks, "
                                + (_buildSeconds / _built * 1000).ToString("0.0") + " ms each");
                        }
                        Thread.Sleep(50);
                        continue;
                    }
                    if (MakeRegion(rx, rz)) errors = 0;
                }
                catch (Exception ex)
                {
                    if (_stop) return;
                    // The world can be swapped in the middle of a chunk. Anything that keeps failing is a real error.
                    if (++errors >= 5) { Failure = ex; return; }
                    Thread.Sleep(500);
                }
            }
        }

        bool Ready() { return _terrain.IsReady && _terrain.LoadingProgress >= 100 && _terrain._worldBuilder != null && _distance > 0; }

        /// <summary>The nearest region that is missing or too coarse. A little more than the player sees, so that walking finds it done.</summary>
        bool Next(out int bestX, out int bestZ)
        {
            lock (_finished)
            {
                foreach (long key in _lost) _made.Remove(key);
                _lost.Clear();
            }
            int x = _eyeX, z = _eyeZ, near = _near, reach = _distance + 48, cx = (int)Math.Floor(x / (float)RegionSize), cz = (int)Math.Floor(z / (float)RegionSize);
            int around = reach / RegionSize + 1;
            float best = float.MaxValue;
            bestX = bestZ = 0;
            for (int rz = cz - around; rz <= cz + around; rz++)
                for (int rx = cx - around; rx <= cx + around; rx++)
                {
                    float away = Away(rx, rz, x, z);
                    if (away >= reach) continue;
                    if (Hidden(rx, rz, x, z, near)) away += reach;         // last: only mirrors and a slowly loading game show it
                    if (away >= best) continue;
                    bool coarse;
                    if (_made.TryGetValue(Key(rx, rz), out coarse) && !(coarse && away < FineBelow)) continue;
                    best = away;
                    bestX = rx;
                    bestZ = rz;
                }
            return best < float.MaxValue;
        }

        bool MakeRegion(int rx, int rz)
        {
            // One chunk more on each side, so that the walls between two regions fit.
            const int across = RegionChunks + 2;
            Tile[] tiles = new Tile[across * across];
            for (int i = 0; i < tiles.Length; i++)
            {
                if (_stop) return false;
                int cx = rx * RegionChunks + i % across - 1, cz = rz * RegionChunks + i / across - 1;
                Tile tile;
                if (!_tiles.TryGetValue(Key(cx, cz), out tile))
                {
                    tile = Build(cx, cz);
                    if (tile == null) return false;
                    _tiles[Key(cx, cz)] = tile;
                }
                tiles[i] = tile;
            }
            bool coarse = Away(rx, rz, _eyeX, _eyeZ) >= CoarseFrom;
            RegionMesh mesh = FarMesh.Make(tiles, coarse, _colors, _corners, rx * RegionSize, rz * RegionSize, _waterLevel);
            mesh.X = rx;
            mesh.Z = rz;
            _made[Key(rx, rz)] = coarse;
            while (!_stop)
            {
                lock (_finished) if (_finished.Count < 8) { _finished.Enqueue(mesh); break; }
                Thread.Sleep(10);
            }
            Forget();
            return true;
        }

        /// <summary>The picture of a region is gone, so it has to be made again if the player comes back.</summary>
        public void Lost(int rx, int rz) { lock (_finished) _lost.Add(Key(rx, rz)); }

        void Forget()
        {
            if (_tiles.Count < 6000) return;
            List<long> old = new List<long>();
            foreach (long key in _tiles.Keys)
                if (Math.Abs(((int)(key >> 32)) * 16 - _eyeX) > _distance + 256 || Math.Abs(((int)key) * 16 - _eyeZ) > _distance + 256) old.Add(key);
            System.Collections.Concurrent.ConcurrentDictionary<long, byte[]> floors = _floors == null || _recipe == null ? null : _floors.GetValue(_recipe) as System.Collections.Concurrent.ConcurrentDictionary<long, byte[]>;
            int midX = _terrain._worldMin.X + 192, midZ = _terrain._worldMin.Z + 192;
            byte[] gone;
            foreach (long key in old)
            {
                _tiles.Remove(key);
                // New Worlds notes the lake floor of every chunk it builds, and never forgets. The game's own chunks keep theirs.
                if (floors != null && (Math.Abs((int)(key >> 32) * 16 - midX) > 320 || Math.Abs((int)key * 16 - midZ) > 320)) floors.TryRemove(key, out gone);
            }
        }

        /// <summary>One chunk, or null if the world changed in the meantime.</summary>
        Tile Build(int cx, int cz)
        {
            WorldBuilder builder = _terrain._worldBuilder;
            long start = Stopwatch.GetTimestamp();
            int[] blocks = _scratch._blocks;
            for (int z = 0; z < 16; z++)
                for (int i = z * Slice, end = i + Row; i < end; i++) blocks[i] = _fresh;
            IntVector3 corner = new IntVector3(cx * 16, -64, cz * 16);
            _scratch._worldMin = corner;
            _scratch.IsWaterWorld = false;
            builder.BuildWorldChunk(_scratch, corner);
            // While the game changes worlds or teleports, its shared noise tables are made again. What was built meanwhile is wrong.
            if (!Ready() || !ReferenceEquals(builder, _terrain._worldBuilder)) return null;

            byte[] floor = null;
            int sea = 0;
            if (_scratch.IsWaterWorld && _land != null && _floor != null)
            {
                object land = _land.Invoke(null, new object[] { _terrain });
                _recipe = land;
                if (land != null) floor = _floor.Invoke(land, new object[] { cx, cz }) as byte[];
                sea = (int)Math.Floor(_scratch.WaterLevel + 64) + 1;
                _waterLevel = _scratch.WaterLevel;
            }
            Tile tile = Read(blocks, floor, sea);
            _built++;
            _buildSeconds += (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
            return tile;
        }

        static Tile Read(int[] blocks, byte[] floor, int sea)
        {
            Tile tile = new Tile();
            for (int i = 0; i < Tile.Cells * Tile.Cells; i++)
            {
                int cellX = i % Tile.Cells * 2, cellZ = i / Tile.Cells * 2, wet = 0, deep = 0, best = 0, low = 255, top = 0, side = 0;
                for (int k = 0; k < 4; k++)
                {
                    int x = cellX + (k & 1), z = cellZ + (k >> 1), at = z * Slice + x * Height, y = Height - 1, type = 0;
                    for (; y >= 0; y--)
                    {
                        type = (int)Block.GetTypeIndex(blocks[at + y]);
                        if (TopPicture[type] >= 0) break;
                    }
                    low = Math.Min(low, y + 1);
                    if (y < 0) continue;
                    // Ice on a lake lies in the water's top layer and covers it.
                    if (floor != null && floor.Length == 256 && floor[z * 16 + x] != 255 && y + 1 < sea) { wet++; deep += sea - y - 1; }
                    if (y + 1 <= best) continue;
                    best = y + 1;
                    top = TopPicture[type];
                    int below = y > 0 ? SidePicture[(int)Block.GetTypeIndex(blocks[at + y - 1])] : -1;
                    side = below >= 0 ? below : SidePicture[type];
                }
                if (wet > 0)
                {
                    if (tile.Depth == null) tile.Depth = new byte[Tile.Cells * Tile.Cells];
                    tile.Depth[i] = (byte)Math.Max(deep / wet, 1);
                }
                tile.Height[i] = (byte)best;
                tile.Low[i] = (byte)low;
                tile.Top[i] = (byte)top;
                tile.Side[i] = (byte)side;
            }
            return tile;
        }

        // ---- what must not happen while far land is built ----

        /// <summary>
        /// More Blocks notes the look of each block while land is built, in a table with room for the loaded land only. Far land
        /// would push the notes of the land around the player out of it.
        /// </summary>
        static void GuardLooks()
        {
            Type looks = typeof(Mod).Assembly.GetType("CMZLoader.BlockLooks");
            FieldInfo field = looks == null ? null : looks.GetField("Handler");
            Action<int, int, int, int, int> real = field == null ? null : field.GetValue(null) as Action<int, int, int, int, int>;
            if (real == null || real.Target is LookGuard) return;
            field.SetValue(null, new Action<int, int, int, int, int>(new LookGuard(real).Set));
        }

        sealed class LookGuard
        {
            readonly Action<int, int, int, int, int> _real;
            public LookGuard(Action<int, int, int, int, int> real) { _real = real; }
            public void Set(int x, int y, int z, int look, int shape) { if (!_working) _real(x, y, z, look, shape); }
        }

        /// <summary>Hell counts blocks until its next boss and writes the count into the world. It is under ground, too, except far out.</summary>
        static bool Open(int x, int z) { return !_working || (long)x * x + (long)z * z > 2900L * 2900L; }

        [HarmonyPatch(typeof(HellFloorBiome), "BuildColumn")]
        static class HellPatch
        {
            static bool Prefix(int worldX, int worldZ) { return Open(worldX, worldZ); }
        }

        [HarmonyPatch(typeof(HellFloorBiome), "CheckForBossSpawns")]
        static class BossPatch
        {
            static bool Prefix() { return !_working; }
        }

        [HarmonyPatch(typeof(HellFloorBiome), "PostChunkProcess")]
        static class SendPatch
        {
            static bool Prefix() { return !_working; }
        }

        /// <summary>Far down, so nobody can see it from far away.</summary>
        [HarmonyPatch(typeof(OreDepositer), "BuildColumn")]
        static class OrePatch
        {
            static bool Prefix(int worldX, int worldZ) { return Open(worldX, worldZ); }
        }

        [HarmonyPatch(typeof(HellCeilingBiome), "BuildColumn")]
        static class HellCeilingPatch
        {
            static bool Prefix(int worldX, int worldZ) { return Open(worldX, worldZ); }
        }

        /// <summary>
        /// The game's caves count the blocks they remove, and every so many there is loot. That count belongs to the real land.
        /// This opens the same caves without counting, and only as deep as the sky reaches.
        /// </summary>
        [HarmonyPatch(typeof(CaveBiome), "BuildColumn")]
        static class CavePatch
        {
            static bool Prefix(BlockTerrain terrain, int worldX, int worldZ, int minY, PerlinNoise ____noiseFunction)
            {
                if (!_working) return true;
                int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(worldX, minY, worldZ));
                if (at < 0) return false;
                int[] blocks = terrain._blocks;
                for (int y = Height - 1; y >= 0; y--)
                {
                    BlockTypeEnum type = Block.GetTypeIndex(blocks[at + y]);
                    if (type == BlockTypeEnum.Empty || type == BlockTypeEnum.NumberOfBlocks) continue;
                    if (type == BlockTypeEnum.Sand) break;
                    Vector3 p = new Vector3(worldX, y + minY, worldZ) * 0.0625f * new Vector3(1f, 1.5f, 1f);
                    if (____noiseFunction.ComputeNoise(p) + ____noiseFunction.ComputeNoise(p * 2f) / 2f >= -0.35f) break;
                    blocks[at + y] = Block.SetType(0, BlockTypeEnum.Empty);
                }
                return false;
            }
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ.Terrain;

namespace NewWorlds
{
    enum Structure { Ruins, Tower, Dungeon, Dragon }

    /// <summary>Where one structure stands.</summary>
    class Site
    {
        public Structure What;
        public int X, Y, Z;             // Y is the block layer of the ground
        public int Area, Seed;
        public float Distance;
        public int Pad, Fade;           // the ground is level up to Pad blocks away, and back to normal Fade blocks later
        public float Level;             // 1: completely level
        public int Reach;               // no block of it is farther away than this, along either axis
    }

    /// <summary>
    /// Places the ruins, towers, dungeons and dragon skeletons. Each chunk is built on its own and in any order, so everything
    /// here depends only on the world's seed and the place. Part of the land's recipe: see the warning in DeepLand.
    /// </summary>
    class Structures
    {
        const int Kept = 24;            // plans in memory

        readonly int _seed;
        readonly int _cell;             // each square of this size has room for one structure
        readonly DeepLand _land;
        readonly List<Site> _dragons = new List<Site>();
        readonly ConcurrentDictionary<long, Site> _sites = new ConcurrentDictionary<long, Site>();
        readonly ConcurrentDictionary<Site, Plan> _plans = new ConcurrentDictionary<Site, Plan>();

        public Structures(int seed, DeepLand land, int cell)
        {
            _cell = cell;
            _seed = seed;
            _land = land;
            Random random = new Random(Scramble(seed, 71, 13));
            Dragon(random, DeepLand.Desert, 1400, 1800);
            if (random.Next(2) == 0) Dragon(random, DeepLand.Arctic, 2700, 3050);
        }

        internal List<Site> Dragons { get { return _dragons; } }

        static int Scramble(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 2654435761u ^ (uint)b * 2246822519u ^ (uint)c * 3266489917u;
                h = (h ^ h >> 15) * 2246822519u;
                h = (h ^ h >> 13) * 3266489917u;
                return (int)((h ^ h >> 16) & 0x7FFFFFFF);
            }
        }

        int Down(int v) { return v >= 0 ? v / _cell : -((_cell - 1 - v) / _cell); }

        /// <summary>The structures that touch one chunk, or level the ground in it or one block beside it.</summary>
        public List<Site> Near(int x0, int z0)
        {
            List<Site> found = new List<Site>();
            // A structure stays inside its own square, but the ground it levels may reach a little farther.
            for (int cz = Down(z0 - 24); cz <= Down(z0 + 40); cz++)
                for (int cx = Down(x0 - 24); cx <= Down(x0 + 40); cx++)
                {
                    Site s = At(cx, cz);
                    if (s != null && Touches(s, x0, z0)) found.Add(s);
                }
            foreach (Site s in _dragons) if (Touches(s, x0, z0)) found.Add(s);
            return found;
        }

        static bool Touches(Site s, int x0, int z0)
        {
            int r = Math.Max(s.Reach, s.Pad + s.Fade) + 1;
            return s.X + r >= x0 && s.X - r <= x0 + 15 && s.Z + r >= z0 && s.Z - r <= z0 + 15;
        }

        internal Site At(int cx, int cz)
        {
            long key = ((long)cx << 32) | (uint)cz;
            Site s;
            if (_sites.TryGetValue(key, out s)) return s;
            return _sites.GetOrAdd(key, Choose(cx, cz));
        }

        /// <summary>Tries some places in one square, and takes the most level one.</summary>
        Site Choose(int cx, int cz)
        {
            Random random = new Random(Scramble(_seed, cx, cz));
            int roll = random.Next(100);
            Site best = null;
            float least = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                int x = random.Next(56, _cell - 56), z = random.Next(56, _cell - 56), seed = random.Next();
                x += cx * _cell;
                z += cz * _cell;
                Column c = _land.Shape(x, z);
                if (c.Distance < 95 || c.Distance > DeepLand.Wasteland - 110) continue;
                Structure what;
                if (c.Area == DeepLand.Wood) what = roll < 42 ? Structure.Ruins : roll < 68 ? Structure.Tower : Structure.Dungeon;
                else if (c.Area == DeepLand.Mountains || c.Area == DeepLand.Arctic) what = roll < 54 ? Structure.Tower : Structure.Dungeon;
                else what = roll < 56 ? Structure.Ruins : Structure.Dungeon;
                Site s = Try(what, x, z, c, seed);
                if (s == null) continue;
                float slope = Slope(s, what == Structure.Ruins ? 14 : 8);
                if (slope > (what == Structure.Ruins ? 7 : 9) || slope >= least) continue;
                bool dragon = false;
                foreach (Site d in _dragons) dragon |= Math.Abs(d.X - x) < 130 && Math.Abs(d.Z - z) < 130;
                if (dragon) continue;
                if (what == Structure.Dungeon && !Solid(x, z)) continue;
                least = slope;
                best = s;
            }
            return best;
        }

        static Site Try(Structure what, int x, int z, Column c, int seed)
        {
            int y = (int)Math.Floor(c.Top);
            if (y < DeepLand.Sea + 2 || y > (what == Structure.Tower ? 100 : 106)) return null;
            Site s = new Site { What = what, X = x, Y = y, Z = z, Area = c.Area, Seed = seed, Distance = c.Distance, Level = 1 };
            if (what == Structure.Ruins) { s.Pad = 18; s.Fade = 9; s.Reach = 14; }
            else if (what == Structure.Tower) { s.Pad = 9; s.Fade = 7; s.Reach = 13; }
            else { s.Pad = 7; s.Fade = 7; s.Reach = 56; }
            return s;
        }

        /// <summary>How uneven the ground around is. Water and crash sites count as very uneven.</summary>
        float Slope(Site s, int radius)
        {
            float low = float.MaxValue, high = 0;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                Column c = _land.Shape(s.X + (int)(Math.Cos(a) * radius), s.Z + (int)(Math.Sin(a) * radius));
                if (c.Crater || c.Top < DeepLand.Sea + 1.5f) return float.MaxValue;
                low = Math.Min(low, c.Top);
                high = Math.Max(high, c.Top);
            }
            // Not half over a crash site either, between or beyond those points. Dragons have looser ground.
            if (_land.IsMended && s.What != Structure.Dragon)
                for (int i = 0; i < 32; i++)
                {
                    double a = i * Math.PI / 16;
                    int r = i % 2 == 0 ? s.Pad + 3 : s.Pad / 2;
                    if (_land.Shape(s.X + (int)Math.Round(Math.Cos(a) * r), s.Z + (int)Math.Round(Math.Sin(a) * r)).Crater) return float.MaxValue;
                }
            return high - low;
        }

        /// <summary>No crash site above any room of a dungeon.</summary>
        bool Solid(int x, int z)
        {
            for (int dz = -56; dz <= 56; dz += 14)
                for (int dx = -56; dx <= 56; dx += 14)
                    if (_land.Shape(x + dx, z + dz).Crater) return false;
            return true;
        }

        void Dragon(Random random, int area, int from, int to)
        {
            Site best = null;
            float least = float.MaxValue;
            for (int i = 0; i < 500; i++)
            {
                double a = random.NextDouble() * Math.PI * 2, r = from + random.NextDouble() * (to - from);
                int x = (int)(Math.Cos(a) * r), z = (int)(Math.Sin(a) * r), seed = random.Next();
                Column c = _land.Shape(x, z);
                // Not in a canyon or under a cliff, where nobody would see it.
                if (c.Area != area || c.Crater || c.Top < DeepLand.Sea + 1.5f || c.Top > 95) continue;
                Site s = new Site { What = Structure.Dragon, X = x, Y = (int)Math.Floor(c.Top), Z = z, Area = area, Seed = seed, Distance = c.Distance, Pad = 42, Fade = 18, Level = 0.85f, Reach = 50 };
                float slope = Slope(s, 38);
                if (slope < 40) slope += Slope(s, 20);
                if (slope >= least) continue;
                least = slope;
                best = s;
            }
            if (best != null && least < 40) _dragons.Add(best);
        }

        /// <summary>Writes the part of a structure that lies in one chunk.</summary>
        public void Put(Site site, BlockTerrain terrain, IntVector3 corner)
        {
            Plan plan;
            if (!_plans.TryGetValue(site, out plan))
            {
                // Several threads may make the same plan. It comes out the same every time.
                plan = Blueprints.Draw(site);
                if (_plans.Count >= Kept) _plans.Clear();
                _plans[site] = plan;
            }
            plan.Put(terrain, corner);
        }
    }

    /// <summary>
    /// The looks and shapes of the More Blocks mod, on top of the game's own blocks. Without that mod the plain block stays,
    /// so walls are gray stone and stairs are whole blocks. The numbers belong to that mod and never change.
    /// </summary>
    static class Stone
    {
        public const int Andesite = 1, Granite = 2, Diorite = 3, Slate = 4, Limestone = 5, Basalt = 6, Sandstone = 7, Gravel = 8, Cobble = 9,
            MossyCobble = 10, Bricks = 11, MossyBricks = 12, CrackedBricks = 13, Bone = 14;
        public const int SlabBottom = 1;

        /// <summary>A block for a plan.</summary>
        public static int Of(BlockTypeEnum type, int look, int shape) { return (int)type | look << 8 | shape << 13; }
        public static int Of(int look) { return Of(look == Gravel ? BlockTypeEnum.Sand : BlockTypeEnum.Rock, look, 0); }

        /// <summary>The shape of stairs that one climbs by walking this way.</summary>
        public static int StairsTo(int dx, int dz) { return 7 + (dx > 0 ? 0 : dz < 0 ? 1 : dx < 0 ? 2 : 3); }
    }

    /// <summary>All blocks of one structure, sorted by chunk.</summary>
    class Plan
    {
        const int Fill = 255 << 15;     // in place of a type: rock from here down to solid ground
        const int Deepest = 14;

        readonly Site _site;
        Dictionary<int, int> _blocks = new Dictionary<int, int>();
        HashSet<int> _fills = new HashSet<int>();
        Dictionary<long, int[]> _chunks;

        public Plan(Site site) { _site = site; }

        static int Key(int x, int y, int z) { return (x + 128) << 15 | (z + 128) << 7 | y; }

        /// <summary>x and z count from the middle of the structure, y is the block layer. A later block replaces an earlier one.</summary>
        public void Set(int x, int y, int z, BlockTypeEnum type) { Set(x, y, z, (int)type); }

        public void Set(int x, int y, int z, int block)
        {
            if (y < 1 || y > 125 || Math.Abs(x) > _site.Reach || Math.Abs(z) > _site.Reach) return;
            _blocks[Key(x, y, z)] = block;
        }

        /// <summary>Holds up a wall that would hang over a cave or a slope.</summary>
        public void Hold(int x, int y, int z) { _fills.Add(Key(x, y, z)); }

        public Plan Finish()
        {
            Dictionary<long, List<int>> lists = new Dictionary<long, List<int>>();
            foreach (int key in _fills) Add(lists, key, Fill);
            foreach (KeyValuePair<int, int> b in _blocks) Add(lists, b.Key, b.Value << 15);
            _chunks = new Dictionary<long, int[]>();
            foreach (KeyValuePair<long, List<int>> l in lists) _chunks[l.Key] = l.Value.ToArray();
            // Emptied tables would keep all of their memory.
            _blocks = null;
            _fills = null;
            return this;
        }

        void Add(Dictionary<long, List<int>> lists, int key, int what)
        {
            int x = (key >> 15) - 128 + _site.X, z = (key >> 7 & 255) - 128 + _site.Z;
            long chunk = Chunk(x >> 4, z >> 4);
            List<int> list;
            if (!lists.TryGetValue(chunk, out list)) lists[chunk] = list = new List<int>();
            list.Add(what | (x & 15) << 11 | (z & 15) << 7 | key & 127);
        }

        static long Chunk(int x, int z) { return ((long)x << 32) | (uint)z; }

        public void Put(BlockTerrain terrain, IntVector3 corner)
        {
            int[] list;
            if (!_chunks.TryGetValue(Chunk(corner.X >> 4, corner.Z >> 4), out list)) return;
            int[] blocks = terrain._blocks;
            int rock = Block.SetType(0, BlockTypeEnum.Rock), empty = Block.SetType(0, BlockTypeEnum.Empty), none = Block.SetType(0, BlockTypeEnum.NumberOfBlocks);
            // The fills come first in every list, so the rooms are cut out of them.
            foreach (int e in list)
            {
                int y = e & 127, at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(corner.X + (e >> 11 & 15), corner.Y, corner.Z + (e >> 7 & 15)));
                if (at < 0) return;
                if ((e & Fill) != Fill)
                {
                    blocks[at + y] = Block.SetType(0, (BlockTypeEnum)(e >> 15 & 255));
                    BlockLooks.Set(corner.X + (e >> 11 & 15), corner.Y + y, corner.Z + (e >> 7 & 15), e >> 23 & 31, e >> 28 & 15);
                    continue;
                }
                for (int down = y; down > Math.Max(30, y - Deepest) && (blocks[at + down] == empty || blocks[at + down] == none); down--) blocks[at + down] = rock;
            }
        }
    }
}

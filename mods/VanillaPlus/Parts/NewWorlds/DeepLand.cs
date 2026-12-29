using System;
using System.Collections.Generic;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.Terrain.WorldBuilders;
using DNA.Drawing.Noise;
using HarmonyLib;

namespace NewWorlds
{
    /// <summary>How the ground is in one block column.</summary>
    struct Column
    {
        public float Top;
        public float Overhang;      // how far cliffs may lean out, in blocks
        public float Distance;      // from the start, without the wavy borders
        public float Cold;
        public float Kind;          // about -1 to 1: which variety of its area this is
        public float Swamp, Oasis;  // 0 to 1
        public bool Crater;
        public float Pit;           // how deep the crash site is here: more than PitEdge
        public bool Built;          // leveled for a structure
        public int Area;
    }

    /// <summary>
    /// The second recipe, since New Worlds 0.4. The sea lies 16 layers higher than in the first one and hell's roof is lower, so
    /// there is far more rock between them. Areas are wider and come in varieties, and there are structures to find.
    /// Caves, ores, loot, hell and bedrock come from the game's own builders.
    ///
    /// WARNING: a save holds only the blocks that players changed, and all others are worked out here again every time.
    /// Any change to the numbers in this file, in Structures or in LandNoise changes the land under people's houses. Once a
    /// version has been given to players, make a new recipe instead.
    ///
    /// Worlds with number 7003, since New Worlds 0.5, have the same land with its faults mended. Whatever is different there
    /// asks _mended first, so that worlds with number 7002 stay exactly as they are. Number 7004, since New Worlds 0.6, is the
    /// land of 7003 with fewer structures.
    /// </summary>
    class DeepLand : Recipe
    {
        public const int Sea = 82;
        public const int Wood = 0, Islands = 1, Desert = 2, Mountains = 3, Arctic = 4;
        public const int Wasteland = 3200, End = 3600;

        const int Size = 16, Height = 128, Bottom = Land.Bottom;
        const byte Dry = Land.Dry;
        const float PitScale = 0.0046875f, PitEdge = 0.5f;      // where the game digs crash sites

        static readonly int None = Type(BlockTypeEnum.NumberOfBlocks), Empty = Type(BlockTypeEnum.Empty), Rock = Type(BlockTypeEnum.Rock),
            Dirt = Type(BlockTypeEnum.Dirt), Grass = Type(BlockTypeEnum.Grass), Sand = Type(BlockTypeEnum.Sand), Snow = Type(BlockTypeEnum.Snow),
            Ice = Type(BlockTypeEnum.Ice), Log = Type(BlockTypeEnum.Log), Leaves = Type(BlockTypeEnum.Leaves),
            SpaceRock = Type(BlockTypeEnum.SpaceRock), Slime = Type(BlockTypeEnum.Slime);

        readonly bool _mended;
        readonly LandNoise _noise;
        readonly PerlinNoise _gameNoise;
        readonly IntNoise _slime;
        readonly CaveBiome _caves;
        readonly OreDepositer _ores;
        readonly BedrockDepositer _bedrock;
        readonly HellFloorBiome _hell;
        readonly HellCeilingBiome _hellTop;
        readonly OriginBiome _origin;
        readonly Structures _structures;

        public DeepLand(WorldInfo world)
        {
            _mended = (int)world._terrainVersion >= Mended;
            // The game's noise tables are shared by all its builders, so they must all be made before any land is.
            _caves = new CaveBiome(world);
            _caves.SetLootModifiersByGameMode();
            _ores = new OreDepositer(world);
            _bedrock = new BedrockDepositer(world);
            _hell = new HellFloorBiome(world);
            _hellTop = new HellCeilingBiome(world);
            _origin = new OriginBiome(world);
            _slime = new IntNoise(new Random(1));
            if (_mended) Shuffle(world.Seed);
            _gameNoise = new PerlinNoise(new Random(world.Seed));
            _noise = new LandNoise(world.Seed);
            _structures = new Structures(world.Seed, this, (int)world._terrainVersion >= Sparse ? 336 : 208);
        }

        internal Structures Structures { get { return _structures; } }
        internal bool IsMended { get { return _mended; } }

        /// <summary>
        /// The table above decides where ores and loot are, and would be the same in every world. Its numbers are only put in
        /// another order, because how often each one is in it decides how much of every ore there is.
        /// </summary>
        static void Shuffle(int seed)
        {
            int[] table = (int[])AccessTools.Field(typeof(IntNoise), "_permute").GetValue(null);
            Random random = new Random(unchecked(seed * 486187739 + 40503) & 0x7FFFFFFF);
            for (int i = 255; i > 0; i--)
            {
                int other = random.Next(i + 1), number = table[i];
                table[i] = table[other];
                table[other] = number;
            }
            for (int i = 256; i < table.Length; i++) table[i] = table[i & 255];
        }

        static int Type(BlockTypeEnum type) { return Block.SetType(0, type); }
        static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static float Mix(float a, float b, float t) { return a + (b - a) * t; }
        static float Step(float from, float to, float v) { v = Clamp((v - from) / (to - from)); return v * v * (3 - 2 * v); }
        static bool Open(int block) { return block == None || block == Empty; }

        /// <summary>The game's world repeats mirrored every 4400 blocks.</summary>
        static float Fold(float d)
        {
            int turns = 0;
            while (d > 4400) { d -= 4400; turns++; }
            return (turns & 1) != 0 ? 4400 - d : d;
        }

        /// <summary>The ground without the structures.</summary>
        public Column Shape(int x, int z)
        {
            Column c = new Column();
            float real = Fold((float)Math.Sqrt((double)x * x + (double)z * z));
            c.Distance = real;
            // Wavy borders between the areas instead of perfect circles.
            float d = real + 90 * _noise.Sum(x + 900, z - 300, 1 / 300f, 3) * Step(200, 450, real);

            float land = _noise.Sum(x, z, 1 / 330f, 4) * 1.7f, hill = _noise.Sum(x + 5000, z, 1 / 90f, 4) * 1.6f;
            float fine = _noise.Sum(x, z + 5000, 1 / 28f, 2);
            float ridge = Math.Max(0, 1 - Math.Abs(_noise.Sum(x - 7000, z, 1 / 190f, 5)) * 3.2f);
            ridge *= ridge;
            c.Kind = _noise.Sum(x - 2000, z + 6000, 1 / 270f, 2) * 1.9f;
            float ragged = d + 16 * _noise.At(x / 23f, z / 23f, 1.1f) + 7 * _noise.At(x / 6f, z / 6f, 8.1f);
            c.Area = ragged < 600 ? Wood : ragged < 1300 ? Islands : ragged < 1900 ? Desert : ragged < 2600 ? Mountains : Arctic;
            c.Cold = Step(1900, 2550, d);

            // These heights still have the sea at 66, as in the first recipe. They are moved up at the end.
            float top = 0, wood = 1 - Step(540, 660, d), arid = Step(1230, 1370, d) * (1 - Step(1820, 1980, d));
            if (d < 660)
            {
                float woods = 75 + land * 12 + hill * 9 * Clamp(0.55f + land) + ridge * 26 * Step(0.12f, 0.5f, land) + fine * 2;
                woods = Mix(woods, 73 + (woods - 73) * 0.45f, Step(0.2f, 0.45f, -c.Kind));       // meadows
                float wet = _noise.Sum(x + 8000, z - 2500, 1 / 210f, 2) * 1.9f;
                c.Swamp = Step(0.42f, 0.54f, wet) * Step(110, 170, real) * wood * (1 - Step(80, 88, woods));
                woods = Mix(woods, 66.4f + fine * 2.6f + _noise.At(x / 11f, z / 11f, 5.5f) * 1.3f, c.Swamp);
                top = woods;
            }
            if (d > 540 && d < 1370)
            {
                float islands = 67 + land * 27 + hill * 9 + fine * 2 + 8 * Step(0.1f, 0.5f, c.Kind);
                // Many small reefs instead of a few big islands.
                float reefs = 61 + _noise.Sum(x - 900, z + 2700, 1 / 58f, 3) * 24 + land * 6;
                islands = Mix(islands, reefs, Step(0.2f, 0.45f, -c.Kind));
                if (islands > 66) islands = 66 + (islands - 66) * 1.25f;
                float peak = Step(0.25f, 0.55f, _noise.Sum(x + 3000, z + 900, 1 / 75f, 2) * 1.7f);
                islands += peak * 34 * Step(61, 70, islands);
                top = Mix(top, islands, 1 - wood);
            }
            if (d > 1230 && d < 1980)
            {
                float mesas = _noise.Sum(x + 200, z + 8000, 1 / 130f, 3) * 1.8f;
                float dunes = 1 - Math.Abs(_noise.At((x * 0.8f + z * 0.35f) / 34f + fine * 0.2f, (z * 0.8f - x * 0.35f) / 95f, 3.7f)) * 1.9f;
                float desert = 71 + land * 4 + dunes * 7;
                desert += Step(0.22f, 0.32f, mesas) * 13 + Step(0.42f, 0.5f, mesas) * 12 + Step(0.62f, 0.68f, mesas) * 8;
                // Canyons wind through a high plain.
                float plain = Step(0.18f, 0.34f, c.Kind), canyon = Math.Abs(_noise.Sum(x + 6400, z - 800, 1 / 150f, 3));
                desert = Mix(desert, 101 + hill * 3 + fine * 2, plain);
                float depth = (1 - Step(0.075f, 0.1f, canyon)) * 0.55f + (1 - Step(0.035f, 0.055f, canyon)) * 0.45f;
                desert = Mix(desert, 69 + fine, depth * plain);
                float spring = _noise.At(x / 62f + 40.3f, z / 62f - 11.7f, 2.2f);
                c.Oasis = Step(0.48f, 0.54f, spring) * arid * (1 - plain) * (1 - Step(0.2f, 0.26f, mesas));
                desert = Mix(desert, 68.5f - 7 * Step(0.52f, 0.66f, spring), c.Oasis);
                top = Mix(top, desert, Step(1230, 1370, d));
            }
            if (d > 1820 && d < 2680)
            {
                float mountains = 68 + land * 12 + ridge * (46 + 22 * Step(0.1f, 0.5f, c.Kind)) + hill * 9 + fine * 3;
                float valley = Step(0.18f, 0.42f, -c.Kind);
                mountains = Mix(mountains, 72 + land * 5 + hill * 5 + fine + ridge * 8, valley);
                top = Mix(top, mountains, Step(1820, 1980, d));
            }
            if (d > 2520)
            {
                float arctic = 67 + land * 15 + hill * 6 + ridge * 14 * Step(0, 0.4f, land);
                arctic = Mix(arctic, Math.Min(arctic, 58 + hill * 5), Step(0.25f, 0.5f, -c.Kind));    // the frozen sea
                arctic += 4 * Step(0.05f, 0.35f, c.Kind);
                top = Mix(top, arctic, Step(2520, 2680, d));
            }

            // Rivers cut down to the sea, except through high mountains, deserts and swamps.
            float river = Math.Abs(_noise.Sum(x + 1234, z + 4321, 1 / 240f, 3));
            float cut = (1 - Step(0.018f, 0.10f, river)) * (1 - Step(20, 40, top - 66)) * Step(30, 90, real) * (1 - arid) * (1 - c.Swamp);
            if (top > 62) top = Mix(top, 61.5f, cut);

            top = Mix(74, top, Step(8, 40, real));              // dry, level ground at the start
            c.Top = top > 74 ? 90 + (top - 74) * 0.68f : top + 16;
            // A crash site is a dry hole, so the ground around it must keep the sea out.
            if (real > 350 && real < Wasteland - 150)
            {
                float pit = _gameNoise.ComputeNoise(PitScale * x, PitScale * z);
                // Shallower toward both ends of the ring that has crash sites, or they would be cut off in a circle.
                if (_mended) pit -= 0.5f * (1 - Step(350, 440, real) + Step(Wasteland - 240, Wasteland - 150, real));
                c.Pit = pit;
                c.Crater = pit > PitEdge;
                c.Top = Math.Max(c.Top, Mix(62, 87, Step(PitEdge - 0.13f, PitEdge - 0.03f, pit)));
            }
            // The same at the wasteland, which has no water.
            c.Top = Math.Max(c.Top, Mix(62, 87, Step(Wasteland - 70, Wasteland - 15, real)));
            if (_mended)
            {
                // The wasteland begins at 87, so high ground slopes down to it. Without this there is a cliff along the circle.
                c.Top = Math.Min(c.Top, Mix(140, 87, Step(Wasteland - 140, Wasteland - 8, real)));
                // Peaks get rounder toward the top of the world instead of being cut off flat.
                if (c.Top > 108) c.Top = 108 + 15 * (1 - (float)Math.Exp((108 - c.Top) / 15));
            }
            if (c.Top > 87)
                c.Overhang = Step(87, 97, c.Top) * (c.Area == Islands ? 9 : c.Area == Mountains ? 7 : c.Area == Wood ? 4 : 0);
            if (_mended) c.Overhang *= 1 - 0.85f * Step(108, 121, c.Top);
            if (c.Top < 62) c.Top = 62;
            if (c.Top > 121) c.Top = Math.Min(124, 121 + (c.Top - 121) * 0.1f);
            return c;
        }

        /// <summary>The ground, leveled where a structure stands.</summary>
        Column Shape(int x, int z, List<Site> sites)
        {
            Column c = Shape(x, z);
            foreach (Site s in sites)
            {
                float dx = x - s.X, dz = z - s.Z, flat = s.Level * (1 - Step(s.Pad, s.Pad + s.Fade, (float)Math.Sqrt(dx * dx + dz * dz)));
                if (flat <= 0) continue;
                c.Built = true;
                c.Top = Mix(c.Top, s.Y + 0.5f, flat);
                c.Overhang *= 1 - flat;
            }
            return c;
        }

        public override void Build(BlockTerrain terrain, IntVector3 corner)
        {
            terrain.WaterLevel = Sea + Bottom + 0.85f;
            terrain.IsWaterWorld = true;
            int[] blocks = terrain._blocks;
            Column[] columns = new Column[Size * Size];
            int[] saved = new int[Height];
            List<Site> sites = _structures.Near(corner.X, corner.Z);

            for (int cz = 0; cz < Size; cz++)
                for (int cx = 0; cx < Size; cx++)
                {
                    if (terrain._resetRequested) return;
                    int x = cx + corner.X, z = cz + corner.Z;
                    Column c = Shape(x, z, sites);
                    int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(x, corner.Y, z));
                    if (at < 0) return;
                    columns[cz * Size + cx] = c;

                    float rich = Clamp(c.Distance / End);
                    float hell = c.Distance < Wasteland || c.Distance >= End ? 1 : 1 - (c.Distance - Wasteland) / (End - Wasteland);
                    if (c.Distance < Wasteland) Surface(blocks, at, x, z, c);
                    else if (c.Distance < End) Waste(blocks, at, x, z, corner.Y, c.Distance, 1 - hell);
                    _hellTop.BuildColumn(terrain, x, z, corner.Y, hell * 0.8f);
                    if (c.Crater) Crater(blocks, at, x, z, corner.Y, rich, c.Pit);
                    Caves(terrain, blocks, at, x, z, corner.Y, c, saved);
                    _ores.BuildColumn(terrain, x, z, corner.Y, rich);
                    _hell.BuildColumn(terrain, x, z, corner.Y, hell);
                    _bedrock.BuildColumn(terrain, x, z, corner.Y, 1);
                    // Very far away the game's own check overflows, and it would fill whole areas with bedrock.
                    if (!_mended || Math.Abs(x) < 5 && Math.Abs(z) < 5) _origin.BuildColumn(terrain, x, z, corner.Y, 1);
                }

            byte[] floor = FindFloor(terrain, blocks, corner, columns);
            Seal(terrain, blocks, corner, columns, floor, sites);
            if (BlockLooks.Handler != null) Stones(terrain, blocks, corner, columns);
            foreach (Site s in sites) _structures.Put(s, terrain, corner);
            Plants(terrain, blocks, corner, columns, sites);
            SetFloor(corner, floor);
            _hell.PostChunkProcess();
        }

        void Surface(int[] blocks, int at, int x, int z, Column c)
        {
            int top = (int)Math.Floor(c.Top), high = Math.Min(125, top + (int)c.Overhang + 1);
            float jitter = _noise.At(x * 0.37f, z * 0.37f, 9.5f) * 3;
            bool green = c.Swamp > 0.4f || c.Oasis > 0.4f && c.Top > Sea + 0.6f;
            bool beach = !green && c.Top < 84.6f + jitter * 0.4f;
            int depth = -1;
            for (int y = high; y >= 0; y--)
            {
                bool solid = y <= top;
                if (c.Overhang > 0.5f && y > top - 14)
                    solid = c.Top - y + _noise.At(x / 13f, y / 9f, z / 13f) * c.Overhang * 1.5f > 0;
                if (!solid) { depth = -1; continue; }
                depth++;

                int block = Rock;
                if (green && depth < 4) block = depth == 0 && y >= Sea ? Grass : Dirt;
                else if (beach && depth < 5 && c.Area != Arctic) block = Sand;
                else if (c.Area == Desert)
                {
                    if (depth < 4 && y < 95 || depth < 2 && y < 111) block = Sand;
                    else if (y > 84 && y / 3 % 3 == 1) block = Dirt;
                }
                else if (c.Area == Arctic)
                {
                    if (depth < 4) block = depth > 0 && y < Sea ? Sand : Snow;
                }
                else if (depth < 4)
                {
                    int soil = depth == 0 ? Grass : Dirt;
                    if (y > Mix(116, 100, c.Cold) + jitter) block = Snow;
                    else if (c.Area == Mountains) block = y > 97 + jitter || depth > 2 ? Rock : soil;
                    else block = y > 107 + jitter * 2 ? Rock : soil;
                }
                blocks[at + y] = block;
            }
            // A sheet of ice with open water in it.
            if (c.Area == Arctic && top < Sea && _noise.Sum(x, z, 1 / 40f, 3) <= 0.16f + 0.3f * Step(0.25f, 0.5f, -c.Kind)) blocks[at + Sea] = Ice;
        }

        /// <summary>The game's own last ring, where the land falls to pieces, 16 layers higher to fit the new sea.</summary>
        void Waste(int[] blocks, int at, int x, int z, int minY, float distance, float gone)
        {
            float sum = 0;
            for (int i = 0, n = 1; i < 4; i++, n *= 2) sum += _gameNoise.ComputeNoise(0.009375f * x * n, 0.009375f * z * n) / n;
            float ground = Mix(80, 0, gone) + sum * 16;
            int top = (int)Mix(87, ground, Step(Wasteland, Wasteland + 50, distance));
            for (int y = 0; y < Height; y++)
            {
                if (y <= top) blocks[at + y] = Rock;
                Microsoft.Xna.Framework.Vector3 place = new Microsoft.Xna.Framework.Vector3(x, y + minY, z) * 0.0625f;
                if (_gameNoise.ComputeNoise(place) + _gameNoise.ComputeNoise(place * 2f) / 2f < gone * 2f - 1f) blocks[at + y] = Empty;
            }
        }

        /// <summary>A crash site like the game's: a hole with a lump of space rock over a hollow, and slime in it.</summary>
        void Crater(int[] blocks, int at, int x, int z, int minY, float rich, float pit)
        {
            int hole = (int)((pit - PitEdge) * 125), lump = pit > 0.55f ? Math.Min(hole, (int)((pit - 0.55f) * 180)) : 0;
            int rim = 87;
            hole = Math.Min(hole, 42);
            lump = Math.Min(lump, 24);
            for (int y = 34; y < 126; y++)
            {
                if (y >= rim - hole + lump) blocks[at + y] = Empty;
                else if (y < rim - hole - lump - 10) { if (lump > 0) blocks[at + y] = Empty; }
                else if (lump > 0)
                {
                    blocks[at + y] = SpaceRock;
                    if (y >= rim - hole + lump - 3) continue;
                    IntVector3 place = new IntVector3(x + 777, y + minY + 777, z + 777);
                    if (_slime.ComputeNoise(place / 2) + (_slime.ComputeNoise(place) - 128) / 8 > 265 - (int)(rich * 10)) blocks[at + y] = Slime;
                }
            }
        }

        /// <summary>
        /// The game's caves, but none right beside water. They come up to the surface only in some places, because elsewhere
        /// they would leave shallow pits all over the grass.
        /// </summary>
        void Caves(BlockTerrain terrain, int[] blocks, int at, int x, int z, int minY, Column c, int[] saved)
        {
            bool ours = c.Distance < Wasteland;
            if (ours) Buffer.BlockCopy(blocks, at * 4, saved, 0, Height * 4);
            _caves.BuildColumn(terrain, x, z, minY, 1);
            if (!ours) return;
            int top = (int)c.Top;
            if (c.Top < 96) Keep(blocks, at, saved, top < 71 ? Math.Max(56, top - 5) : 66, Sea + 2);
            if (!c.Crater && (c.Built || _noise.Sum(x - 3300, z + 1500, 1 / 45f, 2) < 0.22f)) Keep(blocks, at, saved, top - 5, Math.Min(126, top + (int)c.Overhang + 2));
        }

        static void Keep(int[] blocks, int at, int[] saved, int from, int to)
        {
            if (to > from) Buffer.BlockCopy(saved, from * 4, blocks, (at + from) * 4, (to - from) * 4);
        }

        /// <summary>Every column that is open to the sky below the water line belongs to a lake or the sea, except a crash site.</summary>
        byte[] FindFloor(BlockTerrain terrain, int[] blocks, IntVector3 corner, Column[] columns)
        {
            byte[] floor = new byte[Size * Size];
            for (int i = 0; i < floor.Length; i++)
            {
                floor[i] = Dry;
                if (columns[i].Distance >= Wasteland || columns[i].Crater) continue;
                // Caves are kept away from the water line only under lower ground. A shaft in a hill is a cave, not a lake.
                if (_mended && columns[i].Top >= 96) continue;
                int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(corner.X + i % Size, corner.Y, corner.Z + i / Size));
                int y = Height - 1;
                while (y > 0 && (Open(blocks[at + y]) || y == Sea && blocks[at + y] == Ice)) y--;
                if (y < Sea) floor[i] = (byte)y;
            }
            return floor;
        }

        /// <summary>Closes caves that still open into a lake from the side, so that no lake ends in a wall of water.</summary>
        void Seal(BlockTerrain terrain, int[] blocks, IntVector3 corner, Column[] columns, byte[] floor, List<Site> sites)
        {
            for (int i = 0; i < floor.Length; i++)
            {
                if (floor[i] != Dry || columns[i].Distance >= Wasteland) continue;
                int cx = i % Size, cz = i / Size, lowest = Dry;
                for (int side = 0; side < 4; side++)
                {
                    int nx = cx + (side == 0 ? 1 : side == 1 ? -1 : 0), nz = cz + (side == 2 ? 1 : side == 3 ? -1 : 0);
                    int f = Dry;
                    if (nx >= 0 && nz >= 0 && nx < Size && nz < Size) f = floor[nz * Size + nx];
                    else
                    {
                        // The next chunk may not exist yet, but its shape is known.
                        Column n = Shape(corner.X + nx, corner.Z + nz, sites);
                        if (n.Distance < Wasteland && !n.Crater && n.Top < Sea) f = (int)Math.Floor(n.Top);
                    }
                    lowest = Math.Min(lowest, f);
                }
                if (lowest == Dry) continue;
                int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(corner.X + cx, corner.Y, corner.Z + cz));
                for (int y = lowest + 1; y <= Sea; y++)
                    if (Open(blocks[at + y])) blocks[at + y] = Rock;
            }
        }

        /// <summary>
        /// Other kinds of stone, for the More Blocks mod: thick lenses in the ground, and one for the bare cliffs of each area.
        /// These are only looks. The blocks themselves stay rock, or sand under gravel.
        /// </summary>
        void Stones(BlockTerrain terrain, int[] blocks, IntVector3 corner, Column[] columns)
        {
            for (int i = 0; i < columns.Length; i++)
            {
                Column c = columns[i];
                if (c.Distance >= Wasteland) continue;
                int x = corner.X + i % Size, z = corner.Z + i / Size, top = (int)c.Top;
                int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(x, corner.Y, z));
                float bend = _noise.At(x / 37f, z / 37f, 4.4f) * 4;
                for (int kind = 0; kind < 5; kind++)
                {
                    float thick = (_noise.At(x / 31f + kind * 17.3f, z / 31f - kind * 9.1f, kind + 0.5f) - 0.24f) * 26;
                    if (thick < 0.5f) continue;
                    float middle = (kind == Stone.Slate - 1 ? 38 : 52 + kind * 8) + bend + _noise.At(x / 90f, z / 90f, kind + 20.5f) * 12;
                    for (int y = Math.Max(32, (int)(middle - thick)); y <= Math.Min(top - 5, middle + thick); y++) Look(blocks, at, x, y, z, corner.Y, kind + 1);
                }
                if (c.Crater) continue;
                float cliff = _noise.At(x / 80f, z / 80f, 14.5f);
                for (int y = Math.Max(Sea - 4, top - 13); y <= Math.Min(125, top + (int)c.Overhang + 1); y++)
                {
                    int band = (int)(y + bend) % 11, look = 0;
                    if (c.Area == Desert) look = band < 7 ? Stone.Sandstone : band < 9 ? Stone.Limestone : Stone.Granite;
                    else if (c.Area == Islands) look = cliff > 0.1f ? Stone.Basalt : cliff < -0.12f ? Stone.Limestone : 0;
                    else if (c.Area == Mountains) look = cliff > 0.15f ? Stone.Granite : cliff < -0.2f ? Stone.Diorite : band < 2 ? Stone.Andesite : 0;
                    else if (c.Area == Arctic) look = cliff > -0.1f ? Stone.Slate : 0;
                    if (look != 0) Look(blocks, at, x, y, z, corner.Y, look);
                }
                // Gravel on the floor of some lakes and rivers.
                if (top < Sea - 2 && _noise.At(x / 24f, z / 24f, 30.5f) > 0.12f)
                    for (int y = top - 1; y <= top; y++)
                        if (blocks[at + y] == Sand) BlockLooks.Set(x, corner.Y + y, z, Stone.Gravel, 0);
            }
        }

        static void Look(int[] blocks, int at, int x, int y, int z, int minY, int look)
        {
            if (blocks[at + y] == Rock) BlockLooks.Set(x, minY + y, z, look, 0);
        }

        // Only this chunk may be written to, so trees near its edge are smaller.
        void Plants(BlockTerrain terrain, int[] blocks, IntVector3 corner, Column[] columns, List<Site> sites)
        {
            for (int cz = 1; cz < 15; cz++)
                for (int cx = 1; cx < 15; cx++)
                {
                    Column c = columns[cz * Size + cx];
                    if (c.Distance < 14 || c.Distance > Wasteland - 50) continue;
                    int x = cx + corner.X, z = cz + corner.Z, pick = _noise.Pick(x, z);
                    if (Taken(sites, x, z)) continue;
                    int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(x, corner.Y, z)), top = 118;
                    while (top > 40 && (Open(blocks[at + top]) || blocks[at + top] == Leaves)) top--;
                    int ground = blocks[at + top], room = Math.Min(3, Math.Min(Math.Min(cx, 15 - cx), Math.Min(cz, 15 - cz)));
                    IntVector3 foot = new IntVector3(x, corner.Y + top + 1, z);
                    if (c.Oasis > 0.4f)
                    {
                        if (top >= Sea && room == 3 && pick % 26 == 0) Palm(terrain, foot, pick / 7);
                    }
                    else if (c.Swamp > 0.4f)
                    {
                        // Swamp trees stand in shallow water too.
                        if (top >= Sea - 2 && (ground == Grass || ground == Dirt) && room > 1 && pick % 38 == 0) SwampTree(terrain, foot, pick / 7, room);
                    }
                    else if (ground == Grass && top < 114)
                    {
                        float forest = _noise.Sum(x + 77, z, 1 / 70f, 2) * 1.8f;
                        if (c.Area == Wood) forest += Step(0.1f, 0.4f, c.Kind) * 0.9f - Step(0.15f, 0.4f, -c.Kind) * 1.2f;
                        int rare = forest > 0.6f ? 21 : forest > 0.15f ? 34 : forest > -0.15f ? 90 : forest > -0.8f ? 420 : 1400;
                        if (pick % rare == 0) Tree(terrain, foot, pick / 7, c.Area == Mountains || top > 104, room);
                    }
                    else if (ground == Sand && top >= Sea && top < 87 && c.Area <= Desert)
                    {
                        if (room == 3 && pick % 75 == 0) Palm(terrain, foot, pick / 7);
                    }
                    else if (ground == Snow && c.Area >= Mountains && top > Sea && top < 110 && pick % (c.Kind > 0.15f ? 30 : 140) == 0) Tree(terrain, foot, pick / 7, true, room);
                }
        }

        static bool Taken(List<Site> sites, int x, int z)
        {
            foreach (Site s in sites)
            {
                int dx = x - s.X, dz = z - s.Z, r = s.Pad + 1;
                if (dx * dx + dz * dz <= r * r) return true;
            }
            return false;
        }

        static void Put(BlockTerrain terrain, int x, int y, int z, int block, bool throughLeaves)
        {
            if (y > Bottom + 126) return;
            int i = terrain.MakeIndexFromWorldIndexVector(new IntVector3(x, y, z));
            if (i >= 0 && (Open(terrain._blocks[i]) || throughLeaves && terrain._blocks[i] == Leaves)) terrain._blocks[i] = block;
        }

        void Tree(BlockTerrain terrain, IntVector3 foot, int pick, bool pine, int room)
        {
            int tall = pine ? 8 + pick % 5 : 5 + pick % 4 - (3 - room) / 2;
            for (int i = 0; i < tall; i++) Put(terrain, foot.X, foot.Y + i, foot.Z, Log, true);
            for (int y = pine ? 2 : tall - 3; y <= tall + (pine ? 1 : 2); y++)
            {
                float radius = pine
                    ? (tall + 1.6f - y) / tall * 3.1f * ((y & 1) == 0 ? 1f : 0.62f)
                    : (float)Math.Sqrt(Math.Max(0, 8.6 - (y - tall) * (y - tall) * 1.5));
                Crown(terrain, foot, y, Math.Min(radius, room + 0.5f));
            }
        }

        /// <summary>One layer of leaves.</summary>
        void Crown(BlockTerrain terrain, IntVector3 foot, int y, float radius)
        {
            for (int dx = -3; dx <= 3; dx++)
                for (int dz = -3; dz <= 3; dz++)
                {
                    // Not into the next chunk: whether that leaf stays would depend on which chunk is built first.
                    if (_mended && ((foot.X + dx) >> 4 != foot.X >> 4 || (foot.Z + dz) >> 4 != foot.Z >> 4)) continue;
                    float ragged = _noise.At((foot.X + dx) * 0.6f, (foot.Y - Bottom + y) * 0.6f, (foot.Z + dz) * 0.6f) * 0.8f;
                    if ((float)Math.Sqrt(dx * dx + dz * dz) + ragged <= radius) Put(terrain, foot.X + dx, foot.Y + y, foot.Z + dz, Leaves, false);
                }
        }

        /// <summary>Low and wide, with leaves hanging down like beards.</summary>
        void SwampTree(BlockTerrain terrain, IntVector3 foot, int pick, int room)
        {
            int tall = 6 + pick % 3;
            for (int i = 0; i < tall; i++) Put(terrain, foot.X, foot.Y + i, foot.Z, Log, true);
            Crown(terrain, foot, tall - 1, room + 0.4f);
            Crown(terrain, foot, tall, room - 0.4f);
            if (room < 3) return;
            for (int side = 0; side < 8; side++)
            {
                int dx = side < 3 ? -3 : side < 5 ? 0 : 3, dz = side % 3 == 0 ? -2 : side % 3 == 1 ? 2 : 0, down = _noise.Pick(foot.X + side * 5, foot.Z) % 4;
                if (dx == 0) dz = side == 3 ? -3 : 3;
                for (int i = 0; i < down; i++) Put(terrain, foot.X + dx, foot.Y + tall - 2 - i, foot.Z + dz, Leaves, false);
            }
        }

        static void Palm(BlockTerrain terrain, IntVector3 foot, int pick)
        {
            int tall = 6 + pick % 3;
            for (int i = 0; i < tall; i++) Put(terrain, foot.X, foot.Y + i, foot.Z, Log, true);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    for (int r = 1; r <= (dx == 0 || dz == 0 ? 3 : 2); r++)
                        Put(terrain, foot.X + dx * r, foot.Y + tall - (r == 3 ? 1 : 0), foot.Z + dz * r, Leaves, false);
        }
    }
}

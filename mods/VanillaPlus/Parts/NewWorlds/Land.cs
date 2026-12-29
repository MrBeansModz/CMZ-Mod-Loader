using System;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.Terrain.WorldBuilders;
using DNA.Drawing.Noise;

namespace NewWorlds
{
    /// <summary>
    /// The first recipe, for worlds made with New Worlds 0.1 to 0.3. The surface is our own. Caves, ores, loot, crash sites, hell and bedrock come from the game's own
    /// builders, and each area lies about as far from the start as in the original.
    ///
    /// WARNING: a save holds only the blocks that players changed, and all others are worked out here again every time.
    /// Any change to the numbers in this file or in LandNoise changes the land under people's houses. Once a version has
    /// been given to players, make a new recipe instead.
    /// </summary>
    class Land : Recipe
    {
        /// <summary>Water fills block layer 66 and everything open below it. Layer 0 is the bottom of the world.</summary>
        public const int Sea = 66;
        public const int Bottom = -64;
        public const float WaterHeight = Sea + Bottom + 0.85f;
        /// <summary>In a floor list: no lake or sea here.</summary>
        public const byte Dry = 255;

        const int Size = 16, Height = 128;
        const int Wasteland = 3000;             // from here out, the game's own land without water
        const float PitScale = 0.0046875f, PitEdge = 0.42f;     // the game digs crash sites where this noise is over 0.5
        const int Wood = 0, Islands = 1, Desert = 2, Mountains = 3, Arctic = 4;

        static readonly int None = Type(BlockTypeEnum.NumberOfBlocks), Empty = Type(BlockTypeEnum.Empty), Rock = Type(BlockTypeEnum.Rock),
            Dirt = Type(BlockTypeEnum.Dirt), Grass = Type(BlockTypeEnum.Grass), Sand = Type(BlockTypeEnum.Sand), Snow = Type(BlockTypeEnum.Snow),
            Ice = Type(BlockTypeEnum.Ice), Log = Type(BlockTypeEnum.Log), Leaves = Type(BlockTypeEnum.Leaves);

        readonly LandNoise _noise;
        readonly PerlinNoise _pits;
        readonly CaveBiome _caves;
        readonly OreDepositer _ores;
        readonly BedrockDepositer _bedrock;
        readonly HellFloorBiome _hell;
        readonly HellCeilingBiome _hellTop;
        readonly CrashSiteDepositer _crashSites;
        readonly OriginBiome _origin;
        readonly DecentBiome _wasteland;

        struct Column
        {
            public float Top;
            public float Overhang;      // how far cliffs may lean out, in blocks
            public float Distance;
            public float Cold;
            public int Area;
        }

        public Land(WorldInfo world)
        {
            // The game's noise tables are shared by all its builders, so they must all be made before any land is.
            _caves = new CaveBiome(world);
            _caves.SetLootModifiersByGameMode();
            _ores = new OreDepositer(world);
            _bedrock = new BedrockDepositer(world);
            _hell = new HellFloorBiome(world);
            _hellTop = new HellCeilingBiome(world);
            _crashSites = new CrashSiteDepositer(world);
            _origin = new OriginBiome(world);
            _wasteland = new DecentBiome(world);
            _pits = new PerlinNoise(new Random(world.Seed));
            _noise = new LandNoise(world.Seed);
        }

        static int Type(BlockTypeEnum type) { return Block.SetType(0, type); }
        static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static float Mix(float a, float b, float t) { return a + (b - a) * t; }
        static float Step(float from, float to, float v) { v = Clamp((v - from) / (to - from)); return v * v * (3 - 2 * v); }

        /// <summary>The game's world repeats mirrored every 4400 blocks.</summary>
        static float Fold(float d)
        {
            int turns = 0;
            while (d > 4400) { d -= 4400; turns++; }
            return (turns & 1) != 0 ? 4400 - d : d;
        }

        bool Pit(int x, int z, float distance)
        {
            return distance > 300 && distance < 3600 && _pits.ComputeNoise(PitScale * x, PitScale * z) > PitEdge;
        }

        Column Shape(int x, int z)
        {
            Column c = new Column();
            float real = Fold((float)Math.Sqrt((double)x * x + (double)z * z));
            c.Distance = real;
            // Wavy borders between the areas instead of perfect circles.
            float d = real + 70 * _noise.Sum(x + 900, z - 300, 1 / 260f, 3) * Step(120, 300, real);

            float land = _noise.Sum(x, z, 1 / 330f, 4) * 1.7f, hill = _noise.Sum(x + 5000, z, 1 / 90f, 4) * 1.6f;
            float fine = _noise.Sum(x, z + 5000, 1 / 28f, 2);
            float ridge = Math.Max(0, 1 - Math.Abs(_noise.Sum(x - 7000, z, 1 / 190f, 5)) * 3.2f);
            ridge *= ridge;

            float woods = 75 + land * 12 + hill * 9 * Clamp(0.55f + land) + ridge * 26 * Step(0.12f, 0.5f, land) + fine * 2;

            float islands = 70.5f + land * 26 + hill * 9 + fine * 2;
            if (islands > 66) islands = 66 + (islands - 66) * 1.25f;
            float peak = Step(0.25f, 0.55f, _noise.Sum(x + 3000, z + 900, 1 / 75f, 2) * 1.7f);
            islands += peak * 34 * Step(61, 70, islands);

            float mesas = _noise.Sum(x + 200, z + 8000, 1 / 130f, 3) * 1.8f;
            float dunes = 1 - Math.Abs(_noise.At((x * 0.8f + z * 0.35f) / 34f + fine * 0.2f, (z * 0.8f - x * 0.35f) / 95f, 3.7f)) * 1.9f;
            float desert = 69 + land * 5 + dunes * 6;
            desert += Step(0.22f, 0.32f, mesas) * 13 + Step(0.42f, 0.5f, mesas) * 12 + Step(0.62f, 0.68f, mesas) * 8;
            desert -= Step(0.35f, 0.6f, -land) * 13 * (1 - Step(0.05f, 0.2f, mesas));

            float mountains = 68 + land * 12 + ridge * 46 + hill * 9 + fine * 3;
            float arctic = 67 + land * 15 + hill * 6 + ridge * 14 * Step(0, 0.4f, land);

            c.Top = Mix(woods, islands, Step(200, 320, d));
            c.Top = Mix(c.Top, desert, Step(880, 1020, d));
            c.Top = Mix(c.Top, mountains, Step(1570, 1730, d));
            c.Top = Mix(c.Top, arctic, Step(2270, 2430, d));
            c.Area = d < 260 ? Wood : d < 950 ? Islands : d < 1650 ? Desert : d < 2350 ? Mountains : Arctic;
            c.Cold = Step(1650, 2300, d);

            // Rivers cut down to the sea, except through high mountains.
            float river = Math.Abs(_noise.Sum(x + 1234, z + 4321, 1 / 240f, 3));
            float cut = (1 - Step(0.018f, 0.10f, river)) * (1 - Step(20, 40, c.Top - 66)) * Step(30, 90, real);
            if (c.Top > 62) c.Top = Mix(c.Top, 61.5f, cut);

            c.Top = Mix(74, c.Top, Step(8, 40, real));        // dry, level ground at the start
            if (c.Top > 71)
                c.Overhang = Step(71, 84, c.Top) * (c.Area == Islands ? 9 : c.Area == Mountains ? 7 : c.Area == Wood ? 4 : 0);
            if (c.Top < 46) c.Top = 46;
            if (c.Top > 121) c.Top = Math.Min(124, 121 + (c.Top - 121) * 0.1f);
            return c;
        }

        public override void Build(BlockTerrain terrain, IntVector3 corner)
        {
            terrain.WaterLevel = WaterHeight;
            terrain.IsWaterWorld = true;
            int[] blocks = terrain._blocks;
            Column[] columns = new Column[Size * Size];
            int[] saved = new int[Height];

            for (int cz = 0; cz < Size; cz++)
                for (int cx = 0; cx < Size; cx++)
                {
                    if (terrain._resetRequested) return;
                    int x = cx + corner.X, z = cz + corner.Z;
                    Column c = Shape(x, z);
                    int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(x, corner.Y, z));
                    if (at < 0) return;
                    columns[cz * Size + cx] = c;

                    if (c.Distance < Wasteland) Surface(blocks, at, x, z, c);
                    float rich = Clamp(c.Distance / 3600);
                    float hell = c.Distance < Wasteland || c.Distance >= 3600 ? 1 : 1 - (c.Distance - Wasteland) / 600;
                    if (c.Distance >= Wasteland && c.Distance < 3600) _wasteland.BuildColumn(terrain, x, z, corner.Y, 1 - hell);
                    _hellTop.BuildColumn(terrain, x, z, corner.Y, hell);
                    if (c.Distance > 300 && c.Distance < 3600) _crashSites.BuildColumn(terrain, x, z, corner.Y, rich);
                    Caves(terrain, blocks, at, x, z, corner.Y, c, saved);
                    _ores.BuildColumn(terrain, x, z, corner.Y, rich);
                    _hell.BuildColumn(terrain, x, z, corner.Y, hell);
                    _bedrock.BuildColumn(terrain, x, z, corner.Y, 1);
                    _origin.BuildColumn(terrain, x, z, corner.Y, 1);
                }

            byte[] floor = FindFloor(terrain, blocks, corner, columns);
            Seal(terrain, blocks, corner, columns, floor);
            Plants(terrain, blocks, corner, columns);
            SetFloor(corner, floor);
            _hell.PostChunkProcess();
        }

        void Surface(int[] blocks, int at, int x, int z, Column c)
        {
            int top = (int)Math.Floor(c.Top), high = Math.Min(125, top + (int)c.Overhang + 1);
            float jitter = _noise.At(x * 0.37f, z * 0.37f, 9.5f) * 3;
            bool beach = c.Top < 68.6f + jitter * 0.4f;
            int depth = -1;
            for (int y = high; y >= 0; y--)
            {
                bool solid = y <= top;
                if (c.Overhang > 0.5f && y > top - 14)
                    solid = c.Top - y + _noise.At(x / 13f, y / 9f, z / 13f) * c.Overhang * 1.5f > 0;
                if (!solid) { depth = -1; continue; }
                depth++;

                int block = Rock;
                if (beach && depth < 5 && c.Area != Arctic) block = Sand;
                else if (c.Area == Desert)
                {
                    if (depth < 4 && y < 80 || depth < 1 && y < 84) block = Sand;
                    else if (y > 78 && y / 3 % 3 == 1) block = Dirt;
                }
                else if (c.Area == Arctic)
                {
                    if (depth < 4) block = depth > 0 && y < Sea ? Sand : Snow;
                }
                else if (depth < 4)
                {
                    int soil = depth == 0 ? Grass : Dirt;
                    if (y > Mix(112, 88, c.Cold) + jitter) block = Snow;
                    else if (c.Area == Mountains) block = y > 82 + jitter || depth > 2 ? Rock : soil;
                    else block = y > 98 + jitter * 2 ? Rock : soil;
                }
                blocks[at + y] = block;
            }
            // A sheet of ice with open water in it.
            if (c.Area == Arctic && top < Sea && _noise.Sum(x, z, 1 / 40f, 3) <= 0.16f) blocks[at + Sea] = Ice;
        }

        /// <summary>The game's caves, but none right beside water.</summary>
        void Caves(BlockTerrain terrain, int[] blocks, int at, int x, int z, int minY, Column c, int[] saved)
        {
            bool pit = Pit(x, z, c.Distance), nearWater = c.Distance < Wasteland && (pit || c.Top < 80);
            if (nearWater) Buffer.BlockCopy(blocks, at * 4, saved, 0, Height * 4);
            _caves.BuildColumn(terrain, x, z, minY, 1);
            if (!nearWater) return;
            int from = pit ? 14 : c.Top < 55 ? Math.Max(40, (int)c.Top - 5) : 50;
            Buffer.BlockCopy(saved, from * 4, blocks, (at + from) * 4, (Sea + 2 - from) * 4);
        }

        /// <summary>Every column that is open to the sky below the water line belongs to a lake or the sea.</summary>
        static byte[] FindFloor(BlockTerrain terrain, int[] blocks, IntVector3 corner, Column[] columns)
        {
            byte[] floor = new byte[Size * Size];
            for (int i = 0; i < floor.Length; i++)
            {
                floor[i] = Dry;
                if (columns[i].Distance >= Wasteland) continue;
                int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(corner.X + i % Size, corner.Y, corner.Z + i / Size));
                int y = Height - 1;
                while (y > 0 && (Open(blocks[at + y]) || y == Sea && blocks[at + y] == Ice)) y--;
                if (y < Sea) floor[i] = (byte)y;
            }
            return floor;
        }

        static bool Open(int block) { return block == None || block == Empty; }

        /// <summary>Closes caves that still open into a lake from the side, so that no lake ends in a wall of water.</summary>
        void Seal(BlockTerrain terrain, int[] blocks, IntVector3 corner, Column[] columns, byte[] floor)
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
                        Column n = Shape(corner.X + nx, corner.Z + nz);
                        if (n.Distance >= Wasteland) continue;
                        if (Pit(corner.X + nx, corner.Z + nz, n.Distance)) f = 20;
                        else if (n.Top < Sea) f = (int)Math.Floor(n.Top);
                    }
                    lowest = Math.Min(lowest, f);
                }
                if (lowest == Dry) continue;
                int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(corner.X + cx, corner.Y, corner.Z + cz));
                for (int y = lowest + 1; y <= Sea; y++)
                    if (Open(blocks[at + y])) blocks[at + y] = Rock;
            }
        }

        // Plants stay three blocks away from the edge of the chunk, because only this chunk may be written to.
        void Plants(BlockTerrain terrain, int[] blocks, IntVector3 corner, Column[] columns)
        {
            for (int cz = 3; cz < 13; cz++)
                for (int cx = 3; cx < 13; cx++)
                {
                    Column c = columns[cz * Size + cx];
                    if (c.Distance < 14 || c.Distance > Wasteland - 50) continue;
                    int x = cx + corner.X, z = cz + corner.Z, pick = _noise.Pick(x, z);
                    int at = terrain.MakeIndexFromWorldIndexVector(new IntVector3(x, corner.Y, z)), top = 118;
                    while (top > 40 && (Open(blocks[at + top]) || blocks[at + top] == Leaves)) top--;
                    int ground = blocks[at + top];
                    IntVector3 foot = new IntVector3(x, corner.Y + top + 1, z);
                    if (ground == Grass && top < 108)
                    {
                        float forest = _noise.Sum(x + 77, z, 1 / 70f, 2) * 1.8f;
                        if (pick % (forest > 0.15f ? 34 : forest > -0.15f ? 90 : 420) == 0) Tree(terrain, foot, pick / 7, c.Area == Mountains || top > 92);
                    }
                    else if (ground == Sand && top >= Sea && top < 71 && c.Area <= Desert)
                    {
                        if (pick % 75 == 0) Palm(terrain, foot, pick / 7);
                    }
                    else if (ground == Snow && c.Area >= Mountains && top > Sea && top < 100 && pick % 110 == 0) Tree(terrain, foot, pick / 7, true);
                }
        }

        static void Put(BlockTerrain terrain, int x, int y, int z, int block, bool throughLeaves)
        {
            if (y > Bottom + 126) return;
            int i = terrain.MakeIndexFromWorldIndexVector(new IntVector3(x, y, z));
            if (i >= 0 && (Open(terrain._blocks[i]) || throughLeaves && terrain._blocks[i] == Leaves)) terrain._blocks[i] = block;
        }

        void Tree(BlockTerrain terrain, IntVector3 foot, int pick, bool pine)
        {
            int tall = pine ? 8 + pick % 5 : 5 + pick % 4;
            for (int i = 0; i < tall; i++) Put(terrain, foot.X, foot.Y + i, foot.Z, Log, true);
            for (int y = pine ? 2 : tall - 3; y <= tall + (pine ? 1 : 2); y++)
            {
                float radius = pine
                    ? (tall + 1.6f - y) / tall * 3.1f * ((y & 1) == 0 ? 1f : 0.62f)
                    : (float)Math.Sqrt(Math.Max(0, 8.6 - (y - tall) * (y - tall) * 1.5));
                for (int dx = -3; dx <= 3; dx++)
                    for (int dz = -3; dz <= 3; dz++)
                    {
                        float ragged = _noise.At((foot.X + dx) * 0.6f, (foot.Y - Bottom + y) * 0.6f, (foot.Z + dz) * 0.6f) * 0.8f;
                        if ((float)Math.Sqrt(dx * dx + dz * dz) + ragged <= radius) Put(terrain, foot.X + dx, foot.Y + y, foot.Z + dz, Leaves, false);
                    }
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

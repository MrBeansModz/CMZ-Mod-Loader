using System;
using DNA;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace NewWorlds
{
    /// <summary>A corner of the water's surface.</summary>
    struct WaterVertex : IVertexType
    {
        public Vector4 Place;           // position, and how deep the water is there
        public Vector2 Light;           // sun and torches, 0 to 1

        public static readonly VertexDeclaration Declaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0),
            new VertexElement(16, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0));
        VertexDeclaration IVertexType.VertexDeclaration { get { return Declaration; } }
    }

    /// <summary>The water of one 16 x 16 chunk.</summary>
    class Pool
    {
        public int X = int.MinValue, Z;                         // chunk
        public bool Known;
        /// <summary>For each column, one bit for each block layer with water. The highest bit is the top layer of the lakes.</summary>
        public readonly ulong[] Wet = new ulong[256];
        /// <summary>For each column and bit, how many blocks the water ran from a lake. Null: all of it is lake.</summary>
        public byte[] Steps;
        public readonly byte[] Light = new byte[256];           // above the water: sun, and torches * 16
        public WaterVertex[] Surface;                           // four for each block, or null
        public long Mark;                                       // tells one surface from another
        public bool Changed;
        public VertexBuffer Buffer;
    }

    /// <summary>
    /// Knows where water is. There are no water blocks, because the game without this mod could not read them. Water is
    /// worked out from the land's own lakes and the blocks as they are now, so nothing is saved, and online every player
    /// gets the same. It runs into holes and tunnels dug beside a lake, up to Reach blocks, and leaves again when they are
    /// closed. That also keeps a room on the lake floor dry, if it has walls and a roof.
    /// </summary>
    class Lakes
    {
        const int Size = 16, Height = 128, World = 384, Chunks = World / Size;
        const ulong Top = 1UL << 63;
        const int Reach = 24;
        const int PerFrame = 10, NearEvery = 6;
        static readonly int[] Dx = { 1, -1, 0, 0 }, Dz = { 0, 0, 1, -1 };

        readonly Pool[] _pools = new Pool[Chunks * Chunks];     // each chunk's place repeats every 24 chunks
        readonly bool[] _stops = new bool[(int)BlockTypeEnum.NumberOfBlocks + 1];
        readonly WaterVertex[] _scratch = new WaterVertex[4 * 256];
        readonly ulong[] _sideWet = new ulong[4];
        readonly Pool[] _sidePool = new Pool[4];
        int _next, _frame;

        /// <summary>The top layer of the water, and the layer of bit 0. The Meadow mod reads Lowest too.</summary>
        public readonly int Sea, Lowest;
        /// <summary>The height of the water's surface in the world.</summary>
        public readonly float Surface;

        public Lakes(int sea)
        {
            Sea = sea;
            Lowest = sea - 63;
            Surface = sea + Land.Bottom + 0.85f;
            for (int i = 0; i < _pools.Length; i++) _pools[i] = new Pool();
            for (int i = 0; i < _stops.Length; i++)
            {
                BlockTypeEnum type = (BlockTypeEnum)i;
                _stops[i] = i >= (int)BlockTypeEnum.NumberOfBlocks || type == BlockTypeEnum.DeepLava || BlockType.GetType(type).BlockPlayer;
            }
        }

        public Pool[] Pools { get { return _pools; } }

        static int Slot(int chunkX, int chunkZ)
        {
            int x = chunkX % Chunks, z = chunkZ % Chunks;
            return (x < 0 ? x + Chunks : x) + (z < 0 ? z + Chunks : z) * Chunks;
        }

        Pool Find(int x, int z)
        {
            Pool p = _pools[Slot(x >> 4, z >> 4)];
            return p.Known && p.X == x >> 4 && p.Z == z >> 4 ? p : null;
        }

        static int Cell(int x, int z) { return (x & 15) + (z & 15) * Size; }

        /// <summary>True if this spot, in world coordinates, is in water.</summary>
        public bool Wet(Vector3 at)
        {
            if (at.Y >= Surface) return false;
            int x = (int)Math.Floor(at.X), z = (int)Math.Floor(at.Z), bit = (int)Math.Floor(at.Y) - Land.Bottom - Lowest;
            Pool p = Find(x, z);
            return p != null && bit >= 0 && (p.Wet[Cell(x, z)] >> bit & 1) != 0;
        }

        /// <summary>Reads some chunks again. The whole view takes about a second, the player's surroundings a tenth of that.</summary>
        public void Update(BlockTerrain terrain, Recipe land)
        {
            _frame++;
            IntVector3 min = terrain._worldMin;
            int cx = min.X >> 4, cz = min.Z >> 4;
            if (_frame % NearEvery == 0)
            {
                int px = (int)Math.Floor(terrain.EyePos.X) >> 4, pz = (int)Math.Floor(terrain.EyePos.Z) >> 4;
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) Read(terrain, land, min, px + dx, pz + dz);
            }
            for (int i = 0; i < PerFrame; i++)
            {
                Read(terrain, land, min, cx + _next % Chunks, cz + _next / Chunks);
                _next = (_next + 1) % _pools.Length;
            }
        }

        void Read(BlockTerrain terrain, Recipe land, IntVector3 min, int cx, int cz)
        {
            int[] blocks = terrain._blocks;
            int x0 = cx * Size - min.X, z0 = cz * Size - min.Z;
            if (x0 < 0 || z0 < 0 || x0 + Size > World || z0 + Size > World) return;
            byte[] floor = land.Floor(cx, cz);
            if (floor == null) return;

            Pool p = _pools[Slot(cx, cz)];
            if (p.X != cx || p.Z != cz)
            {
                p.X = cx; p.Z = cz;
                p.Known = false;
                p.Steps = null;
                p.Surface = null;
                p.Changed = true;
                p.Mark = 0;
                Array.Clear(p.Wet, 0, 256);
            }

            bool ran = false;
            for (int z = 0; z < Size; z++)
                for (int x = 0; x < Size; x++)
                {
                    int i = x + z * Size, at = ((x0 + x) + (z0 + z) * World) * Height;
                    // Not built yet, or the game is moving its blocks right now. What was known stays until the next read.
                    if (Block.GetTypeIndex(blocks[at]) == BlockTypeEnum.NumberOfBlocks || Block.IsUninitialized(blocks[at])) return;
                    ulong wet = 0;
                    if (floor[i] != Land.Dry)
                    {
                        int y = Sea;
                        if (Block.GetTypeIndex(blocks[at + y]) == BlockTypeEnum.Ice) y--;
                        for (; y >= Lowest && !Stops(blocks[at + y]); y--) wet |= 1UL << y - Lowest;
                    }
                    ulong lake = wet;
                    wet |= Flow(blocks, at, cx * Size + x, cz * Size + z, i, wet, p);
                    ran |= wet != lake;
                    p.Wet[i] = wet;
                    int above = blocks[at + Sea + 1];
                    p.Light[i] = (byte)(Block.GetSunLightLevel(above) & 15 | (Block.GetTorchLightLevel(above) & 15) << 4);
                }
            if (!ran) p.Steps = null;

            IntVector3 now = terrain._worldMin;
            if (now.X != min.X || now.Z != min.Z || terrain._blocks != blocks) { p.Known = false; return; }
            p.Known = true;
            Cover(p);
        }

        bool Stops(int block)
        {
            int type = (int)Block.GetTypeIndex(block);
            return type < 0 || type >= _stops.Length || _stops[type];
        }

        /// <summary>
        /// Water from the columns beside this one. It fills every open stretch that it reaches from top to bottom, but never above
        /// the lake. Each step counts one up, so water that lost its lake counts itself out of Reach and is gone.
        /// </summary>
        ulong Flow(int[] blocks, int at, int x, int z, int i, ulong lake, Pool own)
        {
            ulong beside = 0, wet = 0;
            for (int s = 0; s < 4; s++)
            {
                Pool p = Find(x + Dx[s], z + Dz[s]);
                _sidePool[s] = p;
                beside |= _sideWet[s] = p == null ? 0 : p.Wet[Cell(x + Dx[s], z + Dz[s])];
            }
            beside &= ~lake;
            if (own.Steps != null && lake != 0)
                for (int b = 0; b < 64; b++) if ((lake >> b & 1) != 0) own.Steps[i * 64 + b] = 0;
            if (beside == 0) return 0;

            for (int b = 63; b >= 0; b--)
            {
                if ((beside >> b) == 0 && (beside & ((1UL << b) - 1)) == 0) break;
                if ((lake >> b & 1) != 0 || Stops(blocks[at + Lowest + b])) continue;
                // One open stretch, from b down to end.
                int end = b, best = Reach + 1;
                while (end > 0 && (lake >> end - 1 & 1) == 0 && !Stops(blocks[at + Lowest + end - 1])) end--;
                for (int c = b; c >= end; c--)
                    for (int s = 0; s < 4; s++)
                    {
                        if ((_sideWet[s] >> c & 1) == 0) continue;
                        byte[] steps = _sidePool[s].Steps;
                        int step = steps == null ? 1 : steps[Cell(x + Dx[s], z + Dz[s]) * 64 + c] + 1;
                        if (step < best) best = step;
                    }
                if (best <= Reach)
                {
                    if (own.Steps == null) own.Steps = new byte[256 * 64];
                    for (int c = b; c >= end; c--) { wet |= 1UL << c; own.Steps[i * 64 + c] = (byte)best; }
                }
                b = end;
            }
            return wet;
        }

        /// <summary>One flat square for every column with water in the top layer.</summary>
        void Cover(Pool p)
        {
            int n = 0;
            long mark = 17;
            for (int z = 0; z < Size; z++)
                for (int x = 0; x < Size; x++)
                {
                    int i = x + z * Size, wx = p.X * Size + x, wz = p.Z * Size + z;
                    if ((p.Wet[i] & Top) == 0) continue;
                    mark = mark * 31 + i;
                    for (int c = 0; c < 4; c++)
                    {
                        int cx = wx + (c == 1 || c == 2 ? 1 : 0), cz = wz + (c >= 2 ? 1 : 0);
                        Vector3 corner = Corner(cx, cz, p.Light[i]);
                        _scratch[n].Place = new Vector4(cx, Surface, cz, corner.X);
                        _scratch[n++].Light = new Vector2(corner.Y, corner.Z);
                        mark = ((mark * 31 + (long)(corner.X * 4)) * 31 + (long)(corner.Y * 60)) * 31 + (long)(corner.Z * 60);
                    }
                }
            if (n == 0) mark = 0;
            if (mark == p.Mark) return;
            p.Mark = mark;
            p.Changed = true;
            p.Surface = null;
            if (n == 0) return;
            p.Surface = new WaterVertex[n];
            Array.Copy(_scratch, p.Surface, n);
        }

        /// <summary>The mean depth and light of the four columns around a corner, so that the water fades out toward the shore.</summary>
        Vector3 Corner(int x, int z, int light)
        {
            float sum = 0, most = 0, sun = 0, torch = 0;
            int lit = 0;
            for (int k = 0; k < 4; k++)
            {
                int cx = x - (k & 1), cz = z - (k >> 1);
                Pool p = Find(cx, cz);
                if (p == null) { sum += 2; most = 2; continue; }
                ulong wet = p.Wet[Cell(cx, cz)];
                if ((wet & Top) == 0) continue;
                int layers = 1;
                while (layers < 12 && (wet << layers & Top) != 0) layers++;
                sum += layers - 0.15f;
                most = Math.Max(most, layers);
                sun += p.Light[Cell(cx, cz)] & 15;
                torch += p.Light[Cell(cx, cz)] >> 4;
                lit++;
            }
            if (lit == 0) { lit = 1; sun = light & 15; torch = light >> 4; }
            // A ditch one block wide has only shores, and must not become invisible.
            return new Vector3(Math.Max(sum / 4, Math.Min(most, 1) * 0.45f), sun / lit / 15, torch / lit / 15);
        }

        public void Dispose()
        {
            foreach (Pool p in _pools)
            {
                Gate.Drop(p.Buffer);
                p.Buffer = null;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GlowAndReflections
{
    /// <summary>
    /// How bright and how thick the air is around the player, in cells of 2 blocks: red is how much of the sun
    /// gets there, green the sky, blue lamps, and alpha how thick the fog is. The picture repeats every 256 blocks,
    /// so walking only needs the new columns. One column of the world is read again per frame.
    /// </summary>
    class FogVolume : IDisposable
    {
        const int Cell = 2, Size = 16, Height = 128, World = 384;
        const int Side = Size / Cell;                   // cells across a column of the world
        const int Wide = 128, High = Height / Cell;
        const int Radius = 5;                           // columns
        const float Thinner = 10f;                      // blocks of height that make the fog about a third as thick
        const int Highest = 36;                         // blocks above the ground without any fog
        const int NearSteps = 10, FarSteps = 18;        // of the look towards the sun
        const float FarStep = 2.5f;

        /// <summary>1 / blocks in one repeat.</summary>
        public static readonly Vector3 Scale = new Vector3(1f / (Wide * Cell), 1f / Height, 1f / (Wide * Cell));

        readonly Texture3D _texture;
        readonly Color[] _cells = new Color[Side * High * Side];
        readonly bool[] _open = new bool[Side * High * Side];
        readonly float[] _through;                      // by block type: how much sunlight passes
        readonly bool[] _tree;
        readonly Dictionary<long, int> _read = new Dictionary<long, int>();
        readonly List<long> _far = new List<long>();
        int _frame;

        public FogVolume(GraphicsDevice device)
        {
            _texture = new Texture3D(device, Wide, High, Wide, false, SurfaceFormat.Color);
            _texture.SetData(new Color[Wide * High * Wide]);
            _through = new float[(int)BlockTypeEnum.NumberOfBlocks];
            _tree = new bool[_through.Length];
            for (int i = 0; i < _through.Length; i++)
            {
                BlockTypeEnum id = (BlockTypeEnum)i;
                _through[i] = id == BlockTypeEnum.Leaves ? 0.5f : BlockType.GetType(id).Opaque ? 0f : 1f;
                _tree[i] = id == BlockTypeEnum.Leaves || id == BlockTypeEnum.Log;
            }
        }

        public Texture3D Texture { get { return _texture; } }

        /// <summary>The camera's place within one repeat, for the shader.</summary>
        public static Vector3 Place(Vector3 eye, BlockTerrain terrain)
        {
            const float repeat = Wide * Cell;
            return new Vector3(eye.X - (float)Math.Floor(eye.X / repeat) * repeat, eye.Y - terrain._worldMin.Y,
                eye.Z - (float)Math.Floor(eye.Z / repeat) * repeat);
        }

        public void Update(BlockTerrain terrain)
        {
            _frame++;
            int px = (int)Math.Floor(terrain.EyePos.X / Size), pz = (int)Math.Floor(terrain.EyePos.Z / Size);
            _far.Clear();
            foreach (long key in _read.Keys)
                if (Math.Abs((int)(key >> 32) - px) > Radius + 1 || Math.Abs((int)key - pz) > Radius + 1) _far.Add(key);
            foreach (long key in _far) _read.Remove(key);

            // Unread columns first, nearest first. Then the one that was read longest ago.
            int bestX = 0, bestZ = 0, best = int.MinValue;
            for (int cz = pz - Radius; cz <= pz + Radius; cz++)
                for (int cx = px - Radius; cx <= px + Radius; cx++)
                {
                    int last;
                    int score = _read.TryGetValue(Key(cx, cz), out last)
                        ? _frame - last : 1000000 - (cx - px) * (cx - px) - (cz - pz) * (cz - pz);
                    if (score > best) { best = score; bestX = cx; bestZ = cz; }
                }
            _read[Key(bestX, bestZ)] = _frame;
            if (!Read(terrain, bestX, bestZ)) return;
            int left = Wrap(bestX * Side), front = Wrap(bestZ * Side);
            _texture.SetData(0, left, 0, left + Side, High, front, front + Side, _cells, 0, _cells.Length);
        }

        static long Key(int cx, int cz) { return ((long)cx << 32) | (uint)cz; }

        static int Wrap(int cell) { return cell & (Wide - 1); }

        bool Read(BlockTerrain terrain, int cx, int cz)
        {
            // The game moves its block array from another thread when the player walks far, see Surfaces.Scan.
            IntVector3 min = terrain._worldMin;
            int[] blocks = terrain._blocks;
            int x0 = cx * Size - min.X, z0 = cz * Size - min.Z;
            Array.Clear(_cells, 0, _cells.Length);
            if (x0 < 0 || z0 < 0 || x0 + Size > World || z0 + Size > World) return true;

            Vector3 toSun = terrain.VectorToSun;
            for (int z = 0; z < Side; z++)
                for (int x = 0; x < Side; x++)
                {
                    int ground = Ground(blocks, x0 + x * Cell, z0 + z * Cell);
                    for (int y = 0; y < High; y++) ReadCell(blocks, x0, z0, x, y, z, ground, toSun);
                }
            CoverWalls();
            IntVector3 now = terrain._worldMin;
            return now.X == min.X && now.Z == min.Z && terrain._blocks == blocks;
        }

        /// <summary>The height of the highest solid block here that is not part of a tree.</summary>
        int Ground(int[] blocks, int x, int z)
        {
            int row = x * Height + z * Height * World;
            for (int y = Height - 1; y > 0; y--)
            {
                int block = blocks[row + y];
                if (Block.IsUninitialized(block)) continue;
                int type = (int)Block.GetTypeIndex(block);
                if (type < _through.Length && _through[type] == 0f && !_tree[type]) return y + 1;
            }
            return 0;
        }

        void ReadCell(int[] blocks, int x0, int z0, int x, int y, int z, int ground, Vector3 toSun)
        {
            int cell = Index(x, y, z);
            _open[cell] = false;
            int above = y * Cell + 1 - ground;
            if (above > Highest) { _open[cell] = true; _cells[cell] = new Color(255, 255, 0, 0); return; }

            int count = 0, sky = 0, lamp = 0;
            Vector3 middle = Vector3.Zero;
            for (int i = 0; i < 8; i++)
            {
                int bx = x0 + x * Cell + (i & 1), by = y * Cell + (i >> 1 & 1), bz = z0 + z * Cell + (i >> 2);
                int block = blocks[by + bx * Height + bz * Height * World];
                if (Through(block) == 0f) continue;
                count++;
                sky += Block.GetSunLightLevel(block);
                lamp = Math.Max(lamp, Block.GetTorchLightLevel(block));
                middle += new Vector3(bx + 0.5f, by + 0.5f, bz + 0.5f);
            }
            if (count == 0) return;
            _open[cell] = true;
            float open = sky / (15f * count), bright = lamp / 15f;
            float thick = above < 0 ? 0.4f : (float)Math.Exp(-above / Thinner) * MathHelper.Clamp((Highest - above) / 10f, 0f, 1f);
            float sun = sky == 0 ? 0f : LookToSun(blocks, middle / count, toSun);
            _cells[cell] = new Color(sun, open * open, bright * bright, thick);
        }

        float Through(int block)
        {
            int type = (int)Block.GetTypeIndex(block);
            return type < _through.Length ? _through[type] : 1f;
        }

        float LookToSun(int[] blocks, Vector3 p, Vector3 toSun)
        {
            float light = 1f;
            for (int i = 0; i < NearSteps + FarSteps; i++)
            {
                p += toSun * (i < NearSteps ? 1f : FarStep);
                int x = (int)p.X, y = (int)p.Y, z = (int)p.Z;
                if (p.X < 0 || p.Y < 0 || p.Z < 0 || x >= World || y >= Height || z >= World) break;
                light *= Through(blocks[y + x * Height + z * Height * World]);
                if (light < 0.05f) return 0f;
            }
            return light;
        }

        /// <summary>
        /// The shader blends neighboring cells, so a solid cell gets the light of the air beside it.
        /// Without this, a dark edge would show along the ground and walls.
        /// </summary>
        void CoverWalls()
        {
            for (int z = 0; z < Side; z++)
                for (int y = 0; y < High; y++)
                    for (int x = 0; x < Side; x++)
                    {
                        int cell = Index(x, y, z);
                        if (_open[cell]) continue;
                        if (y + 1 < High && _open[cell + Side]) _cells[cell] = _cells[cell + Side];
                        else if (x > 0 && _open[cell - 1]) _cells[cell] = _cells[cell - 1];
                        else if (x + 1 < Side && _open[cell + 1]) _cells[cell] = _cells[cell + 1];
                        else if (z > 0 && _open[cell - Side * High]) _cells[cell] = _cells[cell - Side * High];
                        else if (z + 1 < Side && _open[cell + Side * High]) _cells[cell] = _cells[cell + Side * High];
                    }
        }

        static int Index(int x, int y, int z) { return x + y * Side + z * Side * High; }

        public void Dispose() { _texture.Dispose(); }
    }
}

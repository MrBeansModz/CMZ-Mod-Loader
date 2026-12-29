using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GlowAndReflections
{
    /// <summary>One block of which a side reflects.</summary>
    struct MirrorCell
    {
        public int X, Y, Z;
        public BlockTypeEnum Type;
    }

    /// <summary>All reflecting sides in a column that lie in the same plane and look the same way.</summary>
    class MirrorFaces
    {
        public int Face;            // in the order of the game's BlockFace
        public int At;              // where the plane crosses its axis
        public MirrorCell[] Cells;

        public long Key { get { return MakeKey(Face, At); } }

        public static long MakeKey(int face, int at) { return ((long)face << 32) | (uint)at; }
    }

    struct TorchSpot
    {
        public Vector3 Middle;
        public BlockFace Facing;
    }

    /// <summary>What glows and what reflects in one 16 x 16 column of the world.</summary>
    class Column
    {
        public int Cx, Cz;
        public int LastScan;
        /// <summary>Triangles over every visible glowing face. The alpha says how strongly it glows.</summary>
        public VertexPositionColor[] Glow;
        public BoundingBox GlowBox;
        public MirrorFaces[] Mirrors;
        public TorchSpot[] Torches;

        public Vector2 Middle { get { return new Vector2(Cx * Surfaces.Size + Surfaces.Size / 2, Cz * Surfaces.Size + Surfaces.Size / 2); } }
    }

    /// <summary>
    /// Finds glowing and shiny blocks around the player by reading the game's block array, a few columns
    /// per frame. Every column is read again about once a second, so digging and building need no patches.
    /// </summary>
    class Surfaces
    {
        public const int Size = 16;
        const int Height = 128, World = 384;
        const int Radius = 5;               // columns
        const int ColumnsPerFrame = 2;
        const int NearEvery = 6;            // frames between reads of the player's own column

        // In the order of the game's BlockFace: +X -Z -X +Z +Y -Y
        public static readonly int[] Dx = { 1, 0, -1, 0, 0, 0 }, Dy = { 0, 0, 0, 0, 1, -1 }, Dz = { 0, -1, 0, 1, 0, 0 };

        readonly Dictionary<long, Column> _columns = new Dictionary<long, Column>();
        readonly List<long> _far = new List<long>();
        readonly byte[] _glowByType, _mirrorByType, _torchByType;

        // Scratch for one column. A face bit is set while that face still has to be covered.
        readonly byte[] _faces = new byte[Size * Size * Height];
        readonly byte[] _power = new byte[Size * Size * Height];
        readonly List<int> _cells = new List<int>();
        readonly List<VertexPositionColor> _vertices = new List<VertexPositionColor>();
        readonly Dictionary<long, List<MirrorCell>> _mirrors = new Dictionary<long, List<MirrorCell>>();
        readonly List<TorchSpot> _torches = new List<TorchSpot>();
        int _frame;

        public Surfaces()
        {
            int n = (int)BlockTypeEnum.NumberOfBlocks;
            _glowByType = new byte[n];
            _mirrorByType = new byte[n];
            _torchByType = new byte[n];
            for (int i = 0; i < n; i++)
            {
                BlockTypeEnum id = (BlockTypeEnum)i;
                BlockType type = BlockType.GetType(id);
                if (type.ParentBlockType == BlockTypeEnum.Torch) _torchByType[i] = 1;
                else if (type.SelfIllumination > 0 && !type.IsItemEntity)
                    _glowByType[i] = (byte)(255 * (0.4f + 0.6f * type.SelfIllumination / 15f));
                if (Shine.Of(id) != null) _mirrorByType[i] = 1;
            }
        }

        public IEnumerable<Column> Columns { get { return _columns.Values; } }

        static long Key(int cx, int cz) { return ((long)cx << 32) | (uint)cz; }

        public void Update(BlockTerrain terrain)
        {
            _frame++;
            int px = (int)Math.Floor(terrain.EyePos.X / Size), pz = (int)Math.Floor(terrain.EyePos.Z / Size);

            _far.Clear();
            foreach (KeyValuePair<long, Column> kv in _columns)
                if (Math.Abs(kv.Value.Cx - px) > Radius + 1 || Math.Abs(kv.Value.Cz - pz) > Radius + 1) _far.Add(kv.Key);
            foreach (long key in _far) _columns.Remove(key);

            if (_frame % NearEvery == 0) Scan(terrain, px, pz);
            for (int i = 0; i < ColumnsPerFrame; i++)
            {
                // Unread columns first, nearest first. Then the one that was read longest ago.
                int bestX = 0, bestZ = 0, bestScore = int.MinValue;
                for (int cz = pz - Radius; cz <= pz + Radius; cz++)
                    for (int cx = px - Radius; cx <= px + Radius; cx++)
                    {
                        Column c;
                        int score;
                        if (_columns.TryGetValue(Key(cx, cz), out c)) score = _frame - c.LastScan;
                        else score = 1000000 - (cx - px) * (cx - px) - (cz - pz) * (cz - pz);
                        if (score > bestScore) { bestScore = score; bestX = cx; bestZ = cz; }
                    }
                Scan(terrain, bestX, bestZ);
            }
        }

        void Scan(BlockTerrain terrain, int cx, int cz)
        {
            Column column;
            if (!_columns.TryGetValue(Key(cx, cz), out column))
            {
                column = new Column();
                column.Cx = cx;
                column.Cz = cz;
                _columns.Add(Key(cx, cz), column);
            }
            column.LastScan = _frame;

            // The game moves its block array from another thread when the player walks far.
            // If that happens during the read, keep what was known and read again soon.
            IntVector3 min = terrain._worldMin;
            int[] blocks = terrain._blocks;
            int x0 = cx * Size - min.X, z0 = cz * Size - min.Z;
            if (x0 < 0 || z0 < 0 || x0 + Size > World || z0 + Size > World) return;

            _cells.Clear();
            _vertices.Clear();
            _mirrors.Clear();
            _torches.Clear();
            for (int z = 0; z < Size; z++)
                for (int x = 0; x < Size; x++)
                {
                    int row = (x0 + x) * Height + (z0 + z) * Height * World;
                    for (int y = 0; y < Height; y++)
                    {
                        int block = blocks[row + y];
                        if (Block.IsUninitialized(block)) continue;
                        int type = (int)Block.GetTypeIndex(block);
                        if (type >= _glowByType.Length) continue;
                        if (_torchByType[type] != 0)
                        {
                            TorchSpot t = new TorchSpot();
                            t.Middle = new Vector3(cx * Size + x + 0.5f, y + min.Y + 0.5f, cz * Size + z + 0.5f);
                            t.Facing = BlockType.GetType((BlockTypeEnum)type).Facing;
                            _torches.Add(t);
                        }
                        else if (_glowByType[type] != 0)
                        {
                            byte faces = 0;
                            for (int f = 0; f < 6; f++)
                                if (SeeThrough(blocks, x0 + x + Dx[f], y + Dy[f], z0 + z + Dz[f])) faces |= (byte)(1 << f);
                            if (faces == 0) continue;
                            int cell = Cell(x, y, z);
                            _faces[cell] = faces;
                            _power[cell] = _glowByType[type];
                            _cells.Add(cell);
                        }
                        else if (_mirrorByType[type] != 0)
                        {
                            // Not the undersides: they are rarely seen.
                            for (int f = 0; f < 5; f++)
                            {
                                int nx = x0 + x + Dx[f], ny = y + Dy[f], nz = z0 + z + Dz[f];
                                if (!SeeThrough(blocks, nx, ny, nz) || Block.GetTypeIndex(blocks[ny + nx * Height + nz * Height * World]) == (BlockTypeEnum)type) continue;
                                MirrorCell m = new MirrorCell();
                                m.X = cx * Size + x;
                                m.Y = y + min.Y;
                                m.Z = cz * Size + z;
                                m.Type = (BlockTypeEnum)type;
                                int at = Dx[f] != 0 ? m.X + Math.Max(Dx[f], 0) : Dy[f] != 0 ? m.Y + 1 : m.Z + Math.Max(Dz[f], 0);
                                List<MirrorCell> list;
                                if (!_mirrors.TryGetValue(MirrorFaces.MakeKey(f, at), out list))
                                    _mirrors.Add(MirrorFaces.MakeKey(f, at), list = new List<MirrorCell>());
                                list.Add(m);
                            }
                        }
                    }
                }
            Cover(new Vector3(cx * Size, min.Y, cz * Size));

            IntVector3 now = terrain._worldMin;
            if (now.X != min.X || now.Z != min.Z || terrain._blocks != blocks) return;
            column.Glow = _vertices.Count == 0 ? null : _vertices.ToArray();
            column.Mirrors = _mirrors.Count == 0 ? null : Group();
            column.Torches = _torches.Count == 0 ? null : _torches.ToArray();
            if (column.Glow != null) column.GlowBox = Box(column.Glow);
        }

        MirrorFaces[] Group()
        {
            MirrorFaces[] result = new MirrorFaces[_mirrors.Count];
            int n = 0;
            foreach (KeyValuePair<long, List<MirrorCell>> kv in _mirrors)
            {
                MirrorFaces faces = new MirrorFaces();
                faces.Face = (int)(kv.Key >> 32);
                faces.At = (int)kv.Key;
                faces.Cells = kv.Value.ToArray();
                result[n++] = faces;
            }
            return result;
        }

        static bool SeeThrough(int[] blocks, int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= World || y >= Height || z >= World) return false;
            return Block.HasAlpha(blocks[y + x * Height + z * Height * World]);
        }

        static BoundingBox Box(VertexPositionColor[] vertices)
        {
            Vector3 min = vertices[0].Position, max = min;
            foreach (VertexPositionColor v in vertices) { min = Vector3.Min(min, v.Position); max = Vector3.Max(max, v.Position); }
            return new BoundingBox(min, max);
        }

        static int Cell(int x, int y, int z) { return y + (x + z * Size) * Height; }

        /// <summary>Covers the marked faces with as few rectangles as is cheap to find. A lava lake becomes one.</summary>
        void Cover(Vector3 origin)
        {
            foreach (int cell in _cells)
            {
                int y = cell % Height, x = cell / Height % Size, z = cell / Height / Size;
                for (int f = 0; f < 6; f++)
                {
                    int bit = 1 << f;
                    if ((_faces[cell] & bit) == 0) continue;

                    // The two directions in the plane of this face.
                    bool sideX = Dx[f] != 0, flat = Dy[f] != 0;
                    int ux = sideX ? 0 : 1, uz = sideX ? 1 : 0;
                    int vy = flat ? 0 : 1, vz = flat ? 1 : 0;
                    int w = 1, h = 1;
                    while (Open(x + ux * w, y, z + uz * w, bit, _power[cell])) w++;
                    while (RowOpen(x, y + vy * h, z + vz * h, ux, uz, w, bit, _power[cell])) h++;
                    for (int v = 0; v < h; v++)
                        for (int u = 0; u < w; u++)
                            _faces[Cell(x + ux * u, y + vy * v, z + uz * u + vz * v)] &= (byte)~bit;

                    Vector3 corner = origin + new Vector3(x + Math.Max(Dx[f], 0), y + Math.Max(Dy[f], 0), z + Math.Max(Dz[f], 0));
                    Vector3 du = new Vector3(ux, 0, uz) * w, dv = new Vector3(0, vy, vz) * h;
                    Color color = new Color(255, 255, 255, (int)_power[cell]);
                    VertexPositionColor a = new VertexPositionColor(corner, color);
                    VertexPositionColor b = new VertexPositionColor(corner + du, color);
                    VertexPositionColor c = new VertexPositionColor(corner + du + dv, color);
                    VertexPositionColor d = new VertexPositionColor(corner + dv, color);
                    _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
                    _vertices.Add(a); _vertices.Add(c); _vertices.Add(d);
                }
            }
        }

        bool Open(int x, int y, int z, int bit, byte power)
        {
            if (x >= Size || y >= Height || z >= Size) return false;
            int cell = Cell(x, y, z);
            return (_faces[cell] & bit) != 0 && _power[cell] == power;
        }

        bool RowOpen(int x, int y, int z, int ux, int uz, int w, int bit, byte power)
        {
            for (int u = 0; u < w; u++)
                if (!Open(x + ux * u, y, z + uz * u, bit, power)) return false;
            return true;
        }
    }
}

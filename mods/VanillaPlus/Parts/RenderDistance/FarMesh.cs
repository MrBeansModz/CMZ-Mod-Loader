using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace RenderDistance
{
    /// <summary>A corner of the far land, in 8 bytes.</summary>
    struct FarVertex : IVertexType
    {
        public Byte4 Place;         // in the region, and the side
        public Color Tint;

        public static readonly VertexDeclaration Declaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Byte4, VertexElementUsage.Position, 0),
            new VertexElement(4, VertexElementFormat.Color, VertexElementUsage.Color, 0));

        VertexDeclaration IVertexType.VertexDeclaration { get { return Declaration; } }

        public FarVertex(int x, int y, int z, int side, Color tint)
        {
            Place = new Byte4(x, y, z, side);
            Tint = tint;
        }
    }

    /// <summary>A corner of far water. The water effect of New Worlds reads it like a corner of its own.</summary>
    struct FarWaterVertex : IVertexType
    {
        public Vector4 Place;       // in the world, and how deep the water is there
        public Short2 Light;        // sun and torches

        public static readonly VertexDeclaration Declaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0),
            new VertexElement(16, VertexElementFormat.Short2, VertexElementUsage.TextureCoordinate, 0));

        VertexDeclaration IVertexType.VertexDeclaration { get { return Declaration; } }
    }

    /// <summary>Turns the heights of a region into blocks of 2 x 2 or, far away, 4 x 4.</summary>
    static class FarMesh
    {
        const int Up = 4;

        /// <param name="tiles">6 x 6 chunks. The outer ones only show how high the neighbors are.</param>
        public static RegionMesh Make(Tile[] tiles, bool coarse, Color[] colors, List<FarVertex> v, int worldX, int worldZ, float waterLevel)
        {
            const int chunks = FarLand.RegionChunks, across = chunks + 2;
            int step = coarse ? 2 : 1, cells = Tile.Cells / step, size = 2 * step, width = across * cells;
            byte[] height = new byte[width * width], top = new byte[width * width], side = new byte[width * width], ground = new byte[width * width];
            for (int i = 0; i < height.Length; i++)
            {
                int cx = i % width, cz = i / width;
                Tile t = tiles[cz / cells * across + cx / cells];
                // The neighbor may be drawn with other detail, so walls between chunks reach the lowest block of 4 x 4.
                int part = (cz % cells * step & ~1) * Tile.Cells + (cx % cells * step & ~1);
                ground[i] = Math.Min(Math.Min(t.Low[part], t.Low[part + 1]), Math.Min(t.Low[part + Tile.Cells], t.Low[part + Tile.Cells + 1]));
                for (int k = 0; k < step * step; k++)
                {
                    int at = (cz % cells * step + k / step) * Tile.Cells + cx % cells * step + k % step;
                    if (k > 0 && t.Height[at] <= height[i]) continue;
                    height[i] = t.Height[at];
                    top[i] = t.Top[at];
                    side[i] = t.Side[at];
                }
            }

            RegionMesh mesh = new RegionMesh { Coarse = coarse, Starts = new int[chunks * chunks + 1], Low = 255 };
            v.Clear();
            for (int chunk = 0; chunk < chunks * chunks; chunk++)
            {
                mesh.Starts[chunk] = v.Count;
                int firstX = (chunk % chunks + 1) * cells, firstZ = (chunk / chunks + 1) * cells;
                for (int c = 0; c < cells * cells; c++)
                {
                    int cx = firstX + c % cells, cz = firstZ + c / cells, i = cz * width + cx, h = height[i];
                    if (h == 0) continue;
                    int x = (cx - cells) * size, z = (cz - cells) * size, x2 = x + size, z2 = z + size;
                    Color tint = colors[top[i] & 63];
                    v.Add(new FarVertex(x, h, z, Up, tint));
                    v.Add(new FarVertex(x2, h, z, Up, tint));
                    v.Add(new FarVertex(x2, h, z2, Up, tint));
                    v.Add(new FarVertex(x, h, z2, Up, tint));
                    mesh.Low = Math.Min(mesh.Low, h);
                    mesh.High = Math.Max(mesh.High, h);
                    tint = colors[side[i] & 63];
                    for (int face = 0; face < 4; face++)            // +X, -Z, -X, +Z
                    {
                        int nx = cx + (face == 0 ? 1 : face == 2 ? -1 : 0), nz = cz + (face == 1 ? -1 : face == 3 ? 1 : 0), n = height[nz * width + nx];
                        bool edge = nx / cells != cx / cells || nz / cells != cz / cells;
                        int low = edge ? Math.Max(Math.Min(ground[nz * width + nx], h) - 1, 0) : n;
                        if (low >= h) continue;
                        // Nothing lower beside it: this wall only closes hair cracks, so it looks like the ground around it.
                        bool hidden = edge && ground[nz * width + nx] >= h;
                        int look = hidden ? Up : face;
                        Color paint = hidden ? colors[top[i] & 63] : tint;
                        mesh.Low = Math.Min(mesh.Low, low);
                        int ax = face == 0 || face == 1 ? x2 : x, az = face == 0 || face == 3 ? z2 : z;
                        int bx = face == 0 || face == 3 ? x2 : x, bz = face == 2 || face == 3 ? z2 : z;
                        v.Add(new FarVertex(ax, h, az, look, paint));
                        v.Add(new FarVertex(bx, h, bz, look, paint));
                        v.Add(new FarVertex(bx, low, bz, look, paint));
                        v.Add(new FarVertex(ax, low, az, look, paint));
                    }
                }
            }
            mesh.Starts[chunks * chunks] = v.Count;
            mesh.Corners = v.ToArray();
            AddWater(mesh, tiles, worldX, worldZ, waterLevel);
            return mesh;
        }

        /// <summary>
        /// The surface of the lakes, in squares of 8 x 8 blocks out in the open and of 2 x 2 at the shore. It lies over the lake
        /// floor, which is far land like any other.
        /// </summary>
        static void AddWater(RegionMesh mesh, Tile[] tiles, int worldX, int worldZ, float level)
        {
            const int chunks = FarLand.RegionChunks, across = chunks + 2, big = 4;
            List<FarWaterVertex> w = null;
            for (int chunk = 0; chunk < chunks * chunks; chunk++)
            {
                int tx = chunk % chunks + 1, tz = chunk / chunks + 1;
                byte[] depth = tiles[tz * across + tx].Depth;
                if (w != null) mesh.WaterStarts[chunk] = w.Count;
                if (depth == null) continue;
                if (w == null)
                {
                    w = new List<FarWaterVertex>(1024);
                    mesh.WaterStarts = new int[chunks * chunks + 1];
                }
                for (int square = 0; square < 4; square++)
                {
                    int x = square % 2 * big, z = square / 2 * big, wet = 0;
                    for (int k = 0; k < big * big; k++) if (depth[(z + k / big) * Tile.Cells + x + k % big] > 0) wet++;
                    if (wet == big * big) AddSquare(w, tiles, tx * Tile.Cells + x, tz * Tile.Cells + z, big, worldX, worldZ, level);
                    else if (wet > 0)
                        for (int k = 0; k < big * big; k++)
                            if (depth[(z + k / big) * Tile.Cells + x + k % big] > 0)
                                AddSquare(w, tiles, tx * Tile.Cells + x + k % big, tz * Tile.Cells + z + k / big, 1, worldX, worldZ, level);
                }
            }
            if (w == null) return;
            mesh.WaterStarts[chunks * chunks] = w.Count;
            mesh.Water = w.ToArray();
        }

        static void AddSquare(List<FarWaterVertex> w, Tile[] tiles, int x, int z, int size, int worldX, int worldZ, float level)
        {
            for (int k = 0; k < 4; k++)
            {
                int cx = x + (k == 1 || k == 2 ? size : 0), cz = z + (k >= 2 ? size : 0), sum = 0;
                for (int n = 0; n < 4; n++) sum += DepthAt(tiles, cx - n % 2, cz - n / 2);
                w.Add(new FarWaterVertex
                {
                    Place = new Vector4(worldX + (cx - Tile.Cells) * 2, level, worldZ + (cz - Tile.Cells) * 2, sum / 4f),
                    Light = new Short2(1, 0)
                });
            }
        }

        static int DepthAt(Tile[] tiles, int cx, int cz)
        {
            byte[] depth = tiles[cz / Tile.Cells * (FarLand.RegionChunks + 2) + cx / Tile.Cells].Depth;
            return depth == null ? 0 : depth[cz % Tile.Cells * Tile.Cells + cx % Tile.Cells];
        }

        /// <summary>
        /// The average color of every block picture, from the smallest copy that still keeps them apart. This also finds the
        /// pictures of other mods, because they are written into the same sheet.
        /// </summary>
        public static Color[] Average(Texture2D sheet)
        {
            if (sheet.Format != SurfaceFormat.Color) throw new NotSupportedException("The block pictures have an unexpected format: " + sheet.Format);
            int level = 0, width = sheet.Width;
            while (width > 8 && level + 1 < sheet.LevelCount) { width /= 2; level++; }
            Color[] px = new Color[width * width], result = new Color[64];
            sheet.GetData(level, null, px, 0, px.Length);
            int size = width / 8;
            for (int i = 0; i < 64; i++)
            {
                Vector3 sum = Vector3.Zero;
                for (int k = 0; k < size * size; k++) sum += px[(i / 8 * size + k / size) * width + i % 8 * size + k % size].ToVector3();
                result[i] = new Color(new Vector4(sum / (size * size), 1f));
            }
            return result;
        }
    }
}

using System;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace RealisticBlocks
{
    /// <summary>
    /// Gives a block picture a sculpted surface. The game's own picture supplies color and grain. A height map,
    /// drawn here, supplies stones, boards, bolts and cracks. The heights become two things: shading painted into
    /// the picture (hollows darker, edges lighter) and the normal map that the game lights the block with.
    /// Needs no graphics device. Heights and positions are in block widths, with y pointing down.
    /// </summary>
    public static class BlockArt
    {
        // Tile numbers are octal in the game: row, then column.
        const int Dirt = 0, GrassSide = 1, Grass = 2, Sand = 3, Lantern = 4, Rock = 5, GoldOre = 6, IronOre = 7, CopperOre = 8, CoalOre = 9,
            DiamondOre = 10, Lava = 11, Bedrock = 12, Snow = 13, Ice = 14, Log = 15, LogTop = 16, Leaves = 17, Wood = 18, BloodStone = 19,
            SpaceRock = 20, IronWall = 21, CopperWall = 22, GoldenWall = 23, DiamondWall = 24, Crate = 25, Slime = 26, TntSide = 27, TntTop = 28,
            C4Side = 29, C4Top = 30, ClearGlass = 31, StickWindow = 32, IronWindow = 33, StoneCrate = 34, DiamondCrate = 38, Last = 50;

        public const int TileCount = Last + 1;

        /// <summary>Clear glass has nothing to sculpt.</summary>
        public static bool Changes(int tile) { return tile != ClearGlass; }

        struct Spot
        {
            public float Height;
            public float Tint;          // brightness, 1 = as in the game's picture
            public Vector3 Paint;       // another color, mixed in by PaintAmount
            public float PaintAmount;
            public float Grain;         // how strongly the picture's own light and dark become height
        }

        public static void Sculpt(int tile, int size, Color[] picture, Color[] normals, Color[] metal, out Color[] newPicture, out Color[] newNormals, out byte[] relief)
        {
            int count = size * size;
            float[] light = new float[count], height = new float[count];
            Spot[] spots = new Spot[count];
            for (int i = 0; i < count; i++) light[i] = (picture[i].R * 0.3f + picture[i].G * 0.59f + picture[i].B * 0.11f) / 255f;
            float[] smooth = Blur(light, size, Math.Max(1, size / 16));
            float[] ore = IsOre(tile) ? Domes(metal, size) : null;

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    Spot s = Draw(tile, (x + 0.5f) / size, (y + 0.5f) / size, smooth[i], picture[i]);
                    if (ore != null && ore[i] > 0)
                    {
                        s.Height = s.Height * (1 - ore[i]) + 0.055f * ore[i];
                        s.Tint = 1.15f + 0.25f * ore[i];
                    }
                    spots[i] = s;
                    height[i] = s.Height + s.Grain * (light[i] - smooth[i]);
                }

            relief = Relief(tile, size, height);
            float gain = NormalGain(tile);
            float[] near = Blur(height, size, Math.Max(1, size / 64)), wide = Blur(height, size, Math.Max(1, size / 14));
            newPicture = new Color[count];
            newNormals = new Color[count];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    // Lower than the surroundings is darker, higher is lighter.
                    float shade = 1 + (height[i] - near[i]) * 8 + (height[i] - wide[i]) * 8;
                    shade = Clamp(shade, 0.45f, 1.22f) * spots[i].Tint;
                    Color c = picture[i];
                    float k = spots[i].PaintAmount;
                    Vector3 p = spots[i].Paint;
                    newPicture[i] = new Color(Byte((c.R + (p.X - c.R) * k) * shade), Byte((c.G + (p.Y - c.G) * k) * shade),
                        Byte((c.B + (p.Z - c.B) * k) * shade), c.A);

                    // Slopes add up; the normal map stores them as a direction. Right and down are positive.
                    float ox = (normals[i].R - 127.5f) / 127.5f, oy = (normals[i].G - 127.5f) / 127.5f;
                    float oz = (float)Math.Sqrt(Math.Max(0.1f, 1 - ox * ox - oy * oy));
                    int left = y * size + (x + size - 1) % size, right = y * size + (x + 1) % size;
                    int up = (y + size - 1) % size * size + x, down = (y + 1) % size * size + x;
                    float sx = ox / oz * gain - (height[right] - height[left]) * size * 0.38f;
                    float sy = oy / oz * gain - (height[down] - height[up]) * size * 0.38f;
                    float steep = (float)Math.Sqrt(sx * sx + sy * sy);
                    if (steep > 1.4f) { sx *= 1.4f / steep; sy *= 1.4f / steep; steep = 1.4f; }
                    float len = (float)Math.Sqrt(1 + steep * steep);
                    newNormals[i] = new Color(Byte(127.5f + 127.5f * sx / len), Byte(127.5f + 127.5f * sy / len), normals[i].B, normals[i].A);
                }
        }

        /// <summary>How deep the lowest spot of a relief is, in block widths.</summary>
        public const float ReliefDepth = 0.12f;

        /// <summary>The heights for the depth shader: 255 is the face of the block, 0 is ReliefDepth below it.</summary>
        static byte[] Relief(int tile, int size, float[] height)
        {
            byte[] relief = new byte[height.Length];
            float[] soft = Blur(height, size, Math.Max(1, size / 128));      // single rough dots would flicker
            float[] sorted = (float[])soft.Clone();
            Array.Sort(sorted);
            float top = sorted[(int)(sorted.Length * 0.97f)], strength = ReliefStrength(tile);
            for (int i = 0; i < relief.Length; i++) relief[i] = (byte)Byte(255 - 255 * Clamp((top - soft[i]) * strength / ReliefDepth, 0, 1));
            return relief;
        }

        static float ReliefStrength(int tile)
        {
            if (tile == Leaves || tile == ClearGlass || tile == StickWindow || tile == IronWindow) return 0;     // see-through
            if (tile == Rock || IsOre(tile) || tile == Bedrock || tile == BloodStone) return 1.7f;
            if (tile == Sand || tile == Snow || tile == Log) return 0.8f;
            return 1.4f;
        }

        static bool IsOre(int tile) { return tile >= GoldOre && tile <= DiamondOre; }

        static float NormalGain(int tile)
        {
            if (tile == SpaceRock) return 0.8f;
            if (tile <= Leaves) return 1;
            return tile == BloodStone || tile >= StickWindow ? 1.3f : 1.15f;
        }

        // ---- what each block looks like ----

        static Spot Draw(int tile, float u, float v, float light, Color c)
        {
            Spot s = new Spot();
            s.Tint = 1;
            s.Grain = 0.03f;
            float x = u - 0.5f, y = v - 0.5f, ax = Math.Abs(x), ay = Math.Abs(y), side = 0.5f - Math.Max(ax, ay);
            switch (tile)
            {
                case Dirt: Earth(u, v, ref s); break;
                case GrassSide:
                    // Turf hangs over the earth in tufts.
                    float edge = 0.40f + 0.13f * (Noise.Value(u * 11, 3, 11, 5) - 0.5f) + 0.13f * (Noise.Value(u * 29, 7, 29, 6) - 0.5f);
                    if (v < edge && c.G > c.R) { Turf(u, v, ref s); s.Height += 0.05f; }
                    else
                    {
                        Earth(u, v, ref s);
                        s.Tint *= 0.55f + 0.45f * Clamp((v - edge) / 0.12f, 0, 1);
                    }
                    break;
                case Grass: Turf(u, v, ref s); break;
                case Leaves: s.Grain = 0.08f; s.Height = 0.05f * Noise.Fractal(u * 6, v * 6, 6, 3, 2); break;
                case Sand:
                    s.Grain = 0.12f;
                    s.Height = 0.03f * Noise.Fractal(u * 5, v * 5, 5, 60, 3);
                    break;
                case Rock: case GoldOre: case IronOre: case CopperOre: case CoalOre: case DiamondOre: Slabs(u, v, 3, 0.05f, ref s); break;
                case Bedrock: s.Grain = 0.05f; Slabs(u, v, 3, 0.085f, ref s); s.Tint *= 0.85f; break;
                case Lava:
                    // Dark crust floats on the bright cracks.
                    s.Grain = -0.05f;
                    s.Height = 0.05f * (1 - Clamp(light * 6, 0, 1)) + 0.03f * Noise.Fractal(u * 8, v * 8, 8, 4, 4);
                    if (light < 0.12f) { s.Paint = new Vector3(64, 50, 46); s.PaintAmount = 0.55f * Noise.Fractal(u * 16, v * 16, 16, 8, 4); }
                    s.Tint = 1 + 1.6f * Clamp(light * 4, 0, 1);
                    break;
                case Snow: s.Grain = 0.05f; s.Height = 0.05f * Noise.Fractal(u * 4, v * 4, 4, 2, 4); break;
                case Ice: Cracks(u, v, ref s); break;
                case Log:
                    s.Grain = 0.09f;
                    s.Height = 0.04f * Ridge(u * 7 + 0.9f * Noise.Fractal(u * 4, v * 2, 4, 11, 3));
                    break;
                case LogTop:
                    s.Grain = 0.06f;
                    float r = (float)Math.Sqrt(x * x + y * y);
                    s.Height = r > 0.47f ? 0.035f : 0.012f * Ridge(r * 13 + 0.5f * Noise.Fractal(u * 3, v * 3, 3, 9, 3));
                    break;
                case Wood: Planks(u, v, ref s); break;
                case BloodStone:
                    Slabs(u, v, 5, 0.05f, ref s);
                    s.Tint = 1.35f;
                    s.Paint = new Vector3(150, 14, 22);
                    s.PaintAmount = 0.30f * Noise.Fractal(u * 6, v * 6, 6, 21, 4) + 0.15f * light;
                    break;
                case SpaceRock: Craters(u, v, ref s); break;
                case IronWall: case CopperWall: case GoldenWall: case DiamondWall: Plate(x, y, ref s); break;
                case Crate: Boards(u, v, ref s); break;
                case Slime: Bubbles(u, v, ref s); break;
                case TntSide: case C4Side:
                    if (v > 0.28f && v < 0.68f && ax < 0.42f) { s.Height = 0.055f; s.Grain = 0.02f; }     // the label
                    else if (ax < 0.42f) s.Height = 0.045f * Bulge((ax * 7.0f + 0.5f) % 1);
                    else s.Height = 0.06f;
                    break;
                case TntTop: case C4Top:
                    float dx = (u * 6.15f + 5.925f) % 1 - 0.5f, dy = (v * 6.15f + 5.925f) % 1 - 0.5f, d = (float)Math.Sqrt(dx * dx + dy * dy) * 2;
                    if (side > 0.02f && d < 0.86f) s.Height = 0.05f + 0.02f * (float)Math.Sqrt(1 - d * d);
                    s.Grain = 0.04f;
                    break;
                case Lantern:
                    // Four panes set into the frame.
float pane = Math.Min(Math.Min(Math.Min(ax, ay) - 0.045f, 0.41f - Math.Max(ax, ay)), (0.655f - ax - ay) * 0.7f);
                    s.Height = -0.05f * Smooth(0, 0.03f, pane);
                    s.Grain = 0.01f;
                    break;
                case IronWindow: s.Height = 0.05f * Bulge(Clamp(side / 0.14f, 0, 1)); break;
                case StickWindow: s.Grain = 0.08f; break;
                default:
                    s.Grain = tile >= StoneCrate && tile <= DiamondCrate + 1 ? 0.06f : 0.025f;
                    s.Height = 0.03f * Clamp(side / 0.02f, 0, 1);
                    break;
            }
            return s;
        }

        static void Earth(float u, float v, ref Spot s)
        {
            float wu = u + 0.05f * (Noise.Fractal(u * 6, v * 6, 6, 1, 3) - 0.5f), wv = v + 0.05f * (Noise.Fractal(u * 6, v * 6, 6, 4, 3) - 0.5f);
            float edge, middle, id;
            Noise.Cells(wu * 7, wv * 7, 7, 20, out edge, out middle, out id);
            float top = Smooth(0, 0.30f, edge);
            s.Height = 0.06f * top * (0.55f + 0.45f * id);
            s.Tint = (0.62f + 0.38f * top) * (0.88f + 0.34f * id);
            s.Grain = 0.045f;
            if (id > 0.90f)
            {
                s.Paint = new Vector3(100, 92, 82); s.PaintAmount = 0.55f * top;
                s.Height += 0.012f * top;
            }
        }

        static void Turf(float u, float v, ref Spot s)
        {
            float clump = Noise.Fractal(u * 7, v * 7, 7, 30, 3);
            s.Height = 0.09f * clump;
            s.Tint = 0.72f + 0.55f * clump;
            s.Grain = 0.06f;
        }

        /// <summary>Broken stone. The same everywhere, so that ore fits onto plain rock next to it.</summary>
        static void Slabs(float u, float v, int cells, float depth, ref Spot s)
        {
            float wu = u + 0.09f * (Noise.Fractal(u * 5, v * 5, 5, 41, 4) - 0.5f), wv = v + 0.09f * (Noise.Fractal(u * 5, v * 5, 5, 46, 4) - 0.5f);
            float edge, middle, id;
            Noise.Cells(wu * cells, wv * cells, cells, 40, out edge, out middle, out id);
            float top = Smooth(0, 0.16f, edge);
            float rough = Noise.Fractal(u * 16, v * 16, 16, 51, 4);
            s.Height = depth * top * (0.6f + 0.4f * id) + 0.020f * rough;
            s.Tint = (0.60f + 0.40f * top) * (0.90f + 0.26f * id);
            s.Grain = 0.035f;
        }

        static void Cracks(float u, float v, ref Spot s)
        {
            float edge, middle, id;
            Noise.Cells(u * 3 + 0.35f * Noise.Fractal(u * 3, v * 3, 3, 71, 4), v * 3 + 0.35f * Noise.Fractal(u * 3, v * 3, 3, 76, 4), 3, 70, out edge, out middle, out id);
            float crack = 1 - Smooth(0, 0.05f, edge);
            s.Height = 0.02f * id - 0.03f * crack;
            s.Paint = new Vector3(222, 240, 255);
            s.PaintAmount = 0.6f * crack;
            s.Tint = 0.92f + 0.16f * id + 0.6f * crack;
            s.Grain = 0.05f;
        }

        static void Planks(float u, float v, ref Spot s)
        {
            int board = (int)(u * 4);
            float across = u * 4 - board, along = (v + Noise.Hash(board, 0, 80)) % 1;     // each board ends at another height
            float gap = Math.Min(Math.Min(across, 1 - across) / 4, Math.Min(along, 1 - along));
            float top = Smooth(0.002f, 0.022f, gap);
            s.Height = 0.05f * top + 0.02f * Noise.Hash(board, 1, 81) * top;
            s.Tint = (0.45f + 0.55f * top) * (0.80f + 0.42f * Noise.Hash(board, 2, 83));
            s.Grain = 0.14f;
            float nx = Math.Min(Math.Abs(across - 0.22f), Math.Abs(across - 0.78f)) / 4, ny = Math.Abs(gap == 0 ? 1 : Math.Min(along, 1 - along) - 0.05f);
            Nail((float)Math.Sqrt(nx * nx + ny * ny), 0.013f, ref s);
        }

        /// <summary>Boards from the game's crate picture: one across the top and the bottom, a slanted one, uprights behind.</summary>
        static void Boards(float u, float v, ref Spot s)
        {
            s.Grain = 0.10f;
            float slant = Math.Abs(u - 0.09f - (0.83f - v) * 1.22f) * 0.63f;
            if (v < 0.145f || v > 0.86f)
            {
                float gap = v < 0.145f ? Math.Min(v, 0.145f - v) : Math.Min(1 - v, v - 0.86f);
                s.Height = 0.075f * Smooth(0, 0.012f, gap);
                float nx = Math.Min(Math.Abs(u - 0.06f), Math.Abs(u - 0.94f)), ny = v < 0.5f ? v - 0.072f : v - 0.93f;
                Nail((float)Math.Sqrt(nx * nx + ny * ny), 0.016f, ref s);
            }
            else if (slant < 0.05f && u > 0.07f && u < 0.93f) s.Height = 0.055f * Smooth(0, 0.012f, 0.05f - slant);
            else s.Tint = 0.88f;
        }

        static void Nail(float distance, float radius, ref Spot s)
        {
            if (distance > radius) return;
            float dome = (float)Math.Sqrt(1 - distance * distance / (radius * radius));
            s.Height += 0.02f * dome;
            s.Paint = new Vector3(96, 92, 90);
            s.PaintAmount = 0.85f;
            s.Tint = 0.6f + 0.7f * dome;
        }

        /// <summary>A frame with six bolts around a plate, as in the game's wall pictures.</summary>
        static void Plate(float x, float y, ref Spot s)
        {
            float ax = Math.Abs(x), ay = Math.Abs(y), m = Math.Max(ax, ay), side = 0.5f - m;
            float inner = Math.Max(ax, Math.Abs(y + 0.01f)) - 0.34f;        // below 0 on the plate
            s.Grain = 0.05f;
            s.Height = inner < 0 ? 0.045f * Smooth(0.004f, 0.03f, -inner) : 0.05f * Smooth(0.004f, 0.022f, inner) * Smooth(0, 0.015f, side);
            if (Math.Abs(inner) < 0.012f) s.Tint = 0.6f;
            float bx = ax - 0.42f, by = Math.Min(Math.Abs(ay - 0.42f), Math.Abs(y + 0.01f)), d = (float)Math.Sqrt(bx * bx + by * by);
            if (d < 0.042f)
            {
                float dome = (float)Math.Sqrt(1 - d * d / 0.001764f);
                s.Height += 0.045f * dome;
                s.Tint = 0.85f + 0.45f * dome;
            }
            else if (d < 0.055f) s.Tint *= 0.6f;
        }

        static void Craters(float u, float v, ref Spot s)
        {
            s.Tint = 1.2f;
            s.Grain = 0.06f;
            s.Height = 0.03f * Noise.Fractal(u * 12, v * 12, 12, 91, 4);
            for (int size = 3; size <= 7; size += 4)
            {
                float edge, middle, id;
                Noise.Cells(u * size, v * size, size, 90 + size, out edge, out middle, out id);
                float radius = 0.22f + 0.14f * id, d = middle / radius;
                if (d > 1.35f) continue;
                float bowl = d < 1 ? (d * d - 0.75f) : 0.25f * (1 - Smooth(1, 1.35f, d));
                s.Height += bowl * 0.13f / size;
                if (d < 1) s.Tint *= 0.72f + 0.28f * d;
            }
        }

        static void Bubbles(float u, float v, ref Spot s)
        {
            float edge, middle, id;
            Noise.Cells(u * 5, v * 5, 5, 95, out edge, out middle, out id);
            float dome = Clamp(1 - middle * middle / 0.36f, 0, 1);
            s.Height = 0.045f * (float)Math.Sqrt(dome) * (0.3f + 0.7f * id);
            s.Tint = 0.82f + 0.35f * dome;
            s.Paint = new Vector3(150, 255, 130);
            s.PaintAmount = 0.35f * dome * dome;
        }

        // ---- tools ----

        /// <summary>How far each spot is inside a nugget of ore, 0 to 1. The game's metal map says where the nuggets are.</summary>
        static float[] Domes(Color[] metal, int size)
        {
            float[] inside = new float[metal.Length];
            for (int i = 0; i < inside.Length; i++) inside[i] = metal[i].R > 40 ? 1 : 0;
            float[] soft = Blur(inside, size, Math.Max(1, size / 50));
            for (int i = 0; i < inside.Length; i++) inside[i] = inside[i] * (float)Math.Sqrt(Clamp((soft[i] - 0.35f) / 0.65f, 0, 1));
            return Blur(inside, size, Math.Max(1, size / 256));
        }

        static float Ridge(float t) { t -= (float)Math.Floor(t); return 1 - Math.Abs(2 * t - 1); }

        /// <summary>The top of a tube seen from 0 to 1 across it.</summary>
        static float Bulge(float t) { t = 2 * t - 1; return (float)Math.Sqrt(Math.Max(0, 1 - t * t)); }

        static float Clamp(float t, float low, float high) { return t < low ? low : t > high ? high : t; }

        static float Smooth(float from, float to, float t) { t = Clamp((t - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }

        static int Byte(float t) { return t < 0 ? 0 : t > 255 ? 255 : (int)(t + 0.5f); }

        /// <summary>The average around each spot. The far edge counts as next to the near one, because blocks repeat.</summary>
        static float[] Blur(float[] from, int size, int radius)
        {
            float[] across = new float[from.Length], result = new float[from.Length];
            for (int line = 0; line < size; line++) BlurLine(from, across, line * size, 1, size, radius);
            for (int line = 0; line < size; line++) BlurLine(across, result, line, size, size, radius);
            return result;
        }

        static void BlurLine(float[] from, float[] to, int start, int step, int size, int radius)
        {
            float sum = 0;
            for (int k = -radius; k <= radius; k++) sum += from[start + (k + size) % size * step];
            for (int k = 0; k < size; k++)
            {
                to[start + k * step] = sum / (2 * radius + 1);
                sum += from[start + (k + radius + 1) % size * step] - from[start + (k - radius + size) % size * step];
            }
        }

        public static Color[] Halve(Color[] px, int size)
        {
            int half = size / 2;
            Color[] o = new Color[half * half];
            for (int y = 0; y < half; y++)
                for (int x = 0; x < half; x++)
                {
                    int i = 2 * y * size + 2 * x;
                    Color a = px[i], b = px[i + 1], c = px[i + size], d = px[i + size + 1];
                    o[y * half + x] = new Color((a.R + b.R + c.R + d.R + 2) / 4, (a.G + b.G + c.G + d.G + 2) / 4, (a.B + b.B + c.B + d.B + 2) / 4, (a.A + b.A + c.A + d.A + 2) / 4);
                }
            return o;
        }
    }
}

using System;
using System.Threading.Tasks;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace BiomeSkies
{
    /// <summary>
    /// The random pattern that clouds, stardust and moon marks are cut from: a cube that repeats on every side.
    /// Red is puffy cloud shapes, green is fine billows, blue is soft waves, alpha is other soft waves.
    /// </summary>
    static class CloudNoise
    {
        public const int Size = 128;

        public static Color[] Make()
        {
            Color[] cube = new Color[Size * Size * Size];
            float[][] dots = { Dots(4, 1), Dots(8, 2), Dots(16, 3), Dots(12, 4), Dots(24, 5), Dots(40, 6) };
            Parallel.For(0, Size, delegate(int z)
            {
                int i = z * Size * Size;
                float w = (z + 0.5f) / Size;
                for (int y = 0; y < Size; y++)
                {
                    float v = (y + 0.5f) / Size;
                    for (int x = 0; x < Size; x++)
                    {
                        float u = (x + 0.5f) / Size;
                        float waves = Waves(u, v, w, 4, 11, 5);
                        float puffs = Billow(dots[0], 4, u, v, w) * 0.6f + Billow(dots[1], 8, u, v, w) * 0.28f + Billow(dots[2], 16, u, v, w) * 0.12f;
                        float shape = MathHelper.Clamp((waves - 0.5f) * 1.5f + 0.42f + (puffs - 0.45f) * 0.85f, 0, 1);
                        float fine = Billow(dots[3], 12, u, v, w) * 0.55f + Billow(dots[4], 24, u, v, w) * 0.3f + Billow(dots[5], 40, u, v, w) * 0.15f;
                        float soft = MathHelper.Clamp((Waves(u, v, w, 3, 71, 6) - 0.5f) * 1.6f + 0.5f, 0, 1);
                        float other = MathHelper.Clamp((Waves(u, v, w, 5, 131, 4) - 0.5f) * 1.6f + 0.5f, 0, 1);
                        cube[i++] = new Color(shape, fine, soft, other);
                    }
                }
            });
            return cube;
        }

        /// <summary>The same cube at half the size, for looking at it from far away.</summary>
        public static Color[] Half(Color[] from, int size)
        {
            int half = size / 2;
            Color[] to = new Color[half * half * half];
            for (int z = 0, i = 0; z < half; z++)
                for (int y = 0; y < half; y++)
                    for (int x = 0; x < half; x++, i++)
                    {
                        int r = 4, g = 4, b = 4, a = 4;
                        for (int k = 0; k < 8; k++)
                        {
                            Color c = from[((2 * z + (k >> 2)) * size + 2 * y + (k >> 1 & 1)) * size + 2 * x + (k & 1)];
                            r += c.R; g += c.G; b += c.B; a += c.A;
                        }
                        to[i] = new Color(r >> 3, g >> 3, b >> 3, a >> 3);
                    }
            return to;
        }

        /// <summary>One random point in every cell of a grid.</summary>
        static float[] Dots(int cells, int seed)
        {
            float[] d = new float[cells * cells * cells * 3];
            for (int i = 0; i < d.Length; i++) d[i] = Noise.Hash(i, seed, 977);
            return d;
        }

        /// <summary>Round bumps around the random points: 1 at a point, 0 far from all of them.</summary>
        static float Billow(float[] dots, int cells, float u, float v, float w)
        {
            u *= cells; v *= cells; w *= cells;
            int x = (int)u, y = (int)v, z = (int)w;
            float best = 9;
            for (int k = z - 1; k <= z + 1; k++)
                for (int j = y - 1; j <= y + 1; j++)
                    for (int i = x - 1; i <= x + 1; i++)
                    {
                        int n = (((k + cells) % cells * cells + (j + cells) % cells) * cells + (i + cells) % cells) * 3;
                        float dx = i + dots[n] - u, dy = j + dots[n + 1] - v, dz = k + dots[n + 2] - w;
                        float d = dx * dx + dy * dy + dz * dz;
                        if (d < best) best = d;
                    }
            return Math.Max(0, 1 - (float)Math.Sqrt(best));
        }

        static float Waves(float u, float v, float w, int cells, int seed, int layers)
        {
            float sum = 0, all = 0, weight = 1;
            for (int i = 0; i < layers; i++)
            {
                sum += weight * Slopes(u * cells, v * cells, w * cells, cells, seed + i);
                all += weight;
                weight *= 0.52f; cells *= 2;
            }
            return 0.5f + sum / all;
        }

        /// <summary>Gradient noise, about -0.5 to 0.5.</summary>
        static float Slopes(float x, float y, float z, int cells, int seed)
        {
            int i = (int)x, j = (int)y, k = (int)z;
            float a = x - i, b = y - j, c = z - k, sum = 0;
            for (int n = 0; n < 8; n++)
            {
                int di = n & 1, dj = n >> 1 & 1, dk = n >> 2;
                float px = a - di, py = b - dj, pz = c - dk;
                float weight = Ease(1 - Math.Abs(px)) * Ease(1 - Math.Abs(py)) * Ease(1 - Math.Abs(pz));
                int h = (int)(Noise.Hash((i + di) % cells + (j + dj) % cells * 512, (k + dk) % cells, seed) * 11.999f);
                float p = h < 8 ? px : py, q = h < 4 ? py : pz;
                sum += weight * ((h & 1) == 0 ? p : -p) + weight * ((h & 2) == 0 ? q : -q);
            }
            return sum * 0.6f;
        }

        static float Ease(float t) { return t * t * t * (t * (t * 6 - 15) + 10); }
    }
}

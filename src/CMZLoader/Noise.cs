using System;

namespace CMZLoader
{
    /// <summary>
    /// Repeatable noise for textures drawn in code. Every pattern repeats after <c>period</c> units in both
    /// directions, so a texture that spans a whole number of periods has no seams.
    /// </summary>
    public static class Noise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int n = x * 374761393 ^ y * 668265263 ^ seed * 2147483556;
                n = (n ^ (int)((uint)n >> 13)) * 1274126177;
                return (uint)(n ^ (int)((uint)n >> 16)) / 4294967296f;
            }
        }

        static int Wrap(int i, int period) { i %= period; return i < 0 ? i + period : i; }

        /// <summary>Smooth noise, 0 to 1.</summary>
        public static float Value(float x, float y, int period, int seed)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            float u = x - i, v = y - j;
            u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            int i0 = Wrap(i, period), i1 = Wrap(i + 1, period), j0 = Wrap(j, period), j1 = Wrap(j + 1, period);
            float a = Hash(i0, j0, seed), b = Hash(i1, j0, seed), c = Hash(i0, j1, seed), d = Hash(i1, j1, seed);
            a += (b - a) * u; c += (d - c) * u;
            return a + (c - a) * v;
        }

        /// <summary>Several layers of Value, each twice as fine, 0 to 1.</summary>
        public static float Fractal(float x, float y, int period, int seed, int layers)
        {
            float sum = 0, all = 0, weight = 0.5f;
            for (int i = 0; i < layers; i++)
            {
                sum += weight * Value(x, y, period, seed + i);
                all += weight;
                weight *= 0.5f; x *= 2; y *= 2; period *= 2;
            }
            return sum / all;
        }

        /// <summary>Random cells, like stones in a wall. Edge is 0 on the border between two cells, Middle is the
        /// distance to the middle of the cell, and Id is a random number from 0 to 1 for the whole cell.</summary>
        public static void Cells(float x, float y, int period, int seed, out float edge, out float middle, out float id)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            float first = 9, second = 9;
            id = 0;
            for (int m = -1; m <= 1; m++)
                for (int n = -1; n <= 1; n++)
                {
                    int cx = Wrap(i + m, period), cy = Wrap(j + n, period);
                    float dx = i + m + 0.15f + 0.7f * Hash(cx, cy, seed) - x, dy = j + n + 0.15f + 0.7f * Hash(cx, cy, seed + 9) - y;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d < first) { second = first; first = d; id = Hash(cx, cy, seed + 17); }
                    else if (d < second) second = d;
                }
            edge = second - first;
            middle = first;
        }
    }
}

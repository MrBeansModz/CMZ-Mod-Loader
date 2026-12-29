using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Packs pictures into DXT5, which the graphics card reads directly: a quarter of the memory. Each 4 x 4 spots keep two colors
    /// and two alphas, and each spot tells how far it is between them. Works on colors that are already multiplied by alpha.</summary>
    static class Dxt
    {
        /// <summary>The bytes of one square picture. Also the smallest copies take one whole block.</summary>
        internal static int BytesOf(int size) { int blocks = (size + 3) / 4; return blocks * blocks * 16; }

        internal static byte[] Pack(Color[] px, int size)
        {
            byte[] to = new byte[BytesOf(size)];
            Block block = new Block();
            for (int y = 0, at = 0; y < size; y += 4)
                for (int x = 0; x < size; x += 4, at += 16)
                {
                    for (int i = 0; i < 16; i++) block.Px[i] = px[Math.Min(size - 1, y + i / 4) * size + Math.Min(size - 1, x + i % 4)];
                    if (block.Empty()) { to[at + 1] = 255; continue; }     // all spots take the first alpha, which is 0
                    block.Alpha(to, at);
                    block.Colors(to, at + 8);
                }
            return to;
        }

        /// <summary>One block and room to work on it.</summary>
        sealed class Block
        {
            internal readonly Color[] Px = new Color[16];
            readonly Vector3[] _v = new Vector3[16];
            readonly int[] _pick = new int[16], _best = new int[16];
            readonly int[] _steps = new int[8];
            readonly Vector3[] _four = new Vector3[4];

            internal bool Empty()
            {
                for (int i = 0; i < 16; i++) if (Px[i].PackedValue != 0) return false;
                return true;
            }

            internal void Alpha(byte[] to, int at)
            {
                int low = 255, high = 0, innerLow = 255, innerHigh = 0;
                foreach (Color c in Px)
                {
                    low = Math.Min(low, c.A); high = Math.Max(high, c.A);
                    if (c.A > 0 && c.A < 255) { innerLow = Math.Min(innerLow, c.A); innerHigh = Math.Max(innerHigh, c.A); }
                }
                // First eight steps between the ends, then six steps between what is left without 0 and 255, which are always there then.
                int a = high, b = low, error = FitAlpha(a, b, _best);
                if (error > 0 && innerLow <= innerHigh)
                {
                    int other = FitAlpha(innerLow, innerHigh, _pick);
                    if (other < error) { a = innerLow; b = innerHigh; _pick.CopyTo(_best, 0); }
                }
                to[at] = (byte)a; to[at + 1] = (byte)b;
                ulong bits = 0;
                for (int i = 0; i < 16; i++) bits |= (ulong)_best[i] << 3 * i;
                for (int i = 0; i < 6; i++) to[at + 2 + i] = (byte)(bits >> 8 * i);
            }

            int FitAlpha(int a, int b, int[] pick)
            {
                AlphaSteps(a, b, _steps);
                int sum = 0;
                for (int i = 0; i < 16; i++)
                {
                    int best = int.MaxValue;
                    for (int k = 0; k < 8; k++)
                    {
                        int d = Px[i].A - _steps[k];
                        if (d * d < best) { best = d * d; pick[i] = k; }
                    }
                    sum += best;
                }
                return sum;
            }

            internal void Colors(byte[] to, int at)
            {
                Vector3 middle = Vector3.Zero, low = new Vector3(255), high = Vector3.Zero;
                for (int i = 0; i < 16; i++)
                {
                    _v[i] = new Vector3(Px[i].R, Px[i].G, Px[i].B);
                    middle += _v[i]; low = Vector3.Min(low, _v[i]); high = Vector3.Max(high, _v[i]);
                }
                middle /= 16;
                // The line through the colors along which they differ most.
                float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
                foreach (Vector3 v in _v)
                {
                    Vector3 d = v - middle;
                    xx += d.X * d.X; xy += d.X * d.Y; xz += d.X * d.Z; yy += d.Y * d.Y; yz += d.Y * d.Z; zz += d.Z * d.Z;
                }
                Vector3 line = high - low;
                if (xy < 0 && yy >= xx) line.X = -line.X; else if (xy < 0) line.Y = -line.Y;
                if (yy >= xx ? yz < 0 : xz < 0) line.Z = -line.Z;
                for (int k = 0; k < 6; k++)
                {
                    line = new Vector3(xx * line.X + xy * line.Y + xz * line.Z, xy * line.X + yy * line.Y + yz * line.Z, xz * line.X + yz * line.Y + zz * line.Z);
                    float most = Math.Max(Math.Abs(line.X), Math.Max(Math.Abs(line.Y), Math.Abs(line.Z)));
                    if (most < 1e-6f) break;
                    line /= most;
                }
                float from = 0, till = 0;
                if (line.LengthSquared() > 1e-6f)
                {
                    line.Normalize();
                    foreach (Vector3 v in _v) { float t = Vector3.Dot(v - middle, line); from = Math.Min(from, t); till = Math.Max(till, t); }
                }
                int a = To565(middle + line * till), b = To565(middle + line * from), bestA = a, bestB = b;
                float error = Fit(a, b, _best);
                // Then, with what each spot has picked, the two ends that fit best, a few times.
                for (int k = 0; k < 4 && error > 0; k++)
                {
                    if (!Ends(_best, out a, out b)) break;
                    float now = Fit(a, b, _pick);
                    if (now >= error) break;
                    error = now; bestA = a; bestB = b; _pick.CopyTo(_best, 0);
                }
                // And one step up or down in each color of each end, because rounding to so few steps can miss the best one.
                for (int round = 0; round < 2 && error > 0; round++)
                {
                    bool better = false;
                    for (int k = 0; k < 12; k++)
                    {
                        a = bestA; b = bestB;
                        int step = k % 2 == 0 ? 1 : -1, part = k / 2 % 3;
                        if (k < 6 ? !Move(ref a, part, step) : !Move(ref b, part, step)) continue;
                        float now = Fit(a, b, _pick);
                        if (now >= error) continue;
                        error = now; bestA = a; bestB = b; _pick.CopyTo(_best, 0); better = true;
                    }
                    if (!better) break;
                }
                // Older cards read a block whose first color is not the larger one differently.
                bool swap = bestA < bestB;
                if (swap) { int t = bestA; bestA = bestB; bestB = t; }
                to[at] = (byte)bestA; to[at + 1] = (byte)(bestA >> 8); to[at + 2] = (byte)bestB; to[at + 3] = (byte)(bestB >> 8);
                uint bits = 0;
                for (int i = 0; i < 16; i++) bits |= (uint)(bestA == bestB ? 0 : swap ? _best[i] ^ 1 : _best[i]) << 2 * i;
                for (int i = 0; i < 4; i++) to[at + 4 + i] = (byte)(bits >> 8 * i);
            }

            float Fit(int a, int b, int[] pick)
            {
                // The four colors lie on a line, so the nearest one is found by how far along it a color is.
                Four(a, b, _four);
                Vector3 start = _four[0], way = _four[1] - start;
                float length = way.X * way.X + way.Y * way.Y + way.Z * way.Z, scale = length > 0 ? 3 / length : 0, sum = 0;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 v = _v[i];
                    float t = ((v.X - start.X) * way.X + (v.Y - start.Y) * way.Y + (v.Z - start.Z) * way.Z) * scale;
                    int k = t < 0.5f ? 0 : t < 1.5f ? 2 : t < 2.5f ? 3 : 1;
                    pick[i] = k;
                    float x = v.X - _four[k].X, y = v.Y - _four[k].Y, z = v.Z - _four[k].Z;
                    sum += x * x + y * y + z * z;
                }
                return sum;
            }

            /// <summary>Least squares.</summary>
            bool Ends(int[] pick, out int a, out int b)
            {
                float aa = 0, ab = 0, bb = 0;
                Vector3 va = Vector3.Zero, vb = Vector3.Zero;
                for (int i = 0; i < 16; i++)
                {
                    float s = pick[i] == 0 ? 1 : pick[i] == 1 ? 0 : pick[i] == 2 ? 2 / 3f : 1 / 3f, t = 1 - s;
                    aa += s * s; ab += s * t; bb += t * t;
                    va += _v[i] * s; vb += _v[i] * t;
                }
                float det = aa * bb - ab * ab;
                a = b = 0;
                if (Math.Abs(det) < 1e-4f) return false;
                a = To565((va * bb - vb * ab) / det);
                b = To565((vb * aa - va * ab) / det);
                return true;
            }

            static bool Move(ref int c, int part, int step)
            {
                int shift = part == 0 ? 11 : part == 1 ? 5 : 0, most = part == 1 ? 63 : 31, v = (c >> shift & most) + step;
                if (v < 0 || v > most) return false;
                c = c & ~(most << shift) | v << shift;
                return true;
            }

            static int To565(Vector3 c)
            {
                return Part(c.X, 31) << 11 | Part(c.Y, 63) << 5 | Part(c.Z, 31);
            }

            static int Part(float v, int most) { return Math.Max(0, Math.Min(most, (int)(v * most / 255 + 0.5f))); }
        }

        static void AlphaSteps(int a, int b, int[] to)
        {
            to[0] = a; to[1] = b;
            if (a > b) for (int k = 1; k < 7; k++) to[k + 1] = ((7 - k) * a + k * b + 3) / 7;
            else
            {
                for (int k = 1; k < 5; k++) to[k + 1] = ((5 - k) * a + k * b + 2) / 5;
                to[6] = 0; to[7] = 255;
            }
        }

        static Vector3 From565(int c)
        {
            int r = c >> 11 & 31, g = c >> 5 & 63, b = c & 31;
            return new Vector3(r << 3 | r >> 2, g << 2 | g >> 4, b << 3 | b >> 2);
        }

        static void Four(int a, int b, Vector3[] to)
        {
            to[0] = From565(a); to[1] = From565(b);
            to[2] = (to[0] * 2 + to[1]) / 3; to[3] = (to[0] + to[1] * 2) / 3;
        }

        /// <summary>What the graphics card makes of it. Only for a card that takes no DXT5, and for tests.</summary>
        internal static Color[] Unpack(byte[] from, int size)
        {
            Color[] px = new Color[size * size];
            int[] steps = new int[8];
            Vector3[] four = new Vector3[4];
            for (int y = 0, at = 0; y < size; y += 4)
                for (int x = 0; x < size; x += 4, at += 16)
                {
                    AlphaSteps(from[at], from[at + 1], steps);
                    Four(BitConverter.ToUInt16(from, at + 8), BitConverter.ToUInt16(from, at + 10), four);
                    ulong alphas = BitConverter.ToUInt64(from, at) >> 16;
                    uint colors = BitConverter.ToUInt32(from, at + 12);
                    for (int i = 0; i < 16; i++)
                    {
                        if (x + i % 4 >= size || y + i / 4 >= size) continue;
                        Vector3 c = four[colors >> 2 * i & 3];
                        px[(y + i / 4) * size + x + i % 4] = new Color((int)(c.X + 0.5f), (int)(c.Y + 0.5f), (int)(c.Z + 0.5f), steps[(int)(alphas >> 3 * i & 7)]);
                    }
                }
            return px;
        }
    }
}

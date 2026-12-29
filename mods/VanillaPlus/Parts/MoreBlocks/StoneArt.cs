using System;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;

namespace MoreBlocks
{
    /// <summary>
    /// Paints the 14 pictures from scratch: colour, slopes and depth. Everything repeats without a seam. A picture is worked out at
    /// twice its size and then halved, which takes the jagged edges away.
    /// </summary>
    static class StoneArt
    {
        public const int Size = 256;
        const int N = Size * 2, Count = N * N;
        const float Depth = 0.12f;      // what Realistic Blocks calls the deepest spot, in block widths

        public class Picture
        {
            public Color[] Color, Normals;
            public byte[] Heights;
        }

        /// <summary>One picture for every look; 0 stays empty.</summary>
        public static Picture[] MakeAll()
        {
            Picture[] all = new Picture[Marks.LookCount];
            Parallel.For(1, all.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, delegate(int look) { all[look] = new Canvas().Finish(look); });
            return all;
        }

        // ---- noise ----

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint n = (uint)x * 374761393u ^ (uint)y * 668265263u ^ (uint)seed * 2654435761u;
                n = (n ^ n >> 13) * 1274126177u;
                n = (n ^ n >> 16) * 2246822519u;
                return ((n ^ n >> 15) & 0xffffff) / 16777216f;
            }
        }

        static float U(int i) { return (i % N + 0.5f) / N; }
        static float V(int i) { return (i / N + 0.5f) / N; }
        static int Floor(float x) { return (int)Math.Floor(x); }
        static int Wrap(int a, int n) { a %= n; return a < 0 ? a + n : a; }
        static float Frac(float x) { return x - (float)Math.Floor(x); }
        static float Clamp(float x, float a, float b) { return x < a ? a : x > b ? b : x; }
        static float Smooth(float a, float b, float t) { t = Clamp((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        static float Mix(float a, float b, float t) { return a + (b - a) * t; }
        static float Root(float x) { return (float)Math.Sqrt(x); }

        static void AddValue(float[] to, float weight, int across, int down, int seed, float[] du, float[] dv)
        {
            float[] h = new float[across * down];
            for (int y = 0; y < down; y++) for (int x = 0; x < across; x++) h[y * across + x] = Hash(x, y, seed);
            for (int n = 0; n < Count; n++)
            {
                float x = (U(n) + (du == null ? 0 : du[n])) * across, y = (V(n) + (dv == null ? 0 : dv[n])) * down;
                int i = Floor(x), j = Floor(y);
                float u = x - i, v = y - j;
                u = u * u * (3 - 2 * u);
                v = v * v * (3 - 2 * v);
                int i0 = Wrap(i, across), i1 = Wrap(i + 1, across), j0 = Wrap(j, down) * across, j1 = Wrap(j + 1, down) * across;
                to[n] += weight * Mix(Mix(h[j0 + i0], h[j0 + i1], u), Mix(h[j1 + i0], h[j1 + i1], u), v);
            }
        }

        /// <summary>Cloudy noise from 0 to 1.</summary>
        static float[] Cloud(int across, int seed, int octaves = 5, int down = 0)
        {
            if (down == 0) down = across;
            float[] o = new float[Count];
            float total = 1 - (float)Math.Pow(0.5, octaves), w = 0.5f;
            for (int i = 0; i < octaves; i++, w *= 0.5f, across *= 2, down *= 2) AddValue(o, w / total, across, down, seed + i, null, null);
            return o;
        }

        class CellMap
        {
            public float[] Edge = new float[Count], Middle = new float[Count], Id = new float[Count];     // to the edge, to the middle, own number
        }

        static CellMap Cells(int across, int seed, float[] du, float[] dv, int down = 0, float jitter = 0.8f)
        {
            if (down == 0) down = across;
            float[] px = new float[across * down], py = new float[across * down], id = new float[across * down];
            for (int y = 0; y < down; y++)
                for (int x = 0; x < across; x++)
                {
                    int i = y * across + x;
                    px[i] = 0.5f + jitter * (Hash(x, y, seed) - 0.5f);
                    py[i] = 0.5f + jitter * (Hash(x, y, seed + 9) - 0.5f);
                    id[i] = Hash(x, y, seed + 17);
                }
            CellMap map = new CellMap();
            for (int n = 0; n < Count; n++)
            {
                float x = (U(n) + (du == null ? 0 : du[n])) * across, y = (V(n) + (dv == null ? 0 : dv[n])) * down, first = 99, second = 99, own = 0;
                int i = Floor(x), k = Floor(y);
                for (int b = -2; b <= 2; b++)
                    for (int a = -2; a <= 2; a++)
                    {
                        int c = Wrap(k + b, down) * across + Wrap(i + a, across);
                        float ox = i + a + px[c] - x, oy = k + b + py[c] - y, d = ox * ox + oy * oy;
                        if (d < first) { second = first; first = d; own = id[c]; }
                        else if (d < second) second = d;
                    }
                map.Middle[n] = Root(first);
                map.Edge[n] = Root(second) - map.Middle[n];
                map.Id[n] = own;
            }
            return map;
        }

        static float[] Blur(float[] h, float radius)
        {
            int r = (int)Math.Ceiling(radius * 3);
            float[] k = new float[2 * r + 1], t = new float[Count], o = new float[Count];
            float sum = 0;
            for (int i = -r; i <= r; i++) sum += k[i + r] = (float)Math.Exp(-0.5 * i * i / (radius * radius));
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float s = 0;
                    for (int i = -r; i <= r; i++) s += k[i + r] * h[y * N + (x + i + N & N - 1)];
                    t[y * N + x] = s / sum;
                }
            for (int y = 0; y < N; y++)
                for (int i = -r; i <= r; i++)
                {
                    int from = (y + i + N & N - 1) * N;
                    float w = k[i + r] / sum;
                    for (int x = 0; x < N; x++) o[y * N + x] += w * t[from + x];
                }
            return o;
        }

        // ---- the pictures ----

        class Canvas
        {
            readonly float[] _r = new float[Count], _g = new float[Count], _b = new float[Count], _h = new float[Count];
            float[] _face;      // 0 in a joint, 1 on a stone
            float[] _joint;
            float[] _du, _dv;

            void Set(int n, float r, float g, float b, float light) { _r[n] = r * light; _g[n] = g * light; _b[n] = b * light; }
            void Toward(int n, float r, float g, float b, float amount) { _r[n] = Mix(_r[n], r, amount); _g[n] = Mix(_g[n], g, amount); _b[n] = Mix(_b[n], b, amount); }
            void Dim(int n, float light) { _r[n] *= light; _g[n] *= light; _b[n] *= light; }

            void Warp(int seed, int size, float amount)
            {
                _du = Cloud(size, seed);
                _dv = Cloud(size, seed + 30);
                for (int n = 0; n < Count; n++) { _du[n] = amount * (_du[n] - 0.5f); _dv[n] = amount * (_dv[n] - 0.5f); }
            }

            public Picture Finish(int look)
            {
                switch (look)
                {
                    case Marks.Andesite: Grainy(1, 11, 60, new float[] { 150, 152, 152, 122, 125, 126, 96, 99, 102, 178, 178, 174 }, new float[] { 4, 6, 2.2f, 1 }, 3, 0.25f, 0.35f); break;
                    case Marks.Granite: Grainy(21, 22, 42, new float[] { 158, 122, 106, 140, 102, 88, 186, 164, 150, 74, 66, 64, 124, 94, 84 }, new float[] { 6, 4, 2.5f, 1.6f, 3 }, 23, 0.25f, 0.35f); break;
                    case Marks.Diorite: Grainy(31, 32, 46, new float[] { 206, 206, 202, 184, 184, 182, 96, 98, 100, 224, 222, 216 }, new float[] { 5, 4, 2.4f, 2 }, 33, 0.22f, 0.33f); break;
                    case Marks.Slate: Layers(look, 41, 9, 74, 77, 82, 0.055f); break;
                    case Marks.Limestone: Layers(look, 51, 4, 198, 186, 158, 0.032f); break;
                    case Marks.Sandstone: Layers(look, 61, 6, 186, 158, 116, 0.036f); break;
                    case Marks.Basalt: Columns(); break;
                    case Marks.Gravel: Pebbles(); break;
                    case Marks.Cobblestone: Cobbles(); break;
                    case Marks.MossyCobblestone: Cobbles(); Moss(Cloud(4, 95), 0.75f, 0.42f, 97); break;
                    case Marks.StoneBricks: Bricks(); break;
                    case Marks.MossyBricks: Bricks(); Moss(Cloud(4, 115), 0.80f, 0.36f, 117); break;
                    case Marks.CrackedBricks: Bricks(); Cracks(); break;
                    case Marks.Bone: Bones(); break;
                }
                return Develop();
            }

            void Grainy(int seed, int grainSeed, int grains, float[] colors, float[] shares, int cloudSeed, float cloudy, float lit)
            {
                Warp(seed, 5, 0.10f);
                CellMap big = Cells(2, seed + 5, _du, _dv), small = Cells(grains, grainSeed, null, null, 0, 1);
                float[] rough = Cloud(12, seed + 7), cloud = Cloud(5, cloudSeed);
                float total = 0;
                foreach (float s in shares) total += s;
                for (int n = 0; n < Count; n++)
                {
                    float t = Smooth(0, 0.14f, big.Edge[n]), pick = small.Id[n] * total;
                    _h[n] = 0.035f * t * (0.55f + 0.45f * big.Id[n]) + 0.022f * rough[n];
                    int c = 0;
                    while (c < shares.Length - 1 && pick > shares[c]) pick -= shares[c++];
                    Set(n, colors[c * 3], colors[c * 3 + 1], colors[c * 3 + 2], 0.62f + lit * t + cloudy * cloud[n]);
                }
            }

            void Layers(int look, int s, int layers, float r, float g, float b, float depth)
            {
                bool slate = look == Marks.Slate;
                float[] wave = Cloud(3, s, 4), edge = Cloud(16, s + 8), rough = Cloud(12, s + 3), streak = Cloud(9, s + 5, 5, 28);
                float[] stain = slate || look == Marks.Sandstone ? Cloud(20, slate ? 48 : 68) : null, where = slate ? Cloud(5, 46) : null, pitRough = null;
                CellMap pits = null;
                if (look == Marks.Limestone)
                {
                    Warp(58, 14, 0.05f);
                    pits = Cells(9, 57, _du, _dv);
                    pitRough = Cloud(20, 59);
                }
                for (int n = 0; n < Count; n++)
                {
                    float y = V(n) * layers + (slate ? 0.9f : 0.8f) * (wave[n] - 0.5f), f = Frac(y), i = Hash(Wrap(Floor(y), layers), 0, s + 4);
                    float t = Smooth(0, slate ? 0.016f : 0.012f, Math.Min(f, 1 - f) / layers - 0.002f + 0.008f * (edge[n] - 0.5f));
                    _h[n] = depth * t * (0.35f + 0.65f * i) + 0.014f * rough[n];
                    Set(n, r, g, b, (0.62f + 0.38f * t) * (0.84f + 0.28f * i) * (0.78f + 0.42f * streak[n]));
                    if (stain != null)
                    {
                        float k = 0.8f + 0.4f * stain[n];
                        if (slate) Toward(n, 112 * k, 104 * k, 96 * k, 0.35f * Smooth(0.55f, 0.75f, where[n]));
                        else Toward(n, 164 * k, 122 * k, 84 * k, 0.55f * Smooth(0.5f, 0.8f, i) * t);
                    }
                    if (pits != null && pits.Id[n] > 0.70f)
                    {
                        float pit = (1 - Smooth(0, 0.30f, pits.Middle[n])) * pitRough[n];
                        _h[n] -= 0.02f * pit;
                        Dim(n, 1 - 0.45f * pit);
                    }
                }
            }

            void Columns()
            {
                float[] bend = Cloud(4, 71), rough = Cloud(18, 72), grain = Cloud(26, 73);
                for (int n = 0; n < Count; n++)
                {
                    float x = U(n) * 6 + 0.35f * (bend[n] - 0.5f), f = Frac(x), i = Hash(Wrap(Floor(x), 6), 0, 74), fy = Frac(V(n) * 2 + i * 2);
                    float t = Smooth(0, 0.13f, Math.Min(Math.Min(f, 1 - f), Math.Min(fy, 1 - fy) * 3));
                    _h[n] = 0.075f * Root(t) * (0.75f + 0.25f * i) + 0.014f * rough[n];
                    Set(n, 74, 73, 77, (0.45f + 0.55f * t) * (0.82f + 0.32f * i) * (0.70f + 0.6f * grain[n]));
                }
            }

            void Pebbles()
            {
                float[] a = Cloud(30, 81), b = Cloud(20, 82);
                for (int n = 0; n < Count; n++) { Set(n, 70, 64, 57, 0.8f + 0.4f * a[n]); _h[n] = 0.012f * b[n]; }
                int[] sizes = { 24, 15, 9 }, seeds = { 83, 85, 87 };
                float[] high = { 0.02f, 0.045f, 0.07f }, colors = { 136, 134, 130, 160, 146, 124, 98, 97, 98, 150, 124, 106 };
                for (int p = 0; p < 3; p++)
                {
                    CellMap map = Cells(sizes[p], seeds[p], null, null, 0, 0.9f);
                    float[] grain = Cloud(36, seeds[p] + 3);
                    for (int n = 0; n < Count; n++)
                    {
                        float i = map.Id[n], r = 0.30f + 0.22f * Frac(i * 13), q = map.Middle[n] / r, d = 1 - q * q;
                        if (i <= (p < 2 ? 0.35f : 0.1f) || d <= 0) continue;
                        float h = high[p] * 0.45f + high[p] * 0.75f * Root(d);
                        if (h <= _h[n]) continue;
                        _h[n] = h;
                        float j = Frac(i * 29);
                        int c = j < 0.45f ? 0 : j < 0.7f ? 3 : j < 0.88f ? 6 : 9;
                        Set(n, colors[c], colors[c + 1], colors[c + 2], (0.72f + 0.45f * Frac(i * 7)) * (0.78f + 0.45f * grain[n]));
                    }
                }
            }

            void Cobbles()
            {
                Warp(91, 6, 0.07f);
                CellMap map = Cells(5, 91, _du, _dv);
                float[] rough = Cloud(16, 93), earth = Cloud(20, 99), grain = Cloud(24, 94);
                _face = new float[Count];
                for (int n = 0; n < Count; n++)
                {
                    float e = map.Edge[n], i = map.Id[n], t = _face[n] = Smooth(0.02f, 0.34f, e), l = 0.62f + 0.42f * i, warm = Frac(i * 7) > 0.7f ? 0.8f : 0;
                    _h[n] = 0.085f * Root(t) * (0.7f + 0.3f * i) + 0.016f * rough[n];
                    Set(n, 62, 57, 50, 0.8f + 0.4f * earth[n]);
                    Toward(n, Mix(134, 150, warm) * l, Mix(133, 138, warm) * l, Mix(130, 120, warm) * l, Smooth(0.03f, 0.16f, e));
                    Dim(n, 0.82f + 0.5f * grain[n]);
                }
            }

            void Bricks()
            {
                float[] edge = Cloud(14, 101), rough = Cloud(14, 107), mortar = Cloud(30, 102), grain = Cloud(18, 108);
                _face = new float[Count];
                _joint = new float[Count];
                for (int n = 0; n < Count; n++)
                {
                    float down = V(n) * 4;
                    int row = Floor(down);
                    float x = U(n) * 2 + 0.5f * (row % 2), a = Frac(x), b = down - row;
                    int k = Floor(x) % 2;
                    float g = Math.Min(Math.Min(a, 1 - a) / 2, Math.Min(b, 1 - b) / 4) + 0.010f * (edge[n] - 0.5f), t = _face[n] = Smooth(0.008f, 0.030f, g);
                    float i = Hash(k, row, 105), warm = Hash(k, row, 106) > 0.6f ? 0.7f : 0, l = (0.80f + 0.34f * i) * (0.74f + 0.55f * grain[n]);
                    _h[n] = 0.06f * t * (0.8f + 0.2f * i) + 0.018f * rough[n];
                    Set(n, 74, 71, 66, 0.9f + 0.2f * mortar[n]);
                    Toward(n, Mix(132, 146, warm) * l, Mix(131, 138, warm) * l, Mix(127, 124, warm) * l, Smooth(0.004f, 0.016f, g));
                }
            }

            /// <summary>Moss grows in patches, and first of all in the joints.</summary>
            void Moss(float[] patches, float patchy, float joints, int seed)
            {
                float[] fine = Cloud(40, seed, 4), tone = Cloud(6, seed + 4);
                for (int n = 0; n < Count; n++)
                {
                    float a = Smooth(0.42f, 0.62f, patches[n] * patchy + joints * (1 - _face[n])), l = 0.55f + 0.9f * fine[n];
                    Toward(n, Mix(58, 104, tone[n]) * l, Mix(74, 118, tone[n]) * l, Mix(30, 48, tone[n]) * l, a);
                    _h[n] += a * (0.012f + 0.03f * fine[n]);
                }
            }

            void Cracks()
            {
                Warp(121, 7, 0.16f);
                CellMap lines = Cells(3, 125, _du, _dv), chips = Cells(4, 129, _du, _dv);
                float[] where = Cloud(4, 127);
                for (int n = 0; n < Count; n++)
                {
                    float k = (1 - Smooth(0.012f, 0.055f, lines.Edge[n])) * Smooth(0.36f, 0.5f, where[n]);
                    _h[n] -= 0.05f * k;
                    Dim(n, 1 - 0.72f * k);
                    if (chips.Id[n] <= 0.80f) continue;
                    float p = Smooth(0, 0.12f, chips.Edge[n]) * _face[n];
                    _h[n] -= 0.035f * p;
                    Dim(n, 1 - 0.28f * p);
                }
            }

            void Bones()
            {
                float[] f = Cloud(16, 131, 5, 3), wave = Cloud(4, 132), where = Cloud(5, 137), pitRough = Cloud(24, 140), stain = Cloud(4, 141);
                float[] side = Cloud(8, 133, 4, 3);
                for (int n = 0; n < Count; n++) side[n] = 0.10f * (side[n] - 0.5f);
                CellMap lines = Cells(5, 135, side, null, 2);
                Warp(138, 16, 0.05f);
                CellMap pits = Cells(12, 139, _du, _dv, 6);
                for (int n = 0; n < Count; n++)
                {
                    float k = (1 - Smooth(0.01f, 0.05f, lines.Edge[n])) * Smooth(0.45f, 0.6f, where[n]);
                    float pit = pits.Id[n] > 0.80f ? (1 - Smooth(0, 0.34f, pits.Middle[n])) * pitRough[n] : 0;
                    _h[n] = 0.030f * f[n] + 0.02f * wave[n] - 0.035f * k - 0.022f * pit;
                    Set(n, 226, 216, 190, 0.70f + 0.42f * f[n]);
                    float l = 0.75f + 0.4f * f[n];
                    Toward(n, 176 * l, 146 * l, 104 * l, 0.75f * Smooth(0.48f, 0.72f, stain[n]));
                    Dim(n, 1 - 0.6f * k - 0.4f * pit);
                }
            }

            /// <summary>Puts light and shadow into the hollows, works out slopes and depth, and halves the picture.</summary>
            Picture Develop()
            {
                float[] near = Blur(_h, 3), wide = Blur(_h, 26), soft = Blur(_h, 0.8f), dots = Cloud(32, 5, 4), deep = Blur(_h, 4);
                float[] sorted = (float[])deep.Clone();
                Array.Sort(sorted);
                float top = sorted[(int)(Count * 0.97f)];
                Picture p = new Picture { Color = new Color[Size * Size], Normals = new Color[Size * Size], Heights = new byte[Size * Size] };
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float r = 0, g = 0, b = 0, sx = 0, sy = 0, h = 0;
                        for (int c = 0; c < 4; c++)
                        {
                            int px = 2 * x + (c & 1), py = 2 * y + (c >> 1), n = py * N + px;
                            float light = Clamp(1 + (_h[n] - near[n]) * 9 + (_h[n] - wide[n]) * 7, 0.32f, 1.3f);
                            light *= 1 + 0.16f * (0.5f * (dots[n] - 0.5f) + 0.5f * (Hash(px, py, 8) - 0.5f));
                            r += Clamp(_r[n] * light, 0, 255); g += Clamp(_g[n] * light, 0, 255); b += Clamp(_b[n] * light, 0, 255);
                            sx -= soft[py * N + (px + 1 & N - 1)] - soft[py * N + (px - 1 & N - 1)];
                            sy -= soft[(py + 1 & N - 1) * N + px] - soft[(py - 1 & N - 1) * N + px];
                            h += deep[n];
                        }
                        sx *= N * 0.42f / 4; sy *= N * 0.42f / 4;
                        float steep = Root(sx * sx + sy * sy);
                        if (steep > 1.4f) { sx *= 1.4f / steep; sy *= 1.4f / steep; steep = 1.4f; }
                        float len = Root(1 + steep * steep);
                        int o = y * Size + x;
                        p.Color[o] = new Color(Round(r / 4), Round(g / 4), Round(b / 4), 255);
                        p.Normals[o] = new Color(Round(127.5f + 127.5f * sx / len), Round(127.5f + 127.5f * sy / len), 0, 0);
                        p.Heights[o] = (byte)Round(255 - 255 * Clamp((top - h / 4) * 1.5f / Depth, 0, 1));
                    }
                return p;
            }

            static int Round(float x) { return (int)(Clamp(x, 0, 255) + 0.5f); }
        }
    }
}

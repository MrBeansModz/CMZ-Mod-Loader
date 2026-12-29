using System;
using System.Collections.Concurrent;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>
    /// The drawing half of IconPainter. A picture is built from parts that have a height as well as a color, and is
    /// then lit from the top left with shadows, dark hollows and reflections. Drawn at twice the size and shrunk.
    /// The canvas is 100 x 100 with y pointing down; heights use the same unit.
    /// </summary>
    public sealed partial class IconPainter
    {
        const int Grid = Size * 2;
        const float Step = 100f / Grid;

        /// <summary>One spot of a surface. Change any of it in a Finish.</summary>
        public struct Spot
        {
            public float Height, Metal, Gloss, Glow;
            public Vector3 Color;       // 0 to 1
        }

        /// <summary>Distance to the edge of a shape: negative inside.</summary>
        public delegate float Shape(float x, float y);
        delegate void Finish(float x, float y, ref Spot s);

        // Large, so Render hands them on to the next painter. Nothing can be done with a painter after that.
        Spot[] _spots;
        bool[] _solid;

        IconPainter()
        {
            if (!Spots.TryPop(out _spots)) _spots = new Spot[Grid * Grid]; else Array.Clear(_spots, 0, _spots.Length);
            if (!Solids.TryPop(out _solid)) _solid = new bool[Grid * Grid]; else Array.Clear(_solid, 0, _solid.Length);
        }

        static readonly ConcurrentStack<Spot[]> Spots = new ConcurrentStack<Spot[]>();
        static readonly ConcurrentStack<bool[]> Solids = new ConcurrentStack<bool[]>();
        static readonly ConcurrentStack<float[]> Heights = new ConcurrentStack<float[]>();     // never cleared, only written over
        static readonly ConcurrentStack<Color[]> Lights = new ConcurrentStack<Color[]>();

        static float[] Floats() { float[] f; return Heights.TryPop(out f) ? f : new float[Grid * Grid]; }

        /// <summary>After the last icon: lets go of everything that was only kept for painting.</summary>
        internal static void Forget()
        {
            Spots.Clear(); Solids.Clear(); Heights.Clear(); Lights.Clear(); Plates.Clear();
            Stone = NewStone();
            AltarSkin = new Lazy<Color[]>(AltarArt.DrawSkin);
        }

        /// <summary>Lays a part on top of what is there. Its edge is rounded over the width of the bevel.</summary>
        void Add(Shape shape, float lift, float rise, float bevel, Finish finish)
        {
            bool[] far = Far(shape);
            for (int py = 0; py < Grid; py++)
                for (int px = 0; px < Grid; px++)
                {
                    if (far[py / Tile * Tiles + px / Tile]) { px |= Tile - 1; continue; }
                    float x = (px + 0.5f) * Step, y = (py + 0.5f) * Step, d = shape(x, y);
                    if (d > 0) continue;
                    float t = 1 - Clamp(-d / bevel);
                    Spot s = new Spot();
                    s.Height = lift + rise * (float)Math.Sqrt(Math.Max(0, 1 - t * t));
                    finish(x, y, ref s);
                    _spots[py * Grid + px] = s;
                    _solid[py * Grid + px] = true;
                }
        }

        const int Tile = 8, Tiles = Grid / Tile;

        /// <summary>Which tiles have nothing of a shape in them, seen from their middle. This saves most of the work on small parts.
        /// Distances are not exact for every shape, so it asks for twice the way to a corner of the tile.</summary>
        static bool[] Far(Shape shape)
        {
            bool[] far = new bool[Tiles * Tiles];
            for (int i = 0; i < far.Length; i++) far[i] = shape((i % Tiles + 0.5f) * Tile * Step, (i / Tiles + 0.5f) * Tile * Step) > Tile * Step * 1.42f;
            return far;
        }

        /// <summary>Changes only what is already there.</summary>
        void Change(Shape shape, Finish finish)
        {
            bool[] far = Far(shape);
            for (int py = 0; py < Grid; py++)
                for (int px = 0; px < Grid; px++)
                {
                    if (far[py / Tile * Tiles + px / Tile]) { px |= Tile - 1; continue; }
                    int i = py * Grid + px;
                    float x = (px + 0.5f) * Step, y = (py + 0.5f) * Step;
                    if (_solid[i] && shape(x, y) <= 0) finish(x, y, ref _spots[i]);
                }
        }

        void Groove(Shape shape, float depth)
        {
            Change(shape, delegate(float x, float y, ref Spot s) { s.Height -= depth; s.Color *= 0.45f; s.Gloss *= 0.4f; });
        }

        // ---- materials ----

        static Vector3 V(Color c) { return new Vector3(c.R / 255f, c.G / 255f, c.B / 255f); }

        /// <summary>Worn metal with fine brushed lines and a few scratches.</summary>
        static Finish Steel(Color color)
        {
            Vector3 c = V(color);
            return delegate(float x, float y, ref Spot s)
            {
                float n = Noise.Fractal(x * 0.11f, y * 0.11f, 11, 5, 4), brush = Noise.Fractal(x * 0.06f, y * 0.9f, 90, 9, 2);
                s.Color = Vector3.Lerp(c, new Vector3(0.75f, 0.78f, 0.84f), 0.10f) * (0.62f + 0.40f * n + 0.25f * brush);
                s.Height += (n - 0.5f) * 1.2f;
                s.Metal = 0.8f;
                s.Gloss = 0.55f + 0.5f * (0.5f - n);
            };
        }

        static readonly Color Gold = new Color(232, 178, 70);

        static Finish Gem(Color color, float cx, float cy, float r)
        {
            Vector3 c = V(color);
            return delegate(float x, float y, ref Spot s)
            {
                float t = Clamp(((x - cx) + (y - cy)) / (2.2f * r) + 0.5f);
                s.Color = Vector3.Lerp(c * 1.15f + new Vector3(0.15f), c * 0.5f, t);
                s.Gloss = 1;
                s.Glow = 0.35f;
            };
        }

        static Finish Plain(Color color, float grain, float gloss)
        {
            Vector3 c = V(color);
            return delegate(float x, float y, ref Spot s)
            {
                float n = Noise.Fractal(x * 0.2f, y * 0.2f, 20, 7, 4);
                s.Color = c * (1 - grain / 2 + grain * n);
                s.Height += (n - 0.5f) * grain * 3;
                s.Gloss = gloss;
            };
        }

        // ---- light ----

        Color[] Render()
        {
            const int count = Grid * Grid;
            float[] h = Floats();
            float top = 0;
            for (int i = 0; i < count; i++) top = Math.Max(top, h[i] = _solid[i] ? _spots[i].Height : 0);
            float[] across = Floats(), near = Blur(h, across, 2), wide = Blur(h, across, 9);

            bool[] close = Close();
            Vector3 sun = Vector3.Normalize(new Vector3(-0.50f, -0.62f, 0.72f)), half = Vector3.Normalize(sun + Vector3.UnitZ);
            Color[] lit;
            if (!Lights.TryPop(out lit)) lit = new Color[count]; else Array.Clear(lit, 0, count);
            for (int y = 0; y < Grid; y++)
                for (int x = 0; x < Grid; x++)
                {
                    int i = y * Grid + x;
                    if (!_solid[i])
                    {
                        // A dark outline, so the icon reads on any background.
                        float edge = close[i] ? Outline(x, y) : 0;
                        if (edge > 0) lit[i] = new Color(14, 13, 18) * edge;
                        continue;
                    }
                    Spot s = _spots[i];
                    int l = x > 0 && _solid[i - 1] ? i - 1 : i, r = x < Grid - 1 && _solid[i + 1] ? i + 1 : i;
                    int u = y > 0 && _solid[i - Grid] ? i - Grid : i, d = y < Grid - 1 && _solid[i + Grid] ? i + Grid : i;
                    Vector3 n = Vector3.Normalize(new Vector3((h[l] - h[r]) / (Math.Max(1, r - l) * Step),
                        (h[u] - h[d]) / (Math.Max(1, (d - u) / Grid) * Step), 1));

                    float hollow = Clamp(1 + (h[i] - near[i]) * 0.10f + (h[i] - wide[i]) * 0.035f);
                    float direct = Math.Max(0, Vector3.Dot(n, sun)) * (Shadowed(h, x, y, sun, top) ? 0.25f : 1);
                    float shine = direct > 0 && s.Gloss > 0 ? (float)Math.Pow(Math.Max(0, Vector3.Dot(n, half)), 8 + 90 * Clamp(s.Gloss)) * Clamp(s.Gloss) : 0;

                    // What a shiny surface mirrors: bright sky above, a dark line, warm ground below.
                    float up = -2 * n.Z * n.Y;
                    float sky = up > 0 ? 0.55f + 0.75f * Smooth(0.05f, 0.8f, up) : 0.42f - 0.22f * Smooth(0, 0.6f, -up);
                    Vector3 matte = s.Color * (0.36f + 0.85f * direct);
                    Vector3 metal = s.Color * (sky * 0.75f + 0.75f * direct);
                    Vector3 c = Vector3.Lerp(matte, metal, s.Metal) * hollow + s.Color * s.Glow
                        + Vector3.Lerp(Vector3.One, s.Color * 1.6f, s.Metal) * shine * 0.9f;
                    lit[i] = new Color(new Vector3(Shoulder(c.X), Shoulder(c.Y), Shoulder(c.Z)));
                }
            Color[] icon = Halve(lit, Grid);
            Heights.Push(h); Heights.Push(near); Heights.Push(wide); Heights.Push(across);
            Lights.Push(lit); Spots.Push(_spots); Solids.Push(_solid);
            _spots = null; _solid = null;
            return icon;
        }

        const int OutlineReach = 5;

        /// <summary>Which spots have anything solid in the square that Outline looks at. It is slow, and most spots have not.</summary>
        bool[] Close()
        {
            bool[] row = new bool[Grid * Grid], all = new bool[Grid * Grid];
            for (int i = 0; i < row.Length; i++)
                if (_solid[i]) for (int x = Math.Max(0, i % Grid - OutlineReach), to = Math.Min(Grid - 1, i % Grid + OutlineReach); x <= to; x++) row[i / Grid * Grid + x] = true;
            for (int i = 0; i < row.Length; i++)
                if (row[i]) for (int y = Math.Max(0, i / Grid - OutlineReach), to = Math.Min(Grid - 1, i / Grid + OutlineReach); y <= to; y++) all[y * Grid + i % Grid] = true;
            return all;
        }

        float Outline(int x, int y)
        {
            const int reach = OutlineReach;
            float best = 99;
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px >= 0 && py >= 0 && px < Grid && py < Grid && _solid[py * Grid + px]) best = Math.Min(best, dx * dx + dy * dy);
                }
            return Clamp(reach + 0.5f - (float)Math.Sqrt(best));
        }

        static bool Shadowed(float[] h, int x, int y, Vector3 sun, float top)
        {
            float z = h[y * Grid + x] + 0.8f, slope = sun.Z / (float)Math.Sqrt(sun.X * sun.X + sun.Y * sun.Y);
            float dx = sun.X, dy = sun.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            for (int k = 2; k <= 30; k += 2)
            {
                int px = (int)(x + dx / len * k), py = (int)(y + dy / len * k);
                if (px < 0 || py < 0 || z + k * Step * slope >= top) return false;
                if (h[py * Grid + px] > z + k * Step * slope) return true;
            }
            return false;
        }

        /// <summary>Bends very bright values instead of cutting them off.</summary>
        static float Shoulder(float t) { return t < 0.75f ? t : 0.75f + 0.25f * (1 - (float)Math.Exp(-(t - 0.75f) * 4)); }

        static float[] Blur(float[] from, float[] across, int radius)
        {
            float[] result = Floats();
            for (int k = 0; k < Grid; k++) BlurLine(from, across, k * Grid, 1, radius);
            for (int k = 0; k < Grid; k++) BlurLine(across, result, k, Grid, radius);
            return result;
        }

        static void BlurLine(float[] from, float[] to, int start, int step, int radius)
        {
            float sum = 0;
            for (int k = -radius; k <= radius; k++) sum += from[start + Math.Max(0, k) * step];
            for (int k = 0; k < Grid; k++)
            {
                to[start + k * step] = sum / (2 * radius + 1);
                sum += from[start + Math.Min(Grid - 1, k + radius + 1) * step] - from[start + Math.Max(0, k - radius) * step];
            }
        }

        static float Smooth(float from, float to, float t) { t = Clamp((t - from) / (to - from)); return t * t * (3 - 2 * t); }
    }
}

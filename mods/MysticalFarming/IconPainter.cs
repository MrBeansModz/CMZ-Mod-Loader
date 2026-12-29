using System;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Realistic item icons, drawn from sculpted shapes (see Relief.cs). Needs no graphics device.</summary>
    public sealed partial class IconPainter
    {
        public const int Size = 128;

        // ---- finished icons ----

        /// <summary>A glowing orb with swirls inside and one gold stud per tier.</summary>
        public static Color[] TierEssence(int tierIndex)
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(Farm.TierColors[tierIndex]);
            bool awakened = tierIndex == Farm.AwakenedTier;
            p.Add(Circle(50, 43, 37), 0, 32, 37, delegate(float x, float y, ref Spot s)
            {
                float bend = Noise.Fractal(x * 0.045f, y * 0.045f, 16, 3, 4);
                float swirl = Smooth(0.30f, 0.72f, Noise.Fractal(x * 0.05f + bend * 2.6f, y * 0.05f - bend * 2, 16, 11, 4));
                s.Color = awakened ? Vector3.Lerp(new Vector3(0.80f, 0.14f, 0.50f), new Vector3(1.0f, 0.74f, 0.42f), swirl * swirl * swirl)
                    : Vector3.Lerp(c * 0.45f, c * 0.9f + new Vector3(0.28f, 0.28f, 0.18f), swirl);
                s.Gloss = 0.9f;
                s.Glow = 0.10f + 0.45f * swirl;
            });
            p.Studs(50, 90, 15, 5, tierIndex + 1);
            return p.Render();
        }

        /// <summary>A cluster of three cut crystals.</summary>
        public static Color[] CropEssence(Color c)
        {
            IconPainter p = new IconPainter();
            p.Crystal(28, 88, 50, 21, -0.42f, 0, c);
            p.Crystal(72, 88, 44, 20, 0.45f, 0, c);
            p.Crystal(50, 94, 86, 29, 0.05f, 8, c);
            return p.Render();
        }

        /// <summary>Three rounds with tips in the crop's color.</summary>
        public static Color[] AmmoEssence(Color c)
        {
            IconPainter p = new IconPainter();
            p.Round(22, 90, 64, 20, 0, c);
            p.Round(78, 90, 64, 20, 0, c);
            p.Round(50, 95, 88, 25, 8, c);
            return p.Render();
        }

        public static Color[] Seeds(CropDef crop)
        {
            IconPainter p = new IconPainter();
            Color c = crop.Color;
            // Scattered as if they had just been dropped. The lower right is free for the badge or the round.
            bool corner = HasBadge(crop) || crop.IsAmmo;
            p.Kernel(31, 24, 22, 1.15f, 0, c, 0.90f);
            p.Kernel(75, 30, 22, -0.30f, 2, c, 0.95f);
            if (!corner) p.Kernel(76, 73, 22, 0.62f, 2, c, 0.95f);
            p.Kernel(corner ? 40 : 45, corner ? 81 : 82, 22, -1.75f, 0, c, 0.90f);
            p.Kernel(19, 59, 22, 0.28f, 6, c, 1);
            p.Kernel(49, 53, 24, -0.55f, 12, c, 1.08f);
            if (crop.IsAmmo) p.Round(86, 97, 50, 16, 26, c);     // told apart from the metal of the same color
            p.Badge(crop);
            return p.Render();
        }

        /// <summary>A plain seed with a green sprout.</summary>
        public static Color[] SeedBase()
        {
            IconPainter p = new IconPainter();
            p.Add(Capsule(50, 50, 50, 28, 2.6f), 6, 4, 2.6f, Plain(LeafGreen, 0.5f, 0.2f));
            p.Leaf(50, 34, 38, 21, -0.95f, 6);
            p.Leaf(50, 32, 42, 23, 0.75f, 9);
            p.Kernel(50, 68, 31, 0, 0, new Color(206, 164, 104), 1);
            return p.Render();
        }

        /// <summary>A tied sack with a leaf on it.</summary>
        public static Color[] Fertilizer()
        {
            IconPainter p = new IconPainter();
            Vector3 cloth = V(new Color(188, 142, 88));
            Finish weave = delegate(float x, float y, ref Spot s)
            {
                float n = Noise.Fractal(x * 0.09f, y * 0.09f, 9, 21, 4), fold = Noise.Fractal(x * 0.16f, y * 0.03f, 16, 25, 3);
                float thread = (float)(Math.Sin(x * 2.4f) * Math.Sin(y * 2.4f));
                s.Height += 6 * (fold - 0.5f) + 0.35f * thread;
                s.Color = cloth * (0.62f + 0.55f * n + 0.10f * thread);
            };
            p.Add(Polygon(33, 6, 44, 12, 50, 5, 57, 12, 68, 6, 61, 28, 39, 28), 2, 9, 9, weave);
            p.Add(Union(Ellipse(50, 65, 36, 30, 0), Box(50, 40, 15, 12, 6)), 0, 26, 30, weave);
            p.Add(Box(50, 29, 16, 4.5f, 4), 14, 7, 4.5f, delegate(float x, float y, ref Spot s)
            {
                float twist = 0.5f + 0.5f * (float)Math.Sin((x + y * 1.2f) * 1.1f);
                s.Height += 2 * twist;
                s.Color = new Vector3(0.62f, 0.16f, 0.12f) * (0.6f + 0.6f * twist);
            });
            p.Leaf(37, 82, 42, 26, 0.8f, 27);
            return p.Render();
        }

        // ---- parts ----

        static readonly Color LeafGreen = new Color(70, 140, 52);

        void Leaf(float x, float y, float length, float width, float angle, float lift)
        {
            float sx = (float)Math.Sin(angle), sy = -(float)Math.Cos(angle);
            Add(Lens(x + sx * length / 2, y + sy * length / 2, length, width, angle), lift, 3, 4, delegate(float px, float py, ref Spot s)
            {
                float along = ((px - x) * sx + (py - y) * sy) / length, across = ((px - x) * -sy + (py - y) * sx) / (width / 2), side = Math.Abs(across);
                float vein = along * 7 - side * 1.7f;
                vein = Math.Abs(vein - (float)Math.Floor(vein) - 0.5f);
                float n = Noise.Fractal(px * 0.2f, py * 0.2f, 20, 31, 3);
                Vector3 c = Vector3.Lerp(new Vector3(0.16f, 0.42f, 0.13f), new Vector3(0.47f, 0.74f, 0.25f), Clamp(along * 0.8f + 0.25f * n));
                if (vein < 0.09f || side < 0.09f) c = Vector3.Lerp(c, new Vector3(0.74f, 0.88f, 0.50f), 0.6f);
                s.Color = c;
                s.Height += 5 * side * (across < 0 ? 0.6f : 1) + (vein < 0.09f ? -0.7f : 0);
                s.Gloss = 0.35f;
            });
        }

        /// <summary>A pointed crystal standing on (x, y), with a light, a middle and a dark face.</summary>
        void Crystal(float x, float y, float height, float width, float angle, float lift, Color color)
        {
            float w = width / 2, shoulder = -height + width * 0.85f, foot = -width * 0.25f;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            Vector3 c = V(color);
            Add(Turned(Polygon(0, -height, w, shoulder, w * 0.75f, foot, 0, 0, -w * 0.75f, foot, -w, shoulder), x, y, angle), lift, 1, 1.5f,
                delegate(float px, float py, ref Spot s)
                {
                    px -= x; py -= y;
                    float across = (px * cos + py * sin) / w, up = py * cos - px * sin;
                    bool tip = up < shoulder + (1 - Math.Abs(across)) * w * 0.35f;
                    int face = across < -0.32f ? 0 : across < 0.42f ? 1 : 2;
                    Vector3 k = face == 0 ? c * 0.95f + new Vector3(0.30f) : face == 1 ? c * 0.95f : c * 0.48f;
                    if (tip) k += new Vector3(face == 2 ? 0.10f : 0.22f);
                    float cloud = Noise.Fractal((px + 50) * 0.08f, (py + 100) * 0.05f, 16, 41, 4);
                    float edge, middle, id;
                    Noise.Cells((px + 50) * 0.07f, (py + 100) * 0.035f, 12, 43, out edge, out middle, out id);
                    k *= 0.70f + 0.60f * cloud;
                    if (edge < 0.05f) k += new Vector3(0.22f);
                    s.Color = k;
                    s.Height += w * 0.9f * (1 - Math.Max(0, Math.Abs(across - 0.05f) - 0.37f) / 0.63f) * (tip ? 0.35f + 0.65f * Clamp((up + height) / (width * 0.85f)) : 1);
                    s.Gloss = 0.95f;
                    s.Glow = 0.14f;
                });
        }

        /// <summary>A cartridge standing on (x, y).</summary>
        void Round(float x, float y, float height, float width, float lift, Color tip)
        {
            float w = width / 2, neck = y - height * 0.56f, top = y - height;
            Finish brass = Steel(new Color(226, 172, 74)), point = Steel(tip);
            // The tip is the upper half of a lens; the case covers the rest.
            Add(Lens(x, neck, (neck - top) * 2, width * 0.92f, 0), lift, w * 0.9f, w * 0.9f, point);
            Add(Box(x, (neck + y - 6) / 2, w, (y - 6 - neck) / 2, 1.5f), lift, 1, 1.5f, delegate(float px, float py, ref Spot s)
            {
                float t = (px - x) / w;
                brass(px, py, ref s);
                s.Height = lift + w * (float)Math.Sqrt(Math.Max(0, 1 - t * t));
            });
            Groove(Box(x, neck + 4, w, 0.9f, 0), 1.2f);
            Add(Box(x, y - 2.8f, w + 1.2f, 2.8f, 1.2f), lift + 1, w * 0.8f, w * 0.8f, brass);
        }

        /// <summary>A flat kernel with its point up: a smooth shell in the crop's color with a pale seam around it, a ridge along the middle and a woody tip.
        /// Shade makes the ones at the back darker.</summary>
        void Kernel(float x, float y, float r, float angle, float lift, Color color, float shade)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            Vector3 c = V(color), husk = new Vector3(0.86f, 0.74f, 0.52f);
            float bright = Math.Max(c.X, Math.Max(c.Y, c.Z)), pale = (c.X + c.Y + c.Z) / 3;
            // Black seeds would vanish on the dark slots, and white ones would have no shape.
            if (bright < 0.34f) c += new Vector3(0.10f, 0.10f, 0.12f);
            Vector3 seam = Vector3.Lerp(c, pale > 0.72f ? new Vector3(0.62f, 0.50f, 0.36f) : husk, 0.55f);
            Shape drop = delegate(float px, float py)
            {
                // Round below, and drawn out to a point above.
                float b = py / r, w = r * (b > 0.18f ? 0.60f : 0.60f * (float)Math.Pow(Clamp((b + 1.02f) / 1.20f), 0.62f)) + 0.01f;
                float low = b > 0.18f ? (b - 0.18f) / 0.72f : 0;
                float across = Math.Abs(px) / w, k = Length(across, low);
                return b < -1.02f ? Length(px, py + 1.02f * r) : (k - 1) * Math.Min(w, r * 0.55f);
            };
            Shape turned = Turned(drop, x, y, angle);
            Add(turned, lift, r * 0.42f, r * 0.42f, delegate(float px, float py, ref Spot s)
            {
                float edge = -turned(px, py);
                px -= x; py -= y;
                float a = (px * cos + py * sin) / r, b = (py * cos - px * sin) / r;
                float n = Noise.Fractal((a + x * 0.1f + 9) * 6, (b + 9) * 1.6f, 64, 51, 4);
                s.Color = c * (0.62f + 0.55f * n) * shade;
                s.Gloss = 0.62f;
                // The ridge fades out towards both ends.
                float ridge = (float)Math.Exp(-a * a * 90) * Smooth(0.75f, 0.35f, Math.Abs(b + 0.05f));
                s.Height += 1.5f * ridge + (n - 0.5f) * 0.7f;
                s.Color += c * (0.30f * ridge);
                float rim = 1 - Smooth(1.5f, 3.0f, edge);
                s.Color = Vector3.Lerp(s.Color, seam * shade, rim);
                s.Height -= 0.9f * (Smooth(2.2f, 3.0f, edge) - Smooth(3.0f, 4.2f, edge));
                float tip = Smooth(-0.60f, -0.74f, b);
                s.Color = Vector3.Lerp(s.Color, new Vector3(0.40f, 0.26f, 0.15f) * (0.7f + 0.6f * n), tip);
                s.Gloss *= 1 - 0.7f * tip;
            });
        }

        /// <summary>A row of gold studs, one per tier.</summary>
        void Studs(float x, float y, float pitch, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float cx = x + (i - (count - 1) / 2f) * pitch, lift = HeightAt(cx, y);
                Change(Circle(cx, y, radius + 1.4f), delegate(float px, float py, ref Spot s) { s.Color *= 0.25f; s.Height = lift; });
                Add(Circle(cx, y, radius), lift, radius * 0.9f, radius, delegate(float px, float py, ref Spot s)
                {
                    s.Color = new Vector3(1.0f, 0.80f, 0.32f);
                    s.Metal = 0.5f; s.Gloss = 0.6f; s.Glow = 0.12f;
                });
            }
        }

        float HeightAt(float x, float y)
        {
            int i = (int)(y / Step) * Grid + (int)(x / Step);
            return _solid[i] ? _spots[i].Height : 0;
        }

        // ---- shapes ----

        static Shape Circle(float cx, float cy, float r) { return delegate(float x, float y) { return Length(x - cx, y - cy) - r; }; }

        static Shape Ellipse(float cx, float cy, float rx, float ry, float angle)
        {
            return Turned(delegate(float x, float y)
            {
                float k = Length(x / rx, y / ry), g = Length(x / (rx * rx), y / (ry * ry));
                return g < 1e-6f ? -Math.Min(rx, ry) : k * (k - 1) / g;
            }, cx, cy, angle);
        }

        static Shape Box(float cx, float cy, float hx, float hy, float corner)
        {
            return delegate(float x, float y)
            {
                float dx = Math.Abs(x - cx) - hx + corner, dy = Math.Abs(y - cy) - hy + corner;
                return Length(Math.Max(dx, 0), Math.Max(dy, 0)) + Math.Min(Math.Max(dx, dy), 0) - corner;
            };
        }

        static Shape Capsule(float ax, float ay, float bx, float by, float r)
        {
            float vx = bx - ax, vy = by - ay, len = vx * vx + vy * vy;
            return delegate(float x, float y)
            {
                float t = Clamp(((x - ax) * vx + (y - ay) * vy) / len);
                return Length(x - ax - vx * t, y - ay - vy * t) - r;
            };
        }

        /// <summary>Two arcs that meet in a point at both ends, standing upright before it is turned.</summary>
        static Shape Lens(float cx, float cy, float length, float width, float angle)
        {
            float h = length / 2, w = width / 2, r = (h * h + w * w) / (2 * w), off = r - w;
            return Turned(delegate(float x, float y)
            {
                x = Math.Abs(x); y = Math.Abs(y);
                // Past the point, the distance to the point itself.
                if ((y - h) * off > x * h) return Length(x, y - h);
                return Length(x + off, y) - r;
            }, cx, cy, angle);
        }

        static Shape Polygon(params float[] v)
        {
            return delegate(float x, float y)
            {
                float best = float.MaxValue; bool inside = false;
                for (int i = 0, j = v.Length - 2; i < v.Length; j = i, i += 2)
                {
                    float ex = v[j] - v[i], ey = v[j + 1] - v[i + 1], px = x - v[i], py = y - v[i + 1];
                    float t = Clamp((px * ex + py * ey) / (ex * ex + ey * ey));
                    best = Math.Min(best, Length(px - ex * t, py - ey * t));
                    if (v[i + 1] > y != v[j + 1] > y && x < ex * (y - v[i + 1]) / ey + v[i]) inside = !inside;
                }
                return inside ? -best : best;
            };
        }

        static Shape Union(Shape a, Shape b) { return delegate(float x, float y) { return Math.Min(a(x, y), b(x, y)); }; }

        static Shape Turned(Shape s, float cx, float cy, float angle)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            return delegate(float x, float y) { x -= cx; y -= cy; return s(x * cos + y * sin, y * cos - x * sin); };
        }

        // ---- small tools ----

        static float Clamp(float t) { return t < 0 ? 0 : t > 1 ? 1 : t; }
        static float Length(float x, float y) { return (float)Math.Sqrt(x * x + y * y); }

        /// <summary>Half the size, for drawing the icon small without rough edges.</summary>
        public static Color[] Halve(Color[] px, int size)
        {
            int half = size / 2;
            Color[] o = new Color[half * half];
            for (int y = 0; y < half; y++)
                for (int x = 0; x < half; x++)
                {
                    Color a = px[2 * y * size + 2 * x], b = px[2 * y * size + 2 * x + 1], c = px[(2 * y + 1) * size + 2 * x], d = px[(2 * y + 1) * size + 2 * x + 1];
                    o[y * half + x] = new Color((a.R + b.R + c.R + d.R + 2) / 4, (a.G + b.G + c.G + d.G + 2) / 4, (a.B + b.B + c.B + d.B + 2) / 4, (a.A + b.A + c.A + d.A + 2) / 4);
                }
            return o;
        }
    }
}

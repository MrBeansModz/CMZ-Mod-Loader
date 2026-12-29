using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        static readonly Color Grey = new Color(150, 154, 164);

        /// <summary>A long handle with a wide blade that hangs from a bent neck.</summary>
        internal static Color[] Hoe(Color tier)
        {
            IconPainter p = new IconPainter();
            Finish metal = Steel(tier);
            p.Add(Capsule(14, 88, 68, 24, 4.6f), 0, 7, 4.6f, Shaft());
            Groove(p, 26, 74); Groove(p, 31, 68); Groove(p, 36, 62);
            p.Add(Union(Capsule(68, 22, 82, 26, 5), Capsule(82, 26, 85, 40, 5)), 5, 7, 5, metal);
            p.Add(Polygon(77, 36, 93, 40, 95, 76, 55, 66), 7, 6, 8, metal);
            p.Add(Polygon(79, 45, 88, 47, 88, 64, 71, 60), 12, 2, 2, Plain(Color.Lerp(tier, Color.Black, 0.45f), 0.2f, 0.4f));
            p.Add(Turned(Box(0, 0, 8, 8, 2.5f), 66, 25, 0.70f), 10, 6, 4, Steel(Grey));
            p.Add(Circle(66, 25, 4.3f), 16, 4, 4, Gem(tier, 66, 25, 4.3f));
            p.Add(Circle(14, 88, 6), 5, 6, 6, Steel(Grey));
            return p.Render();
        }

        /// <summary>Old sheep shears: two blades on one bent spring.</summary>
        internal static Color[] Shears(Color tier)
        {
            IconPainter p = new IconPainter();
            const float cx = 46, cy = 54, turn = 0.7854f;
            Shape outer = Turned(Ellipse(0, 36, 15, 15, 0), cx, cy, turn), inner = Turned(Ellipse(0, 35, 9, 9.5f, 0), cx, cy, turn), above = Turned(Box(0, 10, 30, 22, 0), cx, cy, turn);
            p.Add(delegate(float x, float y) { return Math.Max(Math.Max(outer(x, y), -inner(x, y)), -above(x, y)); }, 0, 6, 4, Steel(new Color(176, 182, 194)));
            for (int s = -1; s <= 1; s += 2)
            {
                p.Add(Turned(Polygon(s * 2, 0, s * 12, -4, s * 19, -34, s * 15, -58, s * 3, -20), cx, cy, turn), 6 + s, 6, 6, Steel(tier));
                p.Add(Turned(Box(s * 9, 16, 4.6f, 18, 3), cx, cy, turn), 4, 7, 4.6f, Plain(new Color(92, 60, 42), 0.5f, 0.2f));
                p.Add(Turned(Box(s * 9, 0, 6, 3, 1.5f), cx, cy, turn), 11, 4, 3, Steel(Grey));
                p.Add(Turned(Box(s * 10, 33, 6, 3, 1.5f), cx, cy, turn), 9, 4, 3, Steel(Grey));
            }
            return p.Render();
        }

        internal static Color[] LeafBlock()
        {
            IconPainter p = new IconPainter();
            p.Add(Polygon(50, 8, 90, 27, 90, 72, 50, 94, 10, 72, 10, 27), 0, 6, 8, Plain(new Color(34, 78, 30), 0.6f, 0.1f));
            Random rnd = new Random(5);
            for (int row = 0; row < 8; row++)
                for (int i = 0; i < 6; i++)
                {
                    float x = 14 + i * 14.4f + (row % 2) * 5 - 3 + (float)rnd.NextDouble() * 6, y = 18 + row * 10.5f + (float)rnd.NextDouble() * 5, side = Math.Abs(x - 50) / 40;
                    if (y < 16 + side * 18 || y > 97 - side * 20 || side > 1.02f) continue;
                    p.Leaf(x, y, 19, 12, (float)(rnd.NextDouble() * 3.2 - 1.6), 5 + (float)rnd.NextDouble() * 7);
                }
            return p.Render();
        }

        /// <summary>A rod from the lower left to the upper right, with a reel, and its line down to a float.</summary>
        internal static Color[] Rod(Color tier)
        {
            IconPainter p = new IconPainter();
            Finish metal = Steel(tier);
            p.Add(Capsule(88, 9, 80, 66, 0.9f), 0, 1, 1, Plain(new Color(225, 230, 235), 0, 0.3f));
            p.Add(Polygon(24, 72, 87.4f, 6.6f, 89.4f, 8.6f, 30, 78), 3, 5, 3, Shaft());
            p.Add(Capsule(11, 90, 30, 71, 5.4f), 2, 8, 5.4f, Plain(new Color(196, 146, 96), 0.7f, 0.1f));
            p.Add(Turned(Box(0, 0, 6.6f, 3, 1.5f), 11, 90, 0.7854f), 7, 5, 3, metal);
            p.Add(Turned(Box(0, 0, 6.4f, 3, 1.5f), 32, 69, 0.7854f), 7, 5, 3, metal);
            for (int i = 0; i < 3; i++) p.Add(Turned(Box(0, 0, 4.2f - i * 0.6f, 2, 1), 48 + i * 14.5f, 52 - i * 15, 0.7854f), 8, 3, 2, metal);
            p.Add(Circle(43, 73, 11), 8, 6, 5, metal);
            p.Add(Circle(43, 73, 6), 14, 2, 2, Steel(Grey));
            p.Add(Circle(43, 73, 2.6f), 16, 3, 2.6f, Steel(Gold));
            p.Add(Capsule(43, 73, 53, 79, 1.8f), 18, 3, 1.8f, Steel(Grey));
            p.Add(Capsule(80, 62, 79, 73, 2), 6, 3, 2, Plain(new Color(240, 240, 235), 0.1f, 0.4f));
            Shape ball = Circle(78, 82, 11);
            p.Add(ball, 6, 10, 11, Plain(new Color(240, 240, 235), 0.1f, 0.8f));
            p.Change(delegate(float x, float y) { return Math.Max(ball(x, y), y - 82); }, delegate(float x, float y, ref Spot s) { s.Color = new Vector3(0.88f, 0.16f, 0.13f); s.Gloss = 0.9f; });
            return p.Render();
        }

        /// <summary>A fish that looks to the left. 0 has stripes, 1 has big scales, 2 has glowing spots and long fins.</summary>
        internal static Color[] Fish(int kind, Color color)
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(color);
            float tail = kind == 2 ? 1.25f : 1;
            Finish fin = delegate(float x, float y, ref Spot s)
            {
                float ray = 0.5f + 0.5f * (float)Math.Sin((x * 0.5f + y * 1.1f) * 1.1f);
                s.Color = c * (0.55f + 0.35f * ray);
                s.Height += ray;
                s.Gloss = 0.5f;
                if (kind == 2) s.Glow = 0.25f;
            };
            p.Add(Polygon(72, 50, 90, 50 - 24 * tail, 97, 50 - 24 * tail, 89, 52, 97, 52 + 24 * tail, 88, 52 + 22 * tail), 0, 3, 3, fin);
            p.Add(Polygon(32, 32, 42, 14 - (tail - 1) * 24, 52, 20, 70, 26, 68, 40), 0, 3, 3, fin);
            p.Add(Polygon(48, 66, 54, 84, 62, 82, 64, 62), 0, 3, 3, fin);
            Shape body = Lens(43, 51, 80, kind == 1 ? 47 : 40, 1.5708f);
            p.Add(body, 2, 17, 18, delegate(float x, float y, ref Spot s)
            {
                float down = Clamp((y - 34) / 34);
                Vector3 back = c * 0.62f, belly = Vector3.Lerp(c, new Vector3(0.96f, 0.95f, 0.90f), 0.75f);
                s.Color = down < 0.45f ? Vector3.Lerp(back, c, down / 0.45f) : Vector3.Lerp(c, belly, Smooth(0.45f, 0.75f, down));
                float u = x / 6f, v = y / 5f, row = (float)Math.Floor(v);
                u += row % 2 * 0.5f;
                float su = u - (float)Math.Floor(u) - 0.5f, sv = v - row, scale = Length(su, sv);
                if (x > 28) { s.Height += (kind == 1 ? 1.8f : 1f) * (1 - scale); s.Color *= kind == 1 && scale > 0.62f ? 0.70f : 0.86f + 0.20f * (1 - scale); }
                if (kind == 0 && x > 30 && down < 0.7f && Math.Sin(x * 0.52f) > 0.35f) s.Color *= 0.55f;
                s.Gloss = 0.95f;
                s.Metal = kind == 1 ? 0.45f : 0.2f;
                if (kind != 2) return;
                float edge, middle, id;
                CMZLoader.Noise.Cells(x * 0.11f, y * 0.11f, 16, 61, out edge, out middle, out id);
                float spot = 1 - Smooth(0.03f, 0.16f, middle);
                s.Color = Vector3.Lerp(s.Color, new Vector3(0.85f, 1f, 0.90f), spot);
                s.Glow = 0.12f + 0.7f * spot;
            });
            p.Groove(Turned(Frame(0, 0, 14, 16, 1.3f), 14, 51, 0), 1.6f);
            p.Add(Polygon(36, 54, 54, 56, 51, 67, 40, 63), 18, 3, 2, fin);
            p.Add(Circle(18, 46, 5), 16, 3, 4, Plain(new Color(250, 222, 130), 0, 0.9f));
            p.Add(Circle(17.4f, 46, 2.8f), 19, 2, 2.8f, Plain(new Color(16, 16, 22), 0, 1));
            p.Groove(Capsule(4, 55, 13, 57, 0.9f), 1.5f);
            return p.Render();
        }

        /// <summary>For the badge of the crop, about 30 wide.</summary>
        void FishBadge(float x, float y, float lift, Finish own)
        {
            Add(Polygon(x + 7, y, x + 16, y - 9, x + 14, y, x + 16, y + 9), lift, 3, 2, own);
            Add(Polygon(x - 6, y - 6, x, y - 13, x + 6, y - 5), lift, 3, 2, own);
            Add(Lens(x - 3, y, 27, 16, 1.5708f), lift + 2, 6, 7, own);
            Add(Circle(x - 10, y - 1.5f, 1.9f), lift + 9, 1, 1.9f, Plain(new Color(16, 16, 22), 0, 1));
        }

        static Shape HoeSign()
        {
            return Union(Capsule(29, 55, 58, 23, 2.8f), Union(Capsule(58, 23, 70, 27, 2.8f), Polygon(66, 26, 74, 28, 75, 48, 56, 43)));
        }
    }
}

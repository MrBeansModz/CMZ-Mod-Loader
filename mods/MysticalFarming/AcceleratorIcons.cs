using System;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A framed stone block with a glowing gem and arrows pointing up, with one gold stud per tier.</summary>
        public static Color[] Accelerator(int tierIndex)
        {
            Color c = Farm.TierColors[tierIndex];
            Color[] top = AcceleratorFace(c, true), side = AcceleratorFace(c, false);

            Color[] big = new Color[Grid * Grid];
            IconPainter outline = new IconPainter();
            outline.Add(Polygon(50, 16, 91, 36, 91, 77, 50, 97, 9, 77, 9, 36), 0, 1, 1, delegate { });
            outline.Studs(50, 8, 15, 5, tierIndex + 1);     // on top, because the game writes the count at the bottom
            Color[] under = outline.Render();
            for (int py = 0; py < Grid; py++)
                for (int px = 0; px < Grid; px++)
                {
                    float x = (px + 0.5f) * Step - 50, y = (py + 0.5f) * Step - 13;
                    // Which face is here, and where on it: x is -41 to 41, a side is 41 high and slants by 20.
                    float a = x / 41, down;
                    Color k = Color.Transparent;
                    if (Math.Abs(a) <= 1)
                    {
                        float u = (a + (y - 23) / 20) / 2 + 0.5f, v = ((y - 23) / 20 - a) / 2 + 0.5f;
                        if (u >= 0 && u <= 1 && v >= 0 && v <= 1) k = Shaded(Pick(top, u, v), 1.16f);
                        else if (a < 0 && (down = (y - 43 - 20 * a) / 41) >= 0 && down <= 1) k = Shaded(Pick(side, a + 1, down), 0.92f);
                        else if (a >= 0 && (down = (y - 43 + 20 * a) / 41) >= 0 && down <= 1) k = Shaded(Pick(side, a, down), 0.62f);
                    }
                    big[py * Grid + px] = k;
                }
            Color[] block = Halve(big, Grid);
            for (int i = 0; i < block.Length; i++) block[i] = Over(block[i], under[i]);
            return block;
        }

        static Color Over(Color a, Color b)
        {
            float rest = 1 - a.A / 255f;
            return new Color((int)(a.R + b.R * rest), (int)(a.G + b.G * rest), (int)(a.B + b.B * rest), (int)(a.A + b.A * rest));
        }

        static Color Shaded(Color c, float light) { return new Color(Math.Min(255, (int)(c.R * light)), Math.Min(255, (int)(c.G * light)), Math.Min(255, (int)(c.B * light)), 255); }

        static Color Pick(Color[] px, float u, float v)
        {
            return px[Math.Min(Size - 1, (int)(v * Size)) * Size + Math.Min(Size - 1, (int)(u * Size))];
        }

        /// <summary>The grain of the stone and the way to the next crack, at every spot. It is the same on all sides of all tiers.</summary>
        static Lazy<Vector2[]> Stone = NewStone();

        static Lazy<Vector2[]> NewStone()
        {
            return new Lazy<Vector2[]>(delegate
            {
                Vector2[] all = new Vector2[Grid * Grid];
                for (int i = 0; i < all.Length; i++)
                {
                    float x = (i % Grid + 0.5f) * Step, y = (i / Grid + 0.5f) * Step, n = Noise.Fractal(x * 0.09f, y * 0.09f, 9, 61, 5), edge, middle, id;
                    Noise.Cells(x * 0.045f + n * 0.7f, y * 0.045f, 16, 63, out edge, out middle, out id);
                    all[i] = new Vector2(n, edge);
                }
                return all;
            });
        }

        /// <summary>One side of the block, seen straight on.</summary>
        static Color[] AcceleratorFace(Color c, bool top)
        {
            IconPainter p = new IconPainter();
            Vector3 glow = V(c);
            Finish stone = delegate(float x, float y, ref Spot s)
            {
                Vector2 grain = Stone.Value[(int)(y / Step) * Grid + (int)(x / Step)];
                float n = grain.X, edge = grain.Y;
                s.Color = new Vector3(0.34f, 0.36f, 0.42f) * (0.55f + 0.9f * n);
                s.Height += (n - 0.5f) * 3;
                if (edge < 0.05f && n > 0.45f) { s.Height -= 1.5f; s.Color *= 0.5f; }
                s.Gloss = 0.3f;
            };
            p.Add(Box(50, 50, 51, 51, 0), 0, 0, 1, stone);
            p.Engrave(glow, top);
            // The frame, with a bolt in each corner and a light half way along each side.
            p.Add(Cut(Box(50, 50, 51, 51, 0), Box(50, 50, 37, 37, 3)), 1, 8, 3, delegate(float x, float y, ref Spot s) { stone(x, y, ref s); s.Color *= 1.55f; });
            for (int i = 0; i < 4; i++)
            {
                float dx = (i & 1) == 0 ? -1 : 1, dy = i < 2 ? -1 : 1;
                p.Add(Circle(50 + 43 * dx, 50 + 43 * dy, 4.5f), 8, 4, 4.5f, Steel(Gold));
                float mx = i < 2 ? 50 : 50 + 43 * dx, my = i < 2 ? 50 + 43 * dx : 50;
                p.Add(Box(mx, my, 6, 6, 1), 6, 2, 2, delegate(float x, float y, ref Spot s) { s.Color = glow; s.Glow = 0.75f; s.Gloss = 0.8f; });
            }
            float cy = top ? 50 : 38, r = top ? 18 : 15;
            p.Add(Circle(50, cy, r + 5), 2, 7, 4, Steel(Gold));
            p.Add(Circle(50, cy, r), 5, 8, r, delegate(float x, float y, ref Spot s)
            {
                double turn = Math.Atan2(y - cy, x - 50);
                float part = (float)Math.Cos((Math.Floor(turn / (Math.PI / 4)) + 0.5) * Math.PI / 4 + 2.3), far = Length(x - 50, y - cy) / r;
                s.Color = far < 0.5f ? glow * 0.7f + new Vector3(0.45f) : glow * (0.75f + 0.35f * part) + new Vector3(0.10f + 0.10f * part);
                s.Glow = far < 0.5f ? 0.7f : 0.35f;
                s.Gloss = 1;
            });
            return p.Render();
        }

        /// <summary>Glowing lines cut into the plate: arrows on a side, a cross on the top.</summary>
        void Engrave(Vector3 glow, bool top)
        {
            Shape lines = top
                ? Union(Capsule(17, 17, 83, 83, 2), Capsule(83, 17, 17, 83, 2))
                : Union(Union(Capsule(50, 60, 32, 72, 2.8f), Capsule(50, 60, 68, 72, 2.8f)), Union(Capsule(50, 72, 32, 84, 2.8f), Capsule(50, 72, 68, 84, 2.8f)));
            Change(delegate(float x, float y) { return lines(x, y) - 1.5f; }, delegate(float x, float y, ref Spot s) { s.Height -= 3; s.Color *= 0.3f; });
            Change(lines, delegate(float x, float y, ref Spot s) { s.Color = glow + new Vector3(0.12f); s.Glow = 0.8f; s.Gloss = 0; });
        }
    }
}

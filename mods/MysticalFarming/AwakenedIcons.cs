using System;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        static readonly Vector3 Rose = new Vector3(1.0f, 0.34f, 0.62f), Honey = new Vector3(1.0f, 0.76f, 0.32f);

        /// <summary>The metal of a tier: plain colored steel, or for the awakened one rose and gold that flow into each other.</summary>
        static Finish Metal(Color tier, float light = 1)
        {
            if (tier != Farm.TierColors[Farm.AwakenedTier]) return Steel(light == 1 ? tier : new Color((int)(tier.R * light), (int)(tier.G * light), (int)(tier.B * light)));
            Finish steel = Steel(tier);
            return delegate(float x, float y, ref Spot s)
            {
                steel(x, y, ref s);
                float bend = Noise.Fractal(x * 0.05f, y * 0.05f, 16, 211, 3);
                float wave = 0.5f + 0.5f * (float)Math.Sin((x + y) * 0.085f + bend * 7);
                s.Color = Vector3.Lerp(Rose, Honey, Smooth(0.15f, 0.85f, wave)) * (light * (0.72f + 0.40f * Noise.Fractal(x * 0.11f, y * 0.11f, 11, 5, 4)));
                s.Glow = 0.16f * light;
                s.Gloss = 0.9f;
            };
        }

        /// <summary>A swirl of glittering grains that rises from a small heap.</summary>
        public static Color[] CognizantDust()
        {
            IconPainter p = new IconPainter();
            Finish dust = delegate(float x, float y, ref Spot s)
            {
                float edge, middle, id;
                Noise.Cells(x * 0.24f, y * 0.24f, 32, 221, out edge, out middle, out id);
                s.Color = Vector3.Lerp(Rose * 0.75f, Honey, id) * (0.65f + 0.45f * id);
                s.Height += 2.2f * (1 - middle);
                s.Gloss = 0.6f;
                s.Glow = 0.10f;
                if (id > 0.80f) { s.Color = new Vector3(1, 0.95f, 0.80f); s.Glow = 0.55f; }
            };
            p.Add(Union(Ellipse(50, 80, 42, 14, 0), Polygon(20, 78, 42, 48, 57, 47, 80, 78)), 0, 20, 24, dust);
            // The grains get smaller on their way up and around.
            for (int i = 0; i < 17; i++)
            {
                float t = i / 16f, turn = t * 7.2f + 0.6f, wide = 30 - 17 * t;
                p.Add(Circle(50 + wide * (float)Math.Cos(turn), 58 - 50 * t + 5 * (float)Math.Sin(turn), 5.2f - 2.7f * t), 10, 5, 5, dust);
            }
            return p.Render();
        }

        /// <summary>The Soulium Dagger with a wider blade of rose and gold, and two soul stones for its two jars.</summary>
        public static Color[] AwakenedDagger()
        {
            IconPainter p = new IconPainter();
            const float turn = 0.7854f;
            Finish metal = Metal(Farm.TierColors[Farm.AwakenedTier]), soul = Plain(Farm.SoulColor, 0.35f, 0.95f);
            p.Add(Turned(Box(0, 40, 4.5f, 14, 2.5f), 50, 50, turn), 0, 7, 5, Plain(new Color(62, 44, 74), 0, 0.3f));
            p.Add(Turned(Polygon(5, -62, 13, -38, 12, -22, 17, -14, 11, 2, 9, 24, -9, 24, -11, 2, -15, -8, -9, -20, -8, -36), 50, 50, turn), 2, 8, 8, metal);
            p.Add(Turned(Lens(1, -14, 54, 7, 0), 50, 50, turn), 9, 3, 3, Plain(Farm.SoulColor, 0.7f, 0.9f));
            p.Add(Turned(Lens(0, 25, 52, 13, 1.5708f), 50, 50, turn), 8, 6, 5, Metal(Farm.TierColors[Farm.AwakenedTier], 0.75f));
            p.Add(Turned(Circle(-16, 25, 5), 50, 50, turn), 14, 5, 5, soul);
            p.Add(Turned(Circle(16, 25, 5), 50, 50, turn), 14, 5, 5, soul);
            p.Add(Turned(Circle(0, 56, 6), 50, 50, turn), 5, 6, 6, metal);
            return p.Render();
        }

        /// <summary>A dragon's egg: overlapping scales with tips of rose and gold.</summary>
        public static Color[] DragonEssence()
        {
            IconPainter p = new IconPainter();
            Vector3 hide = new Vector3(0.30f, 0.08f, 0.46f);
            // Narrower towards the top.
            Shape egg = delegate(float x, float y) { float w = y < 58 ? 1 + (58 - y) * 0.0062f : 1, dx = (x - 50) * w / 36, dy = (y - 58) / (y < 58 ? 50 : 38); return (Length(dx, dy) - 1) * 36; };
            p.Add(egg, 0, 26, 34, delegate(float x, float y, ref Spot s) { s.Color = hide * 0.5f; });
            for (int row = 0; row < 8; row++)
            {
                float y = 10 + row * 12, across = 17;
                for (int k = -3; k <= 3; k++)
                {
                    float cx = 50 + (k + (row & 1) * 0.5f) * across, cy = y, pitch = across;
                    Shape scale = Lens(cx, cy, 27, 21, 0);
                    // Each row lies over the one above it, with its tip up; so the lower rows come later.
                    p.Change(delegate(float px, float py) { return Math.Max(scale(px, py), egg(px, py)); }, delegate(float px, float py, ref Spot s)
                    {
                        float tip = Clamp((cy + 13 - py) / 26), edge = -scale(px, py), ridge = Math.Abs(px - cx) / (pitch / 2);
                        float n = Noise.Fractal(px * 0.12f, py * 0.12f, 12, 231, 3);
                        s.Color = Vector3.Lerp(hide * (0.8f + 0.7f * n), Vector3.Lerp(Rose, Honey, Smooth(0.65f, 1, tip)), Smooth(0.45f, 0.95f, tip)) * (edge < 1.3f ? 0.55f : 1);
                        s.Height = 26 * (float)Math.Sqrt(Clamp(-egg(px, py) / 34 * (2 + egg(px, py) / 34))) + 6 * tip - 3 * ridge;
                        s.Gloss = 0.8f;
                        s.Glow = 0.10f + 0.25f * tip * tip;
                    });
                }
            }
            return p.Render();
        }

        // ---- shimmer ----

        public const int ShimmerFrames = 9;

        /// <summary>A finished icon with a warm glow around it and a few sparks; in the frames after the first a band of light runs over it.</summary>
        public static Color[][] Shimmering(Color[] icon)
        {
            // The glow: how much of the picture is close by.
            float[] solid = new float[Size * Size], near = new float[Size * Size];
            for (int i = 0; i < solid.Length; i++) solid[i] = icon[i].A / 255f;
            const int reach = 6;
            float[] weights = new float[(reach + 1) * (reach + 1)];
            for (int i = 0, dy = -reach; dy <= reach; dy += 2)
                for (int dx = -reach; dx <= reach; dx += 2) weights[i++] = Math.Max(0, 1 - Length(dx, dy) / (reach + 1f));
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float sum = 0, all = 0;
                    int n = 0;
                    for (int dy = -reach; dy <= reach; dy += 2)
                        for (int dx = -reach; dx <= reach; dx += 2)
                        {
                            float w = weights[n++];
                            all += w;
                            if (x + dx >= 0 && y + dy >= 0 && x + dx < Size && y + dy < Size) sum += w * solid[(y + dy) * Size + x + dx];
                        }
                    near[y * Size + x] = sum / all;
                }

            // The sparks sit where the picture is solid, away from each other.
            Vector2[] sparks = new Vector2[4];
            int found = 0;
            for (int i = 0; i < 400 && found < sparks.Length; i++)
            {
                Vector2 at = new Vector2(8 + Noise.Hash(i, 3, 241) * (Size - 16), 8 + Noise.Hash(i, 5, 241) * (Size - 16));
                bool good = solid[(int)at.Y * Size + (int)at.X] > 0.99f;
                for (int k = 0; k < found; k++) good &= Vector2.Distance(at, sparks[k]) > 34;
                if (good) sparks[found++] = at;
            }

            Color[][] frames = new Color[ShimmerFrames][];
            for (int f = 0; f < ShimmerFrames; f++)
            {
                Color[] o = frames[f] = new Color[icon.Length];
                float band = -30 + 250f * f / ShimmerFrames;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        int i = y * Size + x;
                        if (solid[i] == 0 && near[i] == 0) continue;        // stays empty
                        float light = 0;
                        float d = (x + 0.6f * y - band) / 13;
                        if (f > 0 && Math.Abs(d) < 5) { light = 0.62f * (float)Math.Exp(-d * d); }
                        for (int k = 0; k < found; k++)
                        {
                            float dx = Math.Abs(x + 0.5f - sparks[k].X), dy = Math.Abs(y + 0.5f - sparks[k].Y);
                            float size = (k == 0 ? 11 : 7) * (0.75f + 0.45f * (float)Math.Sin(f * MathHelper.TwoPi / ShimmerFrames + k * 1.7f));
                            if (dx >= size || dy >= size) continue;
                            // A star with four thin points and a round middle.
                            float star = Math.Max(0, 1 - (dx + dy + 5 * Math.Min(dx, dy)) / size) + 0.8f * Math.Max(0, 1 - Length(dx, dy) / (0.28f * size));
                            light = Math.Max(light, Math.Min(1, star * 1.5f));
                        }
                        Color c = icon[i];
                        Vector3 k3 = new Vector3(c.R, c.G, c.B) / 255f;
                        float a = solid[i], glow = (1 - a) * Math.Min(1, near[i] * 1.5f) * 0.75f;
                        k3 = Vector3.Lerp(k3, new Vector3(1.0f, 0.95f, 0.84f) * a, light);
                        k3 += Vector3.Lerp(Rose, Honey, (float)y / Size) * glow;       // colors are already multiplied by alpha
                        o[i] = new Color(new Vector4(Vector3.Clamp(k3, Vector3.Zero, Vector3.One), Math.Min(1, a + glow)));
                    }
            }
            return frames;
        }
    }
}

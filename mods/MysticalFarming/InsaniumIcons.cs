using System;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A nearly black orb that bursts with light, in a claw of gold.</summary>
        public static Color[] InsaniumEssence()
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(Insanium.Color), hot = new Vector3(0.62f, 0.92f, 1.0f);
            p.Add(Circle(50, 47, 38), 0, 32, 38, delegate(float x, float y, ref Spot s)
            {
                float bend = Noise.Fractal(x * 0.05f, y * 0.05f, 16, 231, 4), edge, middle, id;
                Noise.Cells(x * 0.045f + bend * 1.1f, y * 0.045f - bend * 0.9f, 16, 233, out edge, out middle, out id);
                float vein = (float)Math.Exp(-edge * edge * 260), haze = (float)Math.Exp(-edge * 7);
                s.Color = Vector3.Lerp(Vector3.Lerp(c * 0.16f, c * 1.05f, haze), hot, vein);
                s.Gloss = 0.95f;
                s.Glow = 0.10f + 0.35f * haze + 0.55f * vein;
            });
            Finish gold = Steel(Gold);
            p.Add(Polygon(24, 84, 36, 79, 64, 79, 76, 84, 70, 97, 30, 97), 12, 7, 6, gold);
            p.Add(Turned(Lens(0, 0, 42, 10, 0), 15, 68, -0.50f), 24, 6, 5, gold);
            p.Add(Turned(Lens(0, 0, 42, 10, 0), 85, 68, 0.50f), 24, 6, 5, gold);
            p.Add(Turned(Lens(0, 0, 34, 10, 0), 50, 74, 0), 34, 6, 5, gold);
            return p.Render();
        }

        /// <summary>A dark stone block with a crystal in its open middle.</summary>
        public static Color[] InsaniumCrux(Color color)
        {
            IconPainter p = new IconPainter();
            Finish stone = delegate(float x, float y, ref Spot s)
            {
                float n = Noise.Fractal(x * 0.10f, y * 0.10f, 10, 241, 4);
                s.Color = new Vector3(0.27f, 0.23f, 0.34f) * (0.55f + 0.85f * n);
                s.Height += 2.5f * (n - 0.5f);
                s.Gloss = 0.5f;
            };
            Shape outer = Polygon(50, 3, 90, 26, 90, 74, 50, 97, 10, 74, 10, 26), inner = Polygon(50, 24, 72, 37, 72, 63, 50, 76, 28, 63, 28, 37);
            Vector3 c = V(color);
            p.Add(inner, 0, 1, 1, delegate(float x, float y, ref Spot s) { s.Color = c * 0.30f; s.Glow = 0.5f; });
            p.Add(delegate(float x, float y) { return Math.Max(outer(x, y), -inner(x, y)); }, 6, 12, 8, stone);
            p.Add(Polygon(50, 12, 66, 38, 62, 70, 50, 88, 38, 70, 34, 38), 14, 16, 16, delegate(float x, float y, ref Spot s)
            {
                float side = x < 46 ? 1.25f : x < 55 ? 0.95f : 0.55f, cloud = Noise.Fractal(x * 0.08f, y * 0.05f, 16, 243, 4);
                s.Color = c * side * (0.75f + 0.5f * cloud) + new Vector3(x < 46 ? 0.22f : 0.05f);
                s.Gloss = 0.95f;
                s.Glow = 0.30f;
            });
            Finish gold = Steel(Gold);
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1 : 1, sy = i < 2 ? -1 : 1;
                p.Add(Turned(Box(0, 0, 9, 4, 2), 50 + sx * 27, 50 + sy * 29, sx * sy * 0.52f + (float)Math.PI / 2 * 0), 20, 6, 4, gold);
            }
            return p.Render();
        }

        /// <summary>One big scale over two others, ribbed, with a golden rim.</summary>
        public static Color[] InsaniumScale(Color color)
        {
            IconPainter p = new IconPainter();
            p.Scale(29, 55, 0.70f, -0.42f, 0, color);
            p.Scale(71, 55, 0.70f, 0.42f, 0, color);
            p.Scale(50, 50, 1, 0, 12, color);
            return p.Render();
        }

        void Scale(float x, float y, float size, float angle, float lift, Color color)
        {
            Vector3 c = V(color);
            Shape shape = Turned(Polygon(0, -46 * size, 17 * size, -32 * size, 28 * size, -8 * size, 26 * size, 16 * size, 13 * size, 36 * size, 0, 46 * size, -13 * size, 36 * size, -26 * size, 16 * size, -28 * size, -8 * size, -17 * size, -32 * size), x, y, angle);
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            Finish gold = Steel(Gold);
            Add(shape, lift, 12 * size, 16 * size, delegate(float px, float py, ref Spot s)
            {
                if (shape(px, py) > -4.2f * size) { gold(px, py, ref s); return; }
                float a = ((px - x) * cos + (py - y) * sin) / size, b = ((py - y) * cos - (px - x) * sin) / size;
                float rib = Math.Abs(a) * 0.9f - b * 0.30f + 40, n = Noise.Fractal(px * 0.12f, py * 0.12f, 12, 251, 4);
                rib = Math.Abs(rib / 8 - (float)Math.Floor(rib / 8) - 0.5f) * 2;
                s.Color = Vector3.Lerp(c * 0.42f, c * 1.15f + new Vector3(0.05f), 0.25f + 0.55f * rib + 0.35f * (n - 0.3f));
                if (Math.Abs(a) < 2.2f) s.Color += new Vector3(0.16f, 0.22f, 0.16f);
                s.Height += 2.2f * rib * size + (Math.Abs(a) < 3 ? 2.5f : 0);
                s.Gloss = 0.85f;
                s.Glow = 0.06f;
            });
        }

        /// <summary>A flame with a horned face in it.</summary>
        public static Color[] InsaniumSoul(Color color)
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(color);
            Finish fire = delegate(float x, float y, ref Spot s)
            {
                float bend = Noise.Fractal(x * 0.06f, y * 0.06f, 16, 261, 4), t = Clamp((92 - y) / 90 + 0.7f * (bend - 0.5f));
                s.Color = Vector3.Lerp(new Vector3(1.0f, 0.58f, 0.20f), Vector3.Lerp(c, c * 0.35f, Smooth(0.45f, 1, t)), Smooth(0, 0.45f, t));
                s.Gloss = 0.3f;
                s.Glow = 0.42f;
            };
            p.Add(Polygon(48, 2, 58, 18, 60, 32, 70, 20, 72, 8, 84, 28, 85, 48, 90, 44, 90, 64, 80, 84, 62, 96, 38, 96, 20, 84, 10, 64, 11, 42, 17, 48, 18, 26, 28, 10, 32, 26, 40, 32, 44, 18), 0, 20, 22, fire);
            Finish eye = Glowing(new Color(255, 246, 170)), dark = Plain(new Color(38, 6, 12), 0.2f, 0.2f);
            p.Add(Polygon(24, 48, 46, 60, 40, 71, 28, 66), 22, 1, 2, dark);
            p.Add(Polygon(76, 48, 54, 60, 60, 71, 72, 66), 22, 1, 2, dark);
            p.Add(Polygon(29, 54, 43, 62, 38, 67, 31, 63), 24, 2, 2, eye);
            p.Add(Polygon(71, 54, 57, 62, 62, 67, 69, 63), 24, 2, 2, eye);
            p.Add(Polygon(32, 78, 41, 82, 45, 78, 50, 83, 55, 78, 59, 82, 68, 78, 60, 90, 40, 90), 22, 1, 2, dark);
            return p.Render();
        }

        /// <summary>A star of eight cut points. Reborn = with a golden ring and white heart.</summary>
        public static Color[] InsaniumStar(Color color, bool reborn)
        {
            IconPainter p = new IconPainter();
            if (reborn) p.Add(Ring(50, 50, 37, 6), 0, 6, 3, Steel(Gold));
            p.StarShape(50, 50, 30, 0.785f, 4, color, 0.62f);
            p.StarShape(50, 50, 48, 0, 10, color, 1);
            p.Add(Circle(50, 50, reborn ? 10 : 8), 24, 8, 8, Glowing(reborn ? new Color(255, 255, 255) : new Color(255, 232, 130)));
            return p.Render();
        }

        /// <summary>Four points, each cut into a light and a dark half.</summary>
        void StarShape(float x, float y, float r, float turn, float lift, Color color, float light)
        {
            Vector3 c = V(color);
            float[] v = new float[16];
            for (int i = 0; i < 8; i++)
            {
                float a = turn + i * (float)Math.PI / 4, l = i % 2 == 0 ? r : r * 0.34f;
                v[i * 2] = x + l * (float)Math.Sin(a);
                v[i * 2 + 1] = y - l * (float)Math.Cos(a);
            }
            Add(Polygon(v), lift, 1, 1, delegate(float px, float py, ref Spot s)
            {
                double a = Math.Atan2(px - x, -(py - y)) - turn;
                double part = a / (Math.PI / 2);
                part -= Math.Floor(part);
                bool dark = part < 0.5;
                float far = Length(px - x, py - y) / r, cloud = Noise.Fractal(px * 0.09f, py * 0.09f, 9, 271, 3);
                s.Color = (dark ? c * 0.62f : c * 1.05f + new Vector3(0.20f)) * light * (0.75f + 0.45f * cloud) + new Vector3(0.28f, 0.22f, 0.10f) * Clamp(1 - far * 1.6f);
                s.Height += r * 0.5f * (1 - far);
                s.Gloss = 0.9f;
                s.Glow = 0.24f;
            });
        }

        /// <summary>On the seeds and the essence of the star crops.</summary>
        void InsaniumBadge(CropDef crop, float x, float y, float lift)
        {
            if (crop.Crux == Insanium.InfernalCruxId)
            {
                StarShape(x, y, 13, 0.785f, lift, crop.Color, 0.7f);
                StarShape(x, y, 20, 0, lift + 3, crop.Color, 1);
                Add(Circle(x, y, 4), lift + 12, 3, 4, Glowing(new Color(255, 236, 150)));
            }
            else Scale(x, y, 0.40f, 0, lift, crop.Color);
        }
    }
}

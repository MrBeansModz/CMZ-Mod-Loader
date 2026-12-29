using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A small heap of glittering dust.</summary>
        public static Color[] SouliumDust()
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(Farm.SoulColor);
            Finish dust = delegate(float x, float y, ref Spot s)
            {
                float edge, middle, id;
                CMZLoader.Noise.Cells(x * 0.24f, y * 0.24f, 32, 71, out edge, out middle, out id);
                s.Color = c * (0.45f + 0.75f * id);
                s.Height += 2.2f * (1 - middle);
                s.Gloss = 0.5f;
                if (id > 0.86f) { s.Color = Vector3.Lerp(c, Vector3.One, 0.65f); s.Glow = 0.5f; }
            };
            p.Add(Union(Ellipse(50, 74, 43, 18, 0), Polygon(18, 72, 44, 30, 58, 31, 82, 72)), 0, 22, 26, dust);
            p.Add(Circle(14, 60, 5), 0, 5, 5, dust);
            p.Add(Circle(80, 44, 4.5f), 0, 5, 5, dust);
            p.Add(Circle(28, 28, 3.5f), 0, 4, 4, dust);
            return p.Render();
        }

        /// <summary>A dark seed with a violet flame instead of a sprout.</summary>
        public static Color[] SouliumSeedBase()
        {
            IconPainter p = new IconPainter();
            p.Flame(50, 46, 40, 24, Farm.SoulColor, 4);
            p.Kernel(50, 68, 31, 0, 0, new Color(112, 82, 140), 1);
            return p.Render();
        }

        /// <summary>A round glass jar with a cork. Soul is null for an empty one.</summary>
        public static Color[] SoulJar(Color? soul)
        {
            IconPainter p = new IconPainter();
            Vector3 glass = new Vector3(0.62f, 0.74f, 0.82f), inside = soul == null ? glass * 0.55f : V(soul.Value) * 0.42f;
            Shape body = Union(Ellipse(50, 62, 36, 33, 0), Box(50, 32, 15, 14, 3));
            p.Add(body, 0, 24, 28, delegate(float x, float y, ref Spot s)
            {
                float rim = Smooth(-7, -1.5f, body(x, y));
                s.Color = Vector3.Lerp(inside, glass, rim);
                s.Gloss = 1;
                s.Glow = 0.05f;
            });
            if (soul != null) p.Flame(50, 86, 52, 32, soul.Value, 22);
            // Light on the glass.
            p.Add(Lens(28, 56, 26, 6, 0.35f), 34, 2, 3, Plain(new Color(240, 250, 255), 0.35f, 0.9f));
            p.Add(Box(50, 23, 19, 4, 3.5f), 16, 6, 5, Plain(new Color(170, 195, 210), 0.05f, 0.9f));
            p.Add(Polygon(37, 20, 39, 5, 61, 5, 63, 20), 12, 9, 7, Shaft());
            return p.Render();
        }

        /// <summary>A short curved blade with a glowing groove.</summary>
        public static Color[] SouliumDagger()
        {
            IconPainter p = new IconPainter();
            const float turn = 0.7854f;
            p.Add(Turned(Box(0, 38, 4.5f, 15, 2.5f), 50, 50, turn), 0, 7, 5, Plain(new Color(62, 44, 74), 0, 0.3f));
            p.Add(Turned(Polygon(4, -56, 10, -36, 11, 0, 8, 22, -8, 22, -9, 0, -6, -30), 50, 50, turn), 2, 8, 8, Steel(new Color(172, 150, 200)));
            p.Add(Turned(Lens(1, -10, 46, 6, 0), 50, 50, turn), 9, 3, 3, Plain(Farm.SoulColor, 0.6f, 0.9f));
            p.Add(Turned(Lens(0, 23, 40, 11, 1.5708f), 50, 50, turn), 8, 6, 5, Steel(new Color(110, 90, 130)));
            p.Add(Turned(Circle(0, 54, 6), 50, 50, turn), 5, 6, 6, Plain(Farm.SoulColor, 0.35f, 0.95f));
            return p.Render();
        }

        /// <summary>A flame standing on (x, y): wide at the bottom, with a bright core.</summary>
        void Flame(float x, float y, float height, float width, Color color, float lift)
        {
            Vector3 c = V(color);
            Shape big = Union(Circle(x, y - width / 2, width / 2), Lens(x + width * 0.12f, y - height * 0.52f, height * 0.98f, width * 0.86f, 0.12f));
            Add(big, lift, 7, 9, delegate(float px, float py, ref Spot s)
            {
                float n = CMZLoader.Noise.Fractal(px * 0.09f, py * 0.05f, 16, 81, 4);
                float core = Smooth(0, width * 0.42f, -big(px, py));
                s.Color = Vector3.Lerp(c * (0.6f + 0.5f * n), Vector3.Lerp(c, Vector3.One, 0.75f), core);
                s.Glow = 0.35f + 0.4f * core;
            });
        }
    }
}

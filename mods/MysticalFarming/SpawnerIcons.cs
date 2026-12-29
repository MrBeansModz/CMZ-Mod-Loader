using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A soul flame behind the bars of a dark cage.</summary>
        public static Color[] SouliumSpawner()
        {
            IconPainter p = new IconPainter();
            Finish iron = Steel(new Color(92, 94, 116)), bright = Steel(new Color(176, 172, 200));
            Shape gem = Polygon(50, -5, 55, 0, 50, 5, 45, 0);
            p.Add(Cut(Ellipse(50, 28, 34, 21, 0), Union(Ellipse(50, 30, 28, 16, 0), Box(50, 45, 40, 15, 0))), 0, 5, 4, iron);
            p.SoulFire(50, 80, 46, 2);
            foreach (int x in new[] { 33, 50, 67 }) p.Add(Capsule(x, 34, x, 80, 1.9f), 12, 4, 1.9f, iron);
            foreach (int x in new[] { 17, 83 })
            {
                p.Add(Box(x, 56, 5, 26, 2), 12, 7, 5, iron);
                p.Add(Box(x, 56, 6.5f, 2.5f, 1), 17, 4, 2, bright);
                p.Add(Polygon(x - 5, 26, x, 12, x + 5, 26), 10, 6, 4, bright);
            }
            p.Add(Box(50, 31, 41, 5.5f, 2), 16, 6, 5, iron);
            p.Add(Box(50, 84, 41, 5.5f, 2), 16, 6, 5, iron);
            p.Add(Box(50, 93, 46, 4.5f, 2), 18, 6, 4, iron);
            p.Add(Polygon(43, 13, 50, 0, 57, 13, 50, 17), 8, 7, 5, bright);
            foreach (int y in new[] { 31, 84 })
                p.Add(delegate(float px, float py) { return gem(px, py - y); }, 24, 3, 3, Plain(Farm.SoulColor, 0.1f, 0.9f));
            return p.Render();
        }

        /// <summary>A violet crystal between four claws, inside a gold ring.</summary>
        public static Color[] MonsterWard()
        {
            IconPainter p = new IconPainter();
            Finish stone = Plain(new Color(94, 84, 122), 0.5f, 0.2f), horn = Steel(new Color(66, 64, 86)), gold = Steel(Gold);
            Shape ring = Cut(Ellipse(50, 38, 35, 16, -0.25f), Ellipse(50, 38, 30, 11.5f, -0.25f));
            p.Add(ring, 0, 4, 2.5f, gold);
            p.Crystal(50, 72, 68, 27, 0, 8, Farm.SoulColor);
            // The near half of the ring runs in front of the crystal.
            p.Add(delegate(float x, float y) { return Math.Max(ring(x, y), 38 + (x - 50) * 0.25f - y); }, 26, 4, 2.5f, gold);
            foreach (int side in new[] { -1, 1 })
            {
                float s = side;
                p.Add(Union(Polygon(50 + s * 30, 86, 50 + s * 47, 54, 50 + s * 42, 50, 50 + s * 20, 82), Polygon(50 + s * 47, 56, 50 + s * 46, 32, 50 + s * 35, 18, 50 + s * 39, 34, 50 + s * 38, 54)), 12, 7, 6, horn);
                p.Add(Polygon(50 + s * 44.5f, 29, 50 + s * 26, 12, 50 + s * 38.5f, 32), 18, 5, 4, gold);
                p.Add(Turned(Box(0, 0, 7, 2.6f, 1), 50 + s * 40, 62, s * 0.9f), 19, 4, 2.5f, gold);
            }
            p.Add(Polygon(26, 74, 74, 74, 84, 88, 16, 88), 16, 9, 8, stone);
            p.Add(Box(50, 78, 25, 2.2f, 1), 24, 3, 2, gold);
            p.Add(Box(50, 92, 44, 5.5f, 2.5f), 20, 7, 5, stone);
            foreach (int x in new[] { 26, 50, 74 }) p.Add(Turned(Box(0, 0, 3, 3, 0.5f), x, 92, 0.7854f), 27, 2, 2, Plain(Farm.SoulColor, 0.5f, 0.9f));
            return p.Render();
        }

        /// <summary>A flame of soul in a gold setting, on a cord.</summary>
        public static Color[] SoulCharm()
        {
            IconPainter p = new IconPainter();
            Finish gold = Steel(Gold);
            p.Add(Cut(Ellipse(50, 26, 27, 24, 0), Ellipse(50, 25, 23, 20.5f, 0)), 0, 4, 2, Plain(new Color(112, 76, 50), 0.6f, 0.1f));
            p.Add(Ring(50, 38, 7, 4), 8, 5, 2, gold);
            p.Add(Polygon(50, 36, 78, 54, 73, 82, 50, 99, 27, 82, 22, 54), 6, 9, 8, gold);
            p.Add(Polygon(50, 45, 70, 58, 66, 79, 50, 90, 34, 79, 30, 58), 12, 3, 3, Plain(new Color(38, 28, 54), 0.4f, 0.8f));
            p.SoulFire(50, 88, 38, 14);
            foreach (int side in new[] { -1, 1 }) p.Add(Circle(50 + side * 25, 55, 4), 15, 5, 4, Plain(new Color(196, 140, 245), 0.4f, 1));
            return p.Render();
        }

        /// <summary>A flame standing on (x, y) with five tongues around a bright heart.</summary>
        void SoulFire(float x, float y, float height, float lift)
        {
            float h = height;
            Color deep = new Color(112, 44, 190), pale = new Color(240, 214, 255);
            Shape outer = Union(Union(Lens(x - h * 0.21f, y - h * 0.33f, h * 0.68f, h * 0.27f, -0.22f), Lens(x + h * 0.21f, y - h * 0.38f, h * 0.76f, h * 0.27f, 0.20f)),
                Union(Lens(x + h * 0.02f, y - h * 0.52f, h * 1.04f, h * 0.40f, 0.05f), Circle(x, y - h * 0.22f, h * 0.24f)));
            Add(outer, lift, 4, 5, Plain(deep, 0.4f, 0.4f));
            Add(Union(Lens(x + h * 0.02f, y - h * 0.42f, h * 0.76f, h * 0.28f, 0.05f), Circle(x, y - h * 0.20f, h * 0.17f)), lift + 3, 4, 5, Glowing(Farm.SoulColor, 0.5f));
            Add(Lens(x, y - h * 0.27f, h * 0.44f, h * 0.17f, 0), lift + 6, 3, 4, Glowing(pale, 0.5f));
        }

        static Finish Glowing(Color color, float glow)
        {
            Finish plain = Plain(color, 0.3f, 0.5f);
            return delegate(float x, float y, ref Spot s) { plain(x, y, ref s); s.Glow = glow; };
        }

        /// <summary>Light gray iron with scratches, for the devices: the color comes from their models.</summary>
        internal static Color[] DeviceSkin()
        {
            const int size = 256;
            Color[] o = new Color[size * size];
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size, y = (py + 0.5f) / size;
                    float n = CMZLoader.Noise.Fractal(x * 22, y * 22, 22, 191, 4), fine = CMZLoader.Noise.Fractal(x * 70, y * 9, 70, 193, 2);
                    o[py * size + px] = new Color(new Vector3(0.62f + 0.36f * n + 0.16f * (fine - 0.5f)));
                }
            return o;
        }
    }
}

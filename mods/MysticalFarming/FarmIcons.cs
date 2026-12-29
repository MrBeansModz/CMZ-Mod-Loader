using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A soft green orb with a sprout growing out of it.</summary>
        public static Color[] FertilizedEssence()
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(new Color(176, 150, 70));
            p.Add(Circle(50, 62, 32), 0, 28, 32, delegate(float x, float y, ref Spot s)
            {
                float bend = CMZLoader.Noise.Fractal(x * 0.05f, y * 0.05f, 16, 3, 4);
                float swirl = Smooth(0.30f, 0.72f, CMZLoader.Noise.Fractal(x * 0.05f + bend * 2.6f, y * 0.05f - bend * 2, 16, 23, 4));
                s.Color = Vector3.Lerp(c * 0.55f, new Vector3(0.62f, 0.86f, 0.36f), swirl);
                s.Gloss = 0.8f;
                s.Glow = 0.08f + 0.30f * swirl;
            });
            p.Leaf(50, 38, 38, 20, -0.75f, 24);
            p.Leaf(50, 38, 42, 22, 0.70f, 27);
            return p.Render();
        }

        /// <summary>A round can with a long spout, a handle on top and drops falling from its rose.</summary>
        public static Color[] WateringCan(Color tier)
        {
            IconPainter p = new IconPainter();
            Finish metal = Metal(tier), iron = Steel(new Color(150, 154, 164)), water = Plain(new Color(80, 170, 240), 0.2f, 0.95f);
            p.Add(Ring(66, 42, 25, 5), 0, 5, 5, iron);
            p.Add(Polygon(42, 76, 14, 34, 21, 29, 48, 58), 4, 7, 6, metal);
            p.Add(Turned(Box(0, 0, 10, 4, 2), 18, 32, -0.75f), 10, 6, 4, iron);
            p.Add(Polygon(40, 46, 88, 46, 94, 92, 34, 92), 8, 20, 22, metal);
            p.Add(Box(64, 47, 26, 4, 3), 22, 6, 4, iron);
            p.Add(Box(64, 90, 32, 4, 3), 22, 6, 4, iron);
            p.Add(Lens(8, 52, 15, 8, 0.1f), 2, 4, 4, water);
            p.Add(Lens(18, 66, 15, 8, 0.1f), 2, 4, 4, water);
            p.Add(Lens(7, 80, 15, 8, 0.1f), 2, 4, 4, water);
            return p.Render();
        }

        /// <summary>A long curved blade on a wooden shaft.</summary>
        public static Color[] Scythe(Color tier)
        {
            IconPainter p = new IconPainter();
            p.Add(Capsule(80, 16, 32, 94, 4), 0, 6, 4, Shaft());
            p.Add(Capsule(58, 52, 70, 58, 3), 4, 6, 3, Plain(new Color(70, 52, 40), 0.3f, 0));
            // A big circle with a second one taken out of it leaves a crescent.
            Shape outer = Circle(56, 58, 52), inner = Circle(62, 74, 56);
            Shape blade = delegate(float x, float y) { return System.Math.Max(System.Math.Max(outer(x, y), -inner(x, y)), x - 84); };
            p.Add(blade, 8, 6, 7, Metal(tier));
            p.Add(Turned(Box(0, 0, 6, 7, 2.5f), 79, 18, 0.55f), 14, 6, 4, Steel(new Color(150, 154, 164)));
            return p.Render();
        }

        static Finish Shaft()
        {
            Vector3 wood = new Vector3(0.50f, 0.32f, 0.17f);
            return delegate(float x, float y, ref Spot s)
            {
                s.Color = wood * (0.65f + 0.7f * CMZLoader.Noise.Fractal(x * 0.3f + y * 0.18f, y * 0.04f, 32, 61, 4));
            };
        }

        /// <summary>Two pale crystals side by side.</summary>
        public static Color[] ProsperityShard()
        {
            IconPainter p = new IconPainter();
            Finish glass = Plain(new Color(185, 225, 235), 0.25f, 0.95f);
            p.Add(Polygon(58, 52, 74, 30, 88, 48, 82, 88, 62, 90), 0, 14, 14, glass);
            p.Add(Polygon(16, 50, 38, 5, 60, 36, 56, 88, 28, 95), 6, 18, 20, glass);
            return p.Render();
        }

        /// <summary>A cast bar seen from the front corner: a bright top and a darker front.</summary>
        public static Color[] Ingot(Color tier)
        {
            IconPainter p = new IconPainter();
            p.Add(Polygon(12, 52, 68, 52, 77, 80, 4, 80), 0, 6, 8, Metal(tier, 0.7f));
            p.Add(Polygon(68, 52, 85, 31, 97, 55, 77, 80), 0, 6, 8, Metal(tier, 0.5f));
            p.Add(Polygon(12, 52, 33, 31, 85, 31, 68, 52), 6, 5, 6, Metal(tier));
            return p.Render();
        }

        /// <summary>Kinds as in Farm.ToolKinds. All of them stand from the lower left to the upper right.</summary>
        public static Color[] EssenceTool(int kind, Color tier)
        {
            IconPainter p = new IconPainter();
            Finish metal = Metal(tier), grey = Steel(new Color(150, 154, 164));
            const float turn = 0.7854f;
            // Drawn upright around (0, 0), then turned.
            if (kind == 3)
            {
                p.Add(Turned(Box(0, 45, 4, 12, 2), 50, 50, turn), 0, 6, 5, Shaft());
                p.Add(Turned(Polygon(0, -62, 8, -48, 7.5f, 28, -7.5f, 28, -8, -48), 50, 50, turn), 2, 8, 8, metal);
                p.Add(Turned(Box(0, 30, 18, 4, 2), 50, 50, turn), 8, 5, 5, grey);
                p.Add(Turned(Circle(0, 58, 5.5f), 50, 50, turn), 4, 5, 5, metal);
                return p.Render();
            }
            p.Add(Turned(Box(0, 8, 4, 54, 2.5f), 50, 50, turn), 0, 6, 5, Shaft());
            if (kind == 0)
            {
                Shape outer = Circle(0, 14, 58), inner = Circle(0, 28, 62);
                Shape head = delegate(float x, float y) { return System.Math.Max(outer(x, y), -inner(x, y)); };
                p.Add(Turned(head, 50, 50, turn), 8, 6, 7, metal);
                p.Add(Turned(Box(0, -39, 7, 7, 2), 50, 50, turn), 14, 5, 4, grey);
            }
            else if (kind == 1)
            {
                p.Add(Turned(Polygon(0, -58, 12, -47, 15, -16, 9, -9, -9, -9, -15, -16, -12, -47), 50, 50, turn), 8, 8, 8, metal);
                p.Add(Turned(Box(0, -8, 6.5f, 6, 2.5f), 50, 50, turn), 14, 5, 4, grey);
            }
            else
            {
                p.Add(Turned(Polygon(-2, -32, -14, -37, -25, -39, -31, -26, -31, -12, -25, 1, -14, -6, -2, -13), 50, 50, turn), 8, 7, 8, metal);
                p.Add(Turned(Box(1, -23, 8, 11, 2.5f), 50, 50, turn), 14, 5, 5, grey);
            }
            return p.Render();
        }

        static Shape Ring(float cx, float cy, float r, float thick)
        {
            return delegate(float x, float y) { return System.Math.Abs(Length(x - cx, y - cy) - r) - thick / 2; };
        }
    }
}

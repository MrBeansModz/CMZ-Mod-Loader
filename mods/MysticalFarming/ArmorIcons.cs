using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>Armor icons: worn plates in the tier's color with gold trim, a gem, and one gold stud per tier.</summary>
    public sealed partial class IconPainter
    {
        public static Color[] ArmorPiece(int tierIndex, int piece) { return ArmorPiece(Farm.TierColors[tierIndex], tierIndex + 1, piece); }

        /// <summary>Pale crystals that grow out of the awakened pieces: x, y, angle and length of each. The gold studs are three there.</summary>
        static readonly float[][] Growths =
        {
            new[] { 24, 21, -0.62f, 27, 76, 21, 0.62f, 27, 13, 38, -1.05f, 19, 87, 38, 1.05f, 19 },
            new[] { 17, 17, -0.45f, 28, 83, 17, 0.45f, 28, 9, 27, -1.0f, 19, 91, 27, 1.0f, 19 },
            new[] { 19, 40, -0.6f, 25, 81, 40, 0.6f, 25, 21, 62, -0.7f, 18, 79, 62, 0.7f, 18 },
            new[] { 11, 45, -0.45f, 27, 76, 24, 0.7f, 26, 66, 9, 0.15f, 14 }
        };

        void Grow(Color c, int piece)
        {
            float[] g = Growths[piece];
            Color pale = Color.Lerp(c, Color.White, 0.45f);
            for (int i = 0; i < g.Length; i += 4)
            {
                float h = g[i + 3] / 2, w = h * 0.42f;
                Add(Turned(Polygon(0, -h, w, -h * 0.35f, w * 0.75f, h, -w * 0.75f, h, -w, -h * 0.35f), g[i], g[i + 1], g[i + 2]), 16, 9, w, Gem(pale, g[i], g[i + 1], h));
            }
        }

        /// <summary>The plain gray shape shown in an empty slot.</summary>
        public static Color[] ArmorGhost(int piece) { return ArmorPiece(new Color(165, 167, 175), 0, piece); }

        static Color[] ArmorPiece(Color c, int studs, int piece)
        {
            IconPainter p = new IconPainter();
            bool awakened = studs > Farm.BasicTiers;
            if (awakened) studs = 3;
            switch (piece)
            {
                case 0: p.Helmet(c, studs); break;
                case 1: p.Chestplate(c, studs); break;
                case 2: p.Leggings(c, studs); break;
                default: p.Boots(c, studs); break;
            }
            if (awakened) p.Grow(c, piece);
            return p.Render();
        }

        /// <summary>A white rounded square, or only its outline, for drawing boxes of any size. 32 x 32.</summary>
        public static Color[] RoundBox(bool outline)
        {
            Shape box = Box(50, 50, 50, 50, 37.5f);
            if (outline) box = Cut(box, Box(50, 50, 42, 42, 29.5f));
            Color[] px = new Color[Size * Size];
            const float unit = 100f / Size;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    px[y * Size + x] = Color.White * Clamp(0.5f - box((x + 0.5f) * unit, (y + 0.5f) * unit) / unit);
            return Halve(Halve(px, Size), Size / 2);
        }

        /// <summary>The gray shape for empty slots has no gold on it.</summary>
        static Finish Trim(int studs) { return Steel(studs > 0 ? Gold : new Color(205, 207, 215)); }

        /// <summary>A plate with a raised rim.</summary>
        void Rimmed(Shape shape, float lift, float rise, float bevel, float rim, Color c, int studs)
        {
            Add(shape, lift, rise, bevel, Steel(c));
            Finish gold = Trim(studs);
            Change(delegate(float x, float y) { return Math.Max(shape(x, y), -shape(x, y) - rim); }, delegate(float x, float y, ref Spot s)
            {
                s.Height += 2.5f;
                gold(x, y, ref s);
            });
        }

        void Jewel(float x, float y, float r, Color c, int studs)
        {
            float lift = HeightAt(x, y);
            Shape setting = Diamond(x, y, r + 2.8f);
            Add(setting, lift, 3.5f, 2, Trim(studs));
            if (studs > 0) Add(Diamond(x, y, r), lift + 2, r * 0.8f, r * 0.75f, Gem(c, x, y, r));
        }

        static Shape Diamond(float x, float y, float r) { return delegate(float px, float py) { return (Math.Abs(px - x) * 1.2f + Math.Abs(py - y) - r) * 0.7f; }; }

        void Helmet(Color c, int studs)
        {
            Shape shell = Union(Ellipse(50, 47, 37, 37, 0), Polygon(13, 47, 87, 47, 83, 92, 62, 97, 38, 97, 17, 92));
            Rimmed(shell, 0, 24, 30, 0, c, studs);
            // The crest, and the seams of the cheek plates.
            Add(Box(50, 23, 4.5f, 17, 4), 22, 6, 4.5f, Trim(studs));
            Groove(Union(Capsule(29, 72, 31, 95, 0.9f), Capsule(71, 72, 69, 95, 0.9f)), 2);
            // The opening for the eyes and mouth.
            Shape opening = Union(Box(50, 61, 27, 7, 4), Polygon(43, 61, 57, 61, 60, 98, 40, 98));
            Change(delegate(float x, float y) { return opening(x, y) - 3; }, delegate(float x, float y, ref Spot s) { s.Height += 2; s.Color *= 0.55f; });
            Change(opening, delegate(float x, float y, ref Spot s) { s.Height = 2; s.Color = new Vector3(0.05f, 0.05f, 0.07f); s.Metal = 0; s.Gloss = 0; });
            Add(Both(shell, Box(50, 46, 40, 6.5f, 0)), 16, 9, 6, Trim(studs));
            Jewel(50, 32, 8, c, studs);
            Studs(50, 46, 13, 4.2f, studs);
        }

        void Chestplate(Color c, int studs)
        {
            Shape torso = Cut(Polygon(27, 13, 73, 13, 81, 44, 75, 94, 25, 94, 19, 44), Ellipse(50, 11, 15, 14, 0));
            Rimmed(torso, 0, 14, 16, 3.2f, c, studs);
            // Chest plates over the belly.
            Change(Both(torso, Union(Ellipse(35.5f, 42, 15.5f, 15, 0.1f), Ellipse(64.5f, 42, 15.5f, 15, -0.1f))), delegate(float x, float y, ref Spot s)
            {
                float dx = (Math.Abs(x - 50) - 14.5f) / 16, dy = (y - 42) / 15.5f;
                s.Height += 9 * (float)Math.Sqrt(Math.Max(0, 1 - dx * dx - dy * dy));
            });
            for (int i = 0; i < 2; i++) Groove(Union(Capsule(27, 60 + i * 8, 50, 63 + i * 8, 0.9f), Capsule(50, 63 + i * 8, 73, 60 + i * 8, 0.9f)), 3);
            Rimmed(Ellipse(18, 28, 16, 15, -0.35f), 10, 14, 13, 3, c, studs);
            Rimmed(Ellipse(82, 28, 16, 15, 0.35f), 10, 14, 13, 3, c, studs);
            Jewel(50, 42, 9, c, studs);
            Add(Box(50, 84, 28, 7, 2), 14, 6, 5, Plain(new Color(84, 56, 36), 0.6f, 0.3f));
            Studs(50, 84, 11, 4.2f, studs);
        }

        void Leggings(Color c, int studs)
        {
            Rimmed(Polygon(22, 18, 52, 18, 47, 95, 24, 95), 0, 13, 13, 2.6f, c, studs);
            Rimmed(Polygon(48, 18, 78, 18, 76, 95, 53, 95), 0, 13, 13, 2.6f, c, studs);
            Groove(Union(Union(Capsule(26, 78, 46, 80, 0.9f), Capsule(74, 78, 54, 80, 0.9f)), Union(Capsule(26, 40, 48, 44, 0.9f), Capsule(74, 40, 52, 44, 0.9f))), 3);
            Rimmed(Ellipse(35.5f, 60, 11, 10.5f, 0), 11, 9, 9, 2.6f, c, studs);
            Rimmed(Ellipse(64.5f, 60, 11, 10.5f, 0), 11, 9, 9, 2.6f, c, studs);
            Add(Box(50, 17, 31, 9, 3), 12, 7, 6, Plain(new Color(84, 56, 36), 0.6f, 0.3f));
            Studs(50, 17, 12, 4.2f, studs);
        }

        void Boots(Color c, int studs)
        {
            Boot(38, 3, 0, c, studs, false);
            Boot(4, 15, 16, c, studs, true);
        }

        /// <summary>One boot with its toe to the right. (x, y) is the top left corner.</summary>
        void Boot(float x, float y, float lift, Color c, int studs, bool front)
        {
            Rimmed(Polygon(x + 5, y + 12, x + 37, y + 12, x + 38, y + 44, x + 51, y + 50, x + 57, y + 61, x + 57, y + 70, x + 3, y + 70), lift, 15, 15, 0, c, studs);
            Groove(Union(Capsule(x + 39, y + 45, x + 34, y + 68, 0.9f), Capsule(x + 5, y + 46, x + 37, y + 46, 0.9f)), 3);
            Groove(Capsule(x + 48, y + 51, x + 45, y + 68, 0.9f), 3);
            Add(Box(x + 30, y + 72, 29, 5, 2), lift + 8, 5, 4, Plain(new Color(58, 42, 34), 0.6f, 0.2f));
            Add(Box(x + 21, y + 13, 20, 8, 3), lift + 13, 7, 6, Trim(studs));
            if (front) Jewel(x + 21, y + 33, 6.5f, c, studs);
            if (front && studs > 0) Studs(x + 21, y + 13, 7.4f, 3, studs);
        }

        static Shape Both(Shape a, Shape b) { return delegate(float x, float y) { return Math.Max(a(x, y), b(x, y)); }; }
        static Shape Cut(Shape a, Shape b) { return delegate(float x, float y) { return Math.Max(a(x, y), -b(x, y)); }; }
    }
}

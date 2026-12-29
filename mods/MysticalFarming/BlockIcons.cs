using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A round vault door with a gem of each tier, and crystals on the lid.</summary>
        public static Color[] EssenceVault()
        {
            IconPainter p = new IconPainter();
            Finish plate = Steel(new Color(88, 90, 116)), dark = Steel(new Color(50, 50, 70)), gold = Steel(Gold);
            int[] order = { 5, 0, 4, 1, 3, 2 };
            for (int i = 0; i < 6; i++) p.Crystal(33 + i * 6.8f, 24, 18 + 5 * (i % 2 + (i == 2 || i == 3 ? 1 : 0)), 9, (i - 2.5f) * 0.14f, 0, Farm.TierColors[order[i]]);
            p.Add(Box(50, 57, 38, 34, 4), 6, 7, 6, plate);
            p.Add(Box(50, 24, 42, 5, 2), 12, 6, 5, dark);
            p.Add(Box(50, 92, 42, 5, 2), 12, 6, 5, dark);
            foreach (int x in new[] { 15, 85 }) foreach (int y in new[] { 34, 82 }) p.Add(Box(x, y, 6, 5, 1.5f), 14, 5, 3, gold);
            p.Add(Circle(50, 58, 29), 15, 7, 6, dark);
            p.Add(Circle(50, 58, 19), 17, 5, 5, plate);
            for (int k = 0; k < 3; k++) p.Add(Turned(Box(0, 0, 16, 2, 1), 50, 58, k * 1.0472f + 0.5236f), 24, 3, 2, gold);
            p.Add(Circle(50, 58, 6), 27, 4, 5, gold);
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.0472f - 1.5708f, x = 50 + 24 * (float)Math.Cos(a), y = 58 + 24 * (float)Math.Sin(a);
                p.Add(Circle(x, y, 4), 21, 4, 4, Gem(Farm.TierColors[k], x, y, 4));
            }
            return p.Render();
        }

        /// <summary>A bright star in front of a dark shield.</summary>
        public static Color[] WitherproofCore()
        {
            IconPainter p = new IconPainter();
            Finish gold = Steel(Gold), dark = Steel(new Color(58, 48, 84));
            Shape shield = Polygon(50, 4, 88, 17, 85, 56, 70, 80, 50, 97, 30, 80, 15, 56, 12, 17);
            p.Add(shield, 0, 8, 7, gold);
            p.Add(delegate(float x, float y) { return shield(x, y) + 7; }, 4, 7, 6, dark);
            Color violet = new Color(176, 96, 255);
            p.Add(Cut(Circle(50, 48, 27), Circle(50, 48, 24)), 14, 2, 1.5f, Glowing(violet, 0.5f));
            Shape star = Polygon(50, 16, 56, 40, 80, 48, 56, 56, 50, 80, 44, 56, 20, 48, 44, 40);
            p.Add(star, 16, 10, 9, Glowing(new Color(214, 160, 255), 0.5f));
            p.Add(Polygon(50, 32, 54, 44, 66, 48, 54, 52, 50, 64, 46, 52, 34, 48, 46, 44), 24, 5, 5, Glowing(new Color(250, 235, 255), 0.6f));
            return p.Render();
        }

        /// <summary>A lantern with a crystal of one tier.</summary>
        public static Color[] CrystalLamp(Color color)
        {
            IconPainter p = new IconPainter();
            Finish iron = Steel(new Color(84, 86, 108)), dark = Steel(new Color(54, 54, 72));
            p.Add(Box(50, 56, 23, 28, 1), 0, 1, 1, Plain(new Color(color.ToVector3() * 0.28f), 0.3f, 0.6f));
            p.Crystal(50, 82, 50, 26, 0, 6, color);
            foreach (int x in new[] { 24, 76 }) p.Add(Box(x, 56, 3.5f, 29, 1), 16, 5, 3.5f, iron);
            p.Add(Polygon(50, 8, 58, 14, 82, 29, 82, 34, 18, 34, 18, 29, 42, 14), 18, 7, 6, dark);
            p.Add(Cut(Ellipse(50, 8, 8, 7, 0), Ellipse(50, 8, 4.5f, 3.5f, 0)), 22, 4, 2, iron);
            p.Add(Box(50, 86, 31, 4.5f, 1.5f), 18, 6, 4, iron);
            p.Add(Box(50, 94, 37, 4, 1.5f), 14, 6, 4, dark);
            return p.Render();
        }
    }
}

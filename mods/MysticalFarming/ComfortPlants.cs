using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class Plants
    {
        /// <summary>A soul flame that burns in a crown of dark crystals.</summary>
        void SouliumFruit(Vector3 at, float r, Vector3 c)
        {
            int sides = _far ? 3 : 8;
            Vector3 dark = c * 0.55f;
            Spin(at, r, dark, StoneSkin, sides, false, 0.4f, 0, 0, 0.42f, 0.06f, 0.66f, 0.42f, 0.48f, 0.66f, 0, 0.70f);
            Spin(at, Matrix.CreateRotationZ(0.06f), r, c * 1.45f, CrystalSkin, sides, false, 0, 0.18f, 0.55f, 0.50f, 0.98f, 0.46f, 1.35f, 0.24f, 1.95f, 0.10f, 2.40f, 0, 2.75f);
            for (int i = 0; i < (_far ? 2 : 5); i++)
            {
                Matrix tilt = Matrix.CreateTranslation(0, 0.10f * r, 0) * Matrix.CreateRotationZ(-0.62f - 0.10f * (i % 2)) * Matrix.CreateRotationY(i * MathHelper.TwoPi / (_far ? 2 : 5));
                Spin(at, tilt, r * (i % 2 == 0 ? 0.92f : 0.72f), dark * 1.35f, CrystalSkin, _far ? 3 : 5, true, 0.9f, 0.12f, 0.2f, 0.24f, 0.75f, 0.20f, 1.25f, 0, 1.75f);
            }
            if (_far) return;
            Spin(at + new Vector3(0.16f, 0, 0.30f) * r, r, Vector3.Lerp(c, Vector3.One, 0.7f) * 1.6f, CrystalSkin, 7, false, 0, 0.10f, 0.70f, 0.27f, 1.00f, 0.18f, 1.40f, 0, 1.95f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 2.1f + 0.5f;
                Pip(at + new Vector3(0.62f * (float)Math.Cos(a), 1.75f + 0.28f * i, 0.62f * (float)Math.Sin(a)) * r, r * (0.12f - 0.015f * i), c * 1.6f, 0.4f);
            }
        }
    }

    public sealed partial class IconPainter
    {
        void SouliumBadge(float x, float y, float lift)
        {
            Add(Ellipse(x, y + 12, 13, 5, 0), lift, 4, 4, Plain(new Color(92, 54, 128), 0.8f, 0.4f));
            Add(Union(Circle(x, y + 3, 7.5f), Lens(x + 1, y - 5, 24, 13, 0.1f)), lift + 3, 4, 6, Glowing(Farm.SoulColor));
            Add(Lens(x, y + 3, 11, 5.5f, 0.1f), lift + 8, 2, 3, Glowing(new Color(236, 206, 255)));
        }
    }
}

using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class Plants
    {
        /// <summary>The fruit of the elemental crops. False if there is no such element.</summary>
        bool ElementFruit(int element, Vector3 at, float r, Vector3 c)
        {
            switch (element)
            {
                case Elements.Air: Whirl(at, r, c); return true;
                case Elements.Earth: Boulder(at, r, c); return true;
                case Elements.Fire: Blaze(at, r, c); return true;
                case Elements.Water: Drops(at, r, c); return true;
                case Elements.Nature: Bud(at, r, c); return true;
                case Elements.Honey: Hive(at, r, c); return true;
                default: return false;
            }
        }

        /// <summary>A small ball of few triangles.</summary>
        void Pip(Vector3 middle, float r, Vector3 c, float shine)
        {
            Spin(middle, r, c, CrystalSkin, 7, false, shine, 0, -1, 0.75f, -0.66f, 1, 0, 0.75f, 0.66f, 0, 1);
        }

        /// <summary>A small whirlwind of tilted rings, wider at the top, with bits flying around it.</summary>
        void Whirl(Vector3 at, float r, Vector3 c)
        {
            if (_far) { Spin(at, r, c, CrystalSkin, 5, false, 0.4f, 0, 0, 0.35f, 0.5f, 0.55f, 1.3f, 1.05f, 2.2f, 0, 2.3f); return; }
            Spin(at, r, c * 0.8f, CrystalSkin, 8, false, 0.4f, 0, 0, 0.16f, 0.2f, 0.26f, 1.2f, 0.5f, 2.1f, 0, 2.15f);
            for (int i = 0; i < 5; i++)
            {
                float w = 0.34f + 0.17f * i, y = 0.28f + 0.44f * i, lean = 0.22f * (float)Math.Cos(i * 2.2f);
                Matrix tilt = Matrix.CreateRotationX(lean) * Matrix.CreateRotationZ(0.22f * (float)Math.Sin(i * 2.2f)) * Matrix.CreateTranslation(0.10f * (float)Math.Sin(i * 1.7f) * r, y * r, 0);
                Spin(at, tilt, r, c * (0.86f + 0.07f * i), CrystalSkin, 14, false, 0.6f, w * 0.55f, -0.06f, w, -0.09f, w + 0.09f, 0.02f, w, 0.11f, w * 0.55f, 0.04f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.9f + 0.4f, w = 0.75f + 0.13f * i;
                Pip(at + new Vector3(w * (float)Math.Cos(a), 0.35f + 0.42f * i, w * (float)Math.Sin(a)) * r, r * 0.11f, Vector3.One, 0.5f);
            }
        }

        /// <summary>A rough stone with moss that hangs over it and a tuft on top.</summary>
        void Boulder(Vector3 at, float r, Vector3 c)
        {
            Nugget(at, r * 1.1f, c, 11, 0.1f);
            Vector3 moss = new Vector3(0.36f, 0.62f, 0.22f);
            Round(at + Vector3.Up * r * 0.97f, moss, StoneSkin, false, 0, delegate(Vector3 w)
            {
                double turn = Math.Atan2(w.Z, w.X);
                float low = 0.18f + 0.26f * (float)Math.Sin(turn * 3 + 1.1) + 0.14f * (float)Math.Sin(turn * 7);
                return w * r * (w.Y > low ? 1.08f : 0.62f);
            });
            for (int i = 0; i < (_far ? 2 : 6); i++) Leaf(at + Vector3.Up * r * 1.92f, i * 1.1f, r * 0.85f, r * 0.28f, 0.45f, 0.9f);
            if (_far) return;
            Nugget(at + new Vector3(0.85f, -0.05f, 0.55f) * r, r * 0.34f, c * 1.15f, 5, 0);
            Nugget(at + new Vector3(-0.90f, -0.05f, 0.35f) * r, r * 0.28f, c * 0.9f, 8, 0);
        }

        /// <summary>Leaning tongues of fire around a bright one.</summary>
        void Blaze(Vector3 at, float r, Vector3 c)
        {
            int outer = _far ? 3 : 6;
            for (int i = 0; i < outer; i++)
            {
                float size = 0.92f + 0.18f * (float)Math.Sin(i * 2.6f);
                Matrix tilt = Matrix.CreateRotationZ(-0.26f) * Matrix.CreateRotationY(i * MathHelper.TwoPi / outer + 0.2f);
                Vector3 foot = Vector3.TransformNormal(new Vector3(0.40f, 0.05f, 0), tilt) * r;
                Spin(at + foot, tilt, r * size, c * (i % 2 == 0 ? 1.15f : 1.55f), CrystalSkin, _far ? 3 : 7, false, 0, 0, 0, 0.36f, 0.18f, 0.46f, 0.55f, 0.34f, 1.05f, 0.13f, 1.55f, 0, 1.95f);
            }
            Spin(at, r, new Vector3(2.2f, 1.75f, 0.55f), CrystalSkin, _far ? 4 : 8, false, 0, 0, 0.1f, 0.55f, 0.45f, 0.62f, 0.85f, 0.42f, 1.55f, 0.15f, 2.25f, 0, 2.75f);
        }

        void Drops(Vector3 at, float r, Vector3 c)
        {
            float[] drop = { 0, 0, 0.45f, 0.07f, 0.78f, 0.32f, 0.92f, 0.72f, 0.80f, 1.15f, 0.48f, 1.65f, 0.20f, 2.10f, 0, 2.45f };
            Spin(at, r, c * 1.25f, CrystalSkin, _far ? 5 : 14, false, 1, drop);
            if (_far) return;
            // Light in the glass, and spray around it.
            Pip(at + new Vector3(-0.42f, 0.86f, 0.62f) * r, r * 0.20f, new Vector3(1.6f, 1.9f, 2.0f), 0);
            for (int i = 0; i < 4; i++)
            {
                float a = i * MathHelper.PiOver2 + 0.6f;
                Spin(at + new Vector3(1.08f * (float)Math.Cos(a), 0.25f + 0.55f * (i % 2), 1.08f * (float)Math.Sin(a)) * r, r * 0.24f, c * 1.6f, CrystalSkin, 7, false, 1, drop);
            }
        }

        /// <summary>A shining bud, half closed in leaves, with a flower on its top.</summary>
        void Bud(Vector3 at, float r, Vector3 c)
        {
            Spin(at, r, c * 1.2f, CrystalSkin, _far ? 5 : 12, false, 0.9f, 0, 0, 0.62f, 0.15f, 0.92f, 0.65f, 0.84f, 1.15f, 0.50f, 1.62f, 0, 1.80f);
            int petals = _far ? 3 : 7;
            for (int i = 0; i < petals; i++) Leaf(at + new Vector3(0, 0.02f, 0) * r, i * MathHelper.TwoPi / petals + 0.3f, r * 2.1f, r * 1.05f, 1.35f, -1.35f);
            if (_far) return;
            for (int i = 0; i < 6; i++)
            {
                float a = i * MathHelper.TwoPi / 6;
                Pip(at + new Vector3(0.30f * (float)Math.Cos(a), 1.66f, 0.30f * (float)Math.Sin(a)) * r, r * 0.21f, new Vector3(1.3f, 0.72f, 0.95f), 0.3f);
            }
            Pip(at + new Vector3(0, 1.78f, 0) * r, r * 0.19f, new Vector3(1.5f, 1.2f, 0.4f), 0.4f);
        }

        /// <summary>A beehive of straw ropes. Honey runs down from its top.</summary>
        void Hive(Vector3 at, float r, Vector3 c)
        {
            const int ropes = 6;
            Vector3 straw = new Vector3(0.86f, 0.66f, 0.34f);
            float[] shape = { 0, 0, 0.72f, 0, 0.94f, 0.02f, 1.02f, 0.40f, 0.98f, 0.80f, 0.82f, 1.22f, 0.54f, 1.60f, 0.20f, 1.86f, 0, 1.9f };
            if (_far) { Spin(at, r, straw, StoneSkin, 6, false, 0.1f, shape); return; }
            for (int i = 0; i < ropes; i++)
            {
                float y = 0.32f * i, w = 1.02f * (float)Math.Sqrt(Math.Max(0.05f, 1 - (y - 0.35f) * (y - 0.35f) / 2.1f));
                Spin(at, r, straw * (i % 2 == 0 ? 1 : 0.88f), StoneSkin, 12, false, 0.1f, w * 0.72f, y, w * 0.95f, y + 0.03f, w, y + 0.16f, w * 0.95f, y + 0.29f, w * 0.62f, y + 0.34f);
            }
            Round(at + Vector3.Up * r * 0.96f, c * 1.15f, CrystalSkin, false, 1, delegate(Vector3 w)
            {
                double turn = Math.Atan2(w.Z, w.X);
                float low = 0.42f + 0.34f * (float)Math.Sin(turn * 4 + 0.5);
                return new Vector3(w.X, w.Y * 1.06f, w.Z) * r * (w.Y > low ? 1.10f : 0.55f);
            });
            Round(at + new Vector3(0, 0.42f, 0.94f) * r, new Vector3(0.10f, 0.06f, 0.03f), CrystalSkin, false, 0, delegate(Vector3 w) { return new Vector3(w.X * 0.27f, w.Y * 0.30f, w.Z * 0.12f) * r; });
        }
    }
}

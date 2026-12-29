using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicHUD
{
    /// <summary>
    /// The pictures of the HUD: smooth shapes with a dark edge and light from the top left, like the item icons.
    /// They are painted at the exact size they are shown at, so that they stay sharp on any screen.
    /// </summary>
    static class HudArt
    {
        // Where each picture is in the sheet, in units. One unit is 2 pixels at 720p.
        public static readonly Rectangle HeartFull = At(0, 0, 11), HeartGold = At(1, 0, 11), HeartEmpty = At(2, 0, 11), HeartHurt = At(3, 0, 11),
            BoltFull = At(0, 1, 11), BoltTired = At(1, 1, 11), BoltEmpty = At(2, 1, 11), BubbleFull = At(3, 1, 11),
            ShieldFull = At(0, 2, 11), ShieldEmpty = At(1, 2, 11),
            Slot = new Rectangle(1, 40, 26, 26), Tab = new Rectangle(30, 40, 11, 14), Pick = new Rectangle(1, 68, 30, 30), Panel = new Rectangle(33, 68, 21, 30),
            Lit = new Rectangle(1, 100, 26, 26);

        const int Wide = 56, Tall = 128;

        static Rectangle At(int column, int row, int width) { return new Rectangle(1 + column * 13, 1 + row * 13, width, 11); }

        static readonly Color Edge = new Color(24, 16, 16);

        /// <summary>A shape as the signed distance to its edge, in units. It is negative inside.</summary>
        delegate float Shape(float x, float y);

        public static Texture2D Paint(GraphicsDevice device, int unit)
        {
            Color[] px = new Color[Wide * unit * Tall * unit];
            Shape heart = Polygon(HeartPoints()), bolt = Polygon(BoltPoints), shield = Polygon(ShieldPoints()),
                bubble = delegate(float x, float y) { return Length(x - 5.5f, y - 5.5f) - 4.6f; };
            Glossy(px, unit, HeartFull, heart, new Color(216, 40, 46), new Vector2(3.1f, 3.2f));
            Glossy(px, unit, HeartGold, heart, new Color(240, 184, 52), new Vector2(3.1f, 3.2f));
            Hollow(px, unit, HeartEmpty, heart, Edge);
            Hollow(px, unit, HeartHurt, heart, new Color(255, 236, 232));
            Glossy(px, unit, BoltFull, bolt, new Color(246, 196, 48), new Vector2(5.6f, 2.2f));
            Glossy(px, unit, BoltTired, bolt, new Color(214, 96, 40), new Vector2(5.6f, 2.2f));
            Hollow(px, unit, BoltEmpty, bolt, Edge);
            Glossy(px, unit, ShieldFull, shield, new Color(168, 178, 194), new Vector2(3.2f, 2.8f));
            Hollow(px, unit, ShieldEmpty, shield, Edge);
            Glossy(px, unit, BubbleFull, bubble, new Color(86, 170, 226), new Vector2(3.7f, 3.5f));

            Paint(px, unit, Slot, delegate(float x, float y)
            {
                float d = Round(x, y, 26, 26, 3.5f);
                return new Color(46, 48, 54) * (0.92f * Cover(d, unit));
            });
            // A soft light behind an item, because many of the game's tools and guns are nearly black.
            Paint(px, unit, Lit, delegate(float x, float y)
            {
                float far = MathHelper.Clamp(Length(x - 13, y - 13) / 16, 0, 1);
                return new Color(170, 174, 184) * (0.7f * (1 - far * far) * Cover(Round(x, y, 26, 26, 3.5f), unit));
            });
            Paint(px, unit, Tab, delegate(float x, float y) { return Color.White * Cover(Round(x, y, 11, 14, 3), unit); });
            Paint(px, unit, Panel, delegate(float x, float y) { return new Color(24, 25, 28) * (0.8f * Cover(Round(x, y, 21, 30, 5), unit)); });
            Paint(px, unit, Pick, delegate(float x, float y)
            {
                float d = Round(x, y, 30, 30, 5);
                return new Color(243, 241, 236) * (Cover(d, unit) * MathHelper.Clamp(0.5f + (d + 1.5f) * unit, 0, 1));
            });

            Texture2D t = new Texture2D(device, Wide * unit, Tall * unit, false, SurfaceFormat.Color);
            t.SetData(px);
            return t;
        }

        // ---- shading ----

        static void Paint(Color[] px, int unit, Rectangle at, Func<float, float, Color> color)
        {
            for (int y = 0; y < at.Height * unit; y++)
                for (int x = 0; x < at.Width * unit; x++)
                    px[(at.Y * unit + y) * Wide * unit + at.X * unit + x] = color((x + 0.5f) / unit, (y + 0.5f) / unit);
        }

        /// <summary>1 inside, 0 outside, and in between for the pixels on the edge.</summary>
        static float Cover(float distance, int unit) { return MathHelper.Clamp(0.5f - distance * unit, 0, 1); }

        const float EdgeWidth = 0.95f;

        static void Glossy(Color[] px, int unit, Rectangle at, Shape shape, Color color, Vector2 shine)
        {
            Paint(px, unit, at, delegate(float x, float y)
            {
                const float Step = 0.15f;
                float d = shape(x, y), rim = -d - EdgeWidth;
                // The surface bends down towards the edge. What faces the top left is light.
                Vector2 slope = new Vector2(shape(x + Step, y) - shape(x - Step, y), shape(x, y + Step) - shape(x, y - Step)) / (2 * Step);
                float bend = MathHelper.Clamp(1 - rim / 2.2f, 0, 1), light = -(slope.X * 0.55f + slope.Y * 0.83f) * bend;
                light += (5.5f - y) * 0.035f;
                Color c = light > 0 ? Color.Lerp(color, new Color(255, 250, 236), light * 0.5f) : Color.Lerp(color, new Color(30, 8, 20), -light * 0.62f);
                float gloss = MathHelper.Clamp(1.25f - Length((x - shine.X) / 1.15f, (y - shine.Y) / 0.8f), 0, 1);
                c = Color.Lerp(c, Color.White, gloss * 0.75f);
                return Color.Lerp(Edge, c, MathHelper.Clamp(0.5f + rim * unit, 0, 1)) * Cover(d, unit);
            });
        }

        /// <summary>The place of a heart or bolt that is gone.</summary>
        static void Hollow(Color[] px, int unit, Rectangle at, Shape shape, Color edge)
        {
            Paint(px, unit, at, delegate(float x, float y)
            {
                float d = shape(x, y);
                Color inside = new Color(52, 50, 56) * 0.75f;
                return Color.Lerp(edge * 0.9f, inside, MathHelper.Clamp(0.5f + (-d - EdgeWidth) * unit, 0, 1)) * Cover(d, unit);
            });
        }

        // ---- shapes ----

        static float Length(float x, float y) { return (float)Math.Sqrt(x * x + y * y); }

        static float Round(float x, float y, float w, float h, float radius)
        {
            float dx = Math.Abs(x - w / 2) - w / 2 + radius, dy = Math.Abs(y - h / 2) - h / 2 + radius;
            return Length(Math.Max(dx, 0), Math.Max(dy, 0)) + Math.Min(Math.Max(dx, dy), 0) - radius;
        }

        static readonly Vector2[] BoltPoints =
        {
            new Vector2(4.1f, 0.2f), new Vector2(9.4f, 0.2f), new Vector2(7.5f, 3.7f), new Vector2(10.5f, 3.7f), new Vector2(2.6f, 10.9f),
            new Vector2(4.1f, 7f), new Vector2(0.9f, 7f)
        };

        static Vector2[] HeartPoints()
        {
            Vector2[] p = new Vector2[48];
            for (int i = 0; i < p.Length; i++)
            {
                double a = i * 2 * Math.PI / p.Length, s = Math.Sin(a);
                p[i] = new Vector2((float)(5.5 + 5.2 * s * s * s), (float)(4.75 - 0.345 * (13 * Math.Cos(a) - 5 * Math.Cos(2 * a) - 2 * Math.Cos(3 * a) - Math.Cos(4 * a))));
            }
            return p;
        }

        static Vector2[] ShieldPoints()
        {
            List<Vector2> p = new List<Vector2>();
            p.Add(new Vector2(0.9f, 1.6f)); p.Add(new Vector2(5.5f, 0.3f)); p.Add(new Vector2(10.1f, 1.6f));
            for (int i = 0; i <= 8; i++) { float t = i / 8f; p.Add(new Vector2(5.5f + 4.6f * (1 - t * t), 5 + 5.7f * t)); }
            for (int i = 7; i >= 0; i--) { float t = i / 8f; p.Add(new Vector2(5.5f - 4.6f * (1 - t * t), 5 + 5.7f * t)); }
            return p.ToArray();
        }

        static Shape Polygon(Vector2[] p)
        {
            return delegate(float x, float y)
            {
                float best = float.MaxValue;
                bool inside = false;
                Vector2 at = new Vector2(x, y);
                for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                {
                    Vector2 side = p[i] - p[j], to = at - p[j];
                    float length = side.LengthSquared();
                    if (length > 0) best = Math.Min(best, (to - side * MathHelper.Clamp(Vector2.Dot(to, side) / length, 0, 1)).LengthSquared());
                    if (p[i].Y > y != p[j].Y > y && x < (p[j].X - p[i].X) * (y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside;
                }
                float d = (float)Math.Sqrt(best);
                return inside ? -d : d;
            };
        }
    }
}

using System;
using CMZLoader;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>The icons of the newer crops are kept in half the size, which saves three quarters of their memory.</summary>
        internal static Color[] OfCrop(CropDef crop, Color[] icon) { return crop.Index >= Elements.FirstCrop || crop.Resource == (DNA.CastleMinerZ.Inventory.InventoryItemIDs)Farm.SouliumDustId ? Halve(icon, 128) : icon; }

        /// <summary>The sign of an element. Size 1 is about 30 units.</summary>
        void ElementMark(int element, float x, float y, float lift, float size)
        {
            float s = size;
            switch (element)
            {
                case Elements.Air:
                    Finish wind = Glowing(new Color(225, 252, 250));
                    Add(Union(Capsule(x - 14 * s, y - 3 * s, x + 5 * s, y - 3 * s, 2.1f * s), Hook(x + 5 * s, y - 9 * s, 6 * s, 2.1f * s, -1)), lift, 4, 2.1f * s, wind);
                    Add(Union(Capsule(x - 10 * s, y + 3 * s, x + 8 * s, y + 3 * s, 2.1f * s), Hook(x + 8 * s, y + 8.5f * s, 5.5f * s, 2.1f * s, 1)), lift, 4, 2.1f * s, wind);
                    Add(Capsule(x - 13 * s, y + 9.5f * s, x - 1 * s, y + 9.5f * s, 2.1f * s), lift, 4, 2.1f * s, wind);
                    break;
                case Elements.Earth:
                    Add(Polygon(x - 15 * s, y + 6 * s, x - 11 * s, y - 7 * s, x, y - 13 * s, x + 11 * s, y - 8 * s, x + 15 * s, y + 5 * s, x + 8 * s, y + 13 * s, x - 8 * s, y + 13 * s), lift, 7 * s, 8 * s, Plain(new Color(158, 122, 72), 0.8f, 0.1f));
                    Add(Polygon(x - 12.4f * s, y - 3 * s, x - 11 * s, y - 8 * s, x, y - 14 * s, x + 11 * s, y - 9 * s, x + 13 * s, y - 2 * s, x + 8 * s, y - 5 * s, x + 4 * s, y + 1 * s, x - 1 * s, y - 4 * s, x - 6 * s, y),
                        lift + 6 * s, 4 * s, 3 * s, Plain(new Color(104, 180, 62), 0.6f, 0.1f));
                    break;
                case Elements.Fire:
                    Add(Tongue(x, y, s), lift, 7 * s, 6 * s, Glowing(new Color(255, 92, 22)));
                    Add(Tongue(x, y + 5.5f * s, 0.60f * s), lift + 8 * s, 3 * s, 4 * s, Glowing(new Color(255, 222, 96)));
                    break;
                case Elements.Water:
                    Add(Union(Circle(x, y + 4 * s, 9.5f * s), Polygon(x, y - 16 * s, x + 8.4f * s, y - 0.5f * s, x - 8.4f * s, y - 0.5f * s)), lift, 9 * s, 9.5f * s, Glowing(new Color(72, 160, 255)));
                    Add(Lens(x - 4 * s, y + 5 * s, 9 * s, 3.4f * s, 0.3f), lift + 10 * s, 1, 1, Plain(new Color(235, 248, 255), 0, 0.9f));
                    break;
                case Elements.Nature:
                    Add(Capsule(x, y + 14 * s, x, y, 1.6f * s), lift, 3, 1.6f * s, Plain(LeafGreen, 0.4f, 0.2f));
                    Leaf(x, y + 6 * s, 20 * s, 12 * s, -0.95f, lift + 1);
                    Leaf(x, y + 4 * s, 21 * s, 12 * s, 0.85f, lift + 3);
                    break;
                case Elements.Honey:
                    for (int i = 0; i < 3; i++)
                    {
                        float cx = x + (i == 0 ? 0 : i == 1 ? -7.6f : 7.6f) * s, cy = y + (i == 0 ? -8 : 5) * s;
                        Add(Hexagon(cx, cy, 8 * s), lift, 4 * s, 2.2f * s, Glowing(new Color(255, 190, 48)));
                        Groove(Hexagon(cx, cy, 4.2f * s), 2.4f * s);
                    }
                    break;
            }
        }

        static Shape Tongue(float x, float y, float s)
        {
            return Polygon(x + 1 * s, y - 17 * s, x + 6 * s, y - 9 * s, x + 7 * s, y - 3 * s, x + 10.5f * s, y - 7 * s, x + 12 * s, y + 3 * s, x + 9 * s, y + 11 * s, x + 3 * s, y + 15 * s,
                x - 4 * s, y + 15 * s, x - 10 * s, y + 10.5f * s, x - 12 * s, y + 3 * s, x - 10 * s, y - 6 * s, x - 6 * s, y - 1.5f * s, x - 3.5f * s, y - 8 * s);
        }

        static Shape Hexagon(float cx, float cy, float r)
        {
            float w = r * 0.866f;
            return Polygon(cx, cy - r, cx + w, cy - r / 2, cx + w, cy + r / 2, cx, cy + r, cx - w, cy + r / 2, cx - w, cy - r / 2);
        }

        /// <summary>The curled end of a gust: a ring that is open behind. Way is -1 if the curl is above its line, 1 if below.</summary>
        static Shape Hook(float cx, float cy, float r, float thick, int way)
        {
            return delegate(float x, float y)
            {
                float dx = x - cx, dy = (y - cy) * way;
                float ring = Math.Abs(Length(dx, dy) - r) - thick;
                return Math.Max(ring, Math.Min(-dx, 0.55f * r - dy));
            };
        }

        /// <summary>A lump kneaded from pieces of different materials, held together by glowing seams.</summary>
        public static Color[] Agglomeratio(int element)
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(Farm.CropAt(Elements.FirstCrop + element).Color), dark = new Vector3(0.34f, 0.31f, 0.33f);
            Finish pieces = delegate(float x, float y, ref Spot s)
            {
                float edge, middle, id;
                Noise.Cells(x * 0.048f, y * 0.048f, 12, 211 + element, out edge, out middle, out id);
                float grain = Noise.Fractal(x * 0.16f, y * 0.16f, 16, 217, 4), seam = 1 - Smooth(0.03f, 0.11f, edge);
                s.Color = Vector3.Lerp(dark, c, id > 0.5f ? 0.75f : 0.18f) * (0.55f + 0.35f * id + 0.55f * grain);
                s.Height += 4 * id + 3 * Math.Min(edge * 4, 1) + 2 * grain;
                s.Gloss = id > 0.5f ? 0.7f : 0.15f;
                s.Color = Vector3.Lerp(s.Color, Vector3.Lerp(c, Vector3.One, 0.35f), seam * 0.9f);
                s.Glow = 0.6f * seam;
            };
            p.Add(Polygon(6, 54, 13, 28, 31, 11, 56, 7, 80, 17, 94, 42, 92, 68, 75, 89, 48, 94, 20, 83), 0, 24, 26, pieces);
            p.Change(Circle(50, 51, 25), delegate(float x, float y, ref Spot s) { s.Color *= 0.35f; s.Glow = 0; });
            p.ElementMark(element, 50, 51, 34, 1.35f);
            return p.Render();
        }

        /// <summary>A round flask with a colored drink, a cork and the sign of its element.</summary>
        public static Color[] Brew(int element)
        {
            IconPainter p = new IconPainter();
            Color color = Farm.CropAt(Elements.FirstCrop + element).Color;
            p.Flask(V(color));
            p.ElementMark(element, 50, 64, 36, 1.15f);
            return p.Render();
        }

        void Flask(Vector3 drink)
        {
            Vector3 glass = new Vector3(0.70f, 0.80f, 0.86f);
            Shape body = Union(Circle(50, 63, 32), Polygon(41, 18, 59, 18, 60, 36, 72, 42, 28, 42, 40, 36));
            Add(body, 0, 24, 26, delegate(float x, float y, ref Spot s)
            {
                float rim = Smooth(-6.5f, -2f, body(x, y)), full = Smooth(43, 45, y + 1.4f * (float)Math.Sin(x * 0.22f));
                float swirl = Noise.Fractal(x * 0.05f, y * 0.05f, 16, 223, 4);
                Vector3 inside = Vector3.Lerp(glass * 0.5f, drink * (0.40f + 0.75f * swirl), full);
                s.Color = Vector3.Lerp(inside, glass, rim);
                s.Gloss = 1;
                s.Glow = 0.04f + 0.22f * full * (1 - rim);
            });
            for (int i = 0; i < 4; i++) Add(Circle(31 + i * 12.5f, 49 + i % 2 * 4 - i, 1.8f + i % 3 * 0.5f), 26, 2, 2, Plain(new Color(245, 252, 255), 0, 1));
            Add(Lens(27, 57, 22, 5, 0.42f), 34, 2, 3, Plain(new Color(240, 250, 255), 0.2f, 0.9f));
            Add(Box(50, 20, 14, 3.6f, 3), 14, 6, 4, Plain(new Color(176, 200, 214), 0.05f, 0.9f));
            Add(Polygon(41, 17, 42, 4, 58, 4, 59, 17), 10, 8, 6, Shaft());
            Add(Box(50, 33, 11.5f, 2.6f, 2), 22, 4, 2.6f, Steel(Gold));
        }

        /// <summary>A pot of honey that has run over its rim, under a cloth.</summary>
        public static Color[] HoneyJar()
        {
            IconPainter p = new IconPainter();
            Vector3 honey = V(Farm.CropAt(Elements.FirstCrop + Elements.Honey).Color);
            Shape body = Box(50, 61, 34, 32, 14);
            p.Add(body, 0, 22, 22, delegate(float x, float y, ref Spot s)
            {
                float rim = Smooth(-5, -1.5f, body(x, y)), swirl = Noise.Fractal(x * 0.04f, y * 0.04f, 16, 229, 4);
                s.Color = Vector3.Lerp(honey * (0.55f + 0.7f * swirl), new Vector3(0.95f, 0.88f, 0.70f), rim);
                s.Gloss = 1;
                s.Glow = 0.18f * (1 - rim);
            });
            p.Add(Lens(24, 62, 34, 6, 0), 26, 2, 3, Plain(new Color(255, 246, 214), 0.1f, 0.9f));
            p.ElementMark(Elements.Honey, 53, 66, 30, 1.35f);
            Shape cloth = delegate(float x, float y) { return Math.Max(Math.Max(Math.Abs(x - 50) - 39 + (30 - y) * 0.35f, 10 - y), y - 29 - 4 * (float)Math.Sin(x * 0.42f)); };
            p.Add(cloth, 24, 9, 9, delegate(float x, float y, ref Spot s)
            {
                bool light = ((int)(x / 7) + (int)(y / 7)) % 2 == 0;
                s.Color = light ? new Vector3(0.93f, 0.90f, 0.82f) : new Vector3(0.78f, 0.20f, 0.17f);
                s.Height += 2.2f * (float)Math.Sin(x * 0.42f);
            });
            p.Add(Box(50, 25, 35, 2.4f, 2), 34, 4, 2.4f, Shaft());
            return p.Render();
        }
    }
}

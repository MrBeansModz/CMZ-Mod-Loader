using System;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A hooked blade on a short handle.</summary>
        public static Color[] Sickle(Color tier)
        {
            IconPainter p = new IconPainter();
            p.Add(Capsule(20, 88, 40, 66, 5.5f), 0, 8, 5.5f, Shaft());
            Groove(p, 26, 81); Groove(p, 31, 76);
            // A big circle with a second one taken out of it leaves the crescent.
            Shape outer = Circle(54, 42, 38), inner = Circle(47, 45, 29);
            Shape blade = delegate(float x, float y) { return Math.Max(Math.Max(outer(x, y), -inner(x, y)), 1 - Outside(x, y)); };
            p.Add(blade, 4, 7, 7, Steel(tier));
            p.Add(Capsule(39, 68, 50, 73, 5), 6, 7, 5, Steel(tier));
            p.Add(Turned(Box(0, 0, 8, 4.5f, 2), 39, 67, 0.74f), 14, 5, 4, Steel(new Color(150, 154, 164)));
            p.Add(Circle(19, 89, 5), 6, 5, 5, Steel(tier));
            return p.Render();
        }

        /// <summary>Positive where the crescent is kept: not in the wedge at the lower left, where it is open.</summary>
        static float Outside(float x, float y) { return Math.Max(x - 44 + (y - 62) * 0.35f, 24 - y) + 1; }

        static void Groove(IconPainter p, float x, float y) { p.Groove(Turned(Box(0, 0, 6, 0.9f, 0), x, y, 0.74f), 1.4f); }

        /// <summary>One head with a pick on the left, an axe on the right and a spade on top.</summary>
        public static Color[] Paxel(Color tier)
        {
            IconPainter p = new IconPainter();
            Finish metal = Steel(tier), grey = Steel(new Color(150, 154, 164));
            const float turn = 0.7854f, cx = 47, cy = 53;
            p.Add(Turned(Box(0, 14, 4, 48, 2.5f), cx, cy, turn), 0, 6, 5, Shaft());
            p.Add(Turned(Polygon(-4, -16, -20, -15, -35, -8, -47, 6, -38, -15, -22, -27, -4, -30), cx, cy, turn), 6, 6, 6, metal);
            p.Add(Turned(Polygon(4, -30, 16, -35, 31, -42, 38, -26, 37, -10, 28, 4, 17, -9, 4, -15), cx, cy, turn), 6, 7, 8, metal);
            p.Add(Turned(Polygon(0, -66, 10, -56, 12, -32, 8, -26, -8, -26, -12, -32, -10, -56), cx, cy, turn), 7, 8, 8, metal);
            p.Add(Turned(Box(0, -22, 8, 10, 2.5f), cx, cy, turn), 14, 6, 4, grey);
            p.Add(Turned(Circle(0, -22, 4.5f), cx, cy, turn), 20, 4, 4, Gem(tier, cx + 15.5f, cy - 15.5f, 4.5f));
            p.Add(Turned(Box(0, 57, 5, 5, 2), cx, cy, turn), 4, 5, 4, grey);
            return p.Render();
        }

        /// <summary>A lump of coal with essence glowing in its cracks.</summary>
        public static Color[] EssenceCoal(Color tier)
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(tier);
            Finish coal = delegate(float x, float y, ref Spot s)
            {
                float edge, middle, id;
                Noise.Cells(x * 0.055f, y * 0.055f, 12, 91, out edge, out middle, out id);
                float n = Noise.Fractal(x * 0.14f, y * 0.14f, 14, 95, 4);
                s.Color = new Vector3(0.15f, 0.15f, 0.18f) * (0.6f + 0.5f * id + 0.5f * n);
                s.Height += 5 * id + 3 * Math.Min(edge * 3, 1);
                s.Gloss = 0.75f;
                float glow = 1 - Smooth(0.03f, 0.13f, edge);
                s.Color = Vector3.Lerp(s.Color, Vector3.Lerp(c, Vector3.One, 0.30f * glow), glow);
                s.Glow = 0.9f * glow;
            };
            p.Add(Polygon(8, 58, 14, 32, 34, 12, 62, 8, 84, 24, 94, 52, 84, 80, 60, 93, 30, 90, 13, 78), 0, 24, 26, coal);
            return p.Render();
        }

        /// <summary>A round apple with essence swirling under its skin.</summary>
        public static Color[] Apple(Color tier)
        {
            IconPainter p = new IconPainter();
            Vector3 c = V(tier);
            // Broad shoulders, narrower below, and a dip where the stem is and at the bottom.
            Shape body = delegate(float x, float y)
            {
                float dx = x - 50, dy = y - 60, far = Math.Max(0.01f, Length(dx, dy)), nx = Math.Abs(dx) / far, ny = dy / far;
                float dip = (float)Math.Exp(-nx * nx / 0.07f) * (ny < 0 ? 0.17f : 0.09f);
                return far - 37 * (1 + 0.07f * nx - 0.09f * ny * nx - dip);
            };
            p.Add(Capsule(50, 34, 55, 9, 3.2f), 6, 5, 3.2f, Shaft());
            p.Add(body, 0, 27, 32, delegate(float x, float y, ref Spot s)
            {
                float bend = Noise.Fractal(x * 0.045f, y * 0.045f, 16, 103, 4);
                float swirl = Smooth(0.42f, 0.72f, Noise.Fractal(x * 0.05f + bend * 2.2f, y * 0.05f - bend * 1.6f, 16, 107, 4));
                s.Color = Vector3.Lerp(c * 0.80f, c * 0.8f + new Vector3(0.36f, 0.34f, 0.20f), swirl);
                // The hollow around the stem.
                s.Height -= 13 * (1 - Smooth(0, 17, Length((x - 50) * 0.75f, y - 28)));
                s.Gloss = 0.95f;
                s.Glow = 0.06f + 0.20f * swirl;
            });
            p.Leaf(54, 20, 34, 18, 1.15f, 28);
            return p.Render();
        }

        /// <summary>A closed book with a sprout on its cover, under a magnifying glass.</summary>
        public static Color[] Guide()
        {
            IconPainter p = new IconPainter();
            Finish cover = Plain(new Color(92, 52, 128), 0.5f, 0.35f), gold = Steel(Gold);
            p.Add(Polygon(16, 14, 74, 10, 82, 82, 24, 90), 0, 3, 3, cover);
            p.Add(Polygon(22, 82, 80, 76, 82, 84, 25, 91), 3, 3, 2, Plain(new Color(232, 222, 196), 0.5f, 0));
            p.Add(Polygon(12, 10, 72, 6, 80, 74, 20, 81), 5, 6, 4, cover);
            p.Add(Polygon(12, 10, 21, 9.4f, 29, 80, 20, 81), 10, 3, 3, Plain(new Color(70, 36, 100), 0.5f, 0.35f));
            p.Add(Polygon(60, 7, 72, 6, 73.5f, 18), 11, 3, 2, gold);
            p.Add(Polygon(78.6f, 62, 80, 74, 67, 75.4f), 11, 3, 2, gold);
            p.Add(Capsule(46, 58, 45, 36, 2.2f), 12, 3, 2.2f, Plain(LeafGreen, 0.4f, 0.2f));
            p.Leaf(45, 40, 24, 14, -1.0f, 12);
            p.Leaf(45, 36, 26, 15, 0.7f, 13);
            p.Add(Capsule(80, 80, 92, 93, 4.5f), 16, 7, 4.5f, Shaft());
            Vector3 lens = new Vector3(0.62f, 0.85f, 0.90f);
            p.Change(Circle(66, 64, 17), delegate(float x, float y, ref Spot s) { s.Color = Vector3.Lerp(s.Color, lens, 0.55f); s.Gloss = 1; s.Glow = 0.12f; });
            p.Add(Ring(66, 64, 18, 5), 18, 5, 2.5f, gold);
            p.Add(Lens(60, 57, 13, 4, 0.8f), 18, 1, 2, Plain(new Color(245, 252, 255), 0, 0.9f));
            return p.Render();
        }

        // ---- badges: a small picture of what a crop makes, so that its seeds and essence are not told apart by color alone ----

        public static bool HasBadge(CropDef crop) { return crop.Index >= 29; }

        public static Color[] BadgedEssence(CropDef crop)
        {
            IconPainter p = new IconPainter();
            p.Crystal(24, 82, 46, 20, -0.42f, 0, crop.Color);
            p.Crystal(43, 90, 82, 28, 0.02f, 8, crop.Color);
            p.Badge(crop);
            return p.Render();
        }

        /// <summary>Drawn in the lower right quarter, on top of everything.</summary>
        void Badge(CropDef crop)
        {
            if (!HasBadge(crop)) return;
            const float x = 74, y = 73;
            Shape plate = Circle(x, y, 24.5f);
            Change(Circle(x, y, 27), delegate(float px, float py, ref Spot s) { s.Color *= 0.3f; s.Glow = 0; });
            Add(plate, 30, 4, 4, Plain(new Color(44, 46, 58), 0.2f, 0.2f));
            Add(Ring(x, y, 23.5f, 3.4f), 32, 4, 1.7f, Steel(crop.Color));
            Finish own = Steel(crop.Color), wood = Shaft(), iron = Steel(new Color(170, 175, 186)), dark = Plain(new Color(38, 38, 44), 0.2f, 0.4f), gold = Steel(Gold);
            const float l = 36;
            if (crop.Crux != 0) { InsaniumBadge(crop, x, y, l); return; }
            switch (crop.Resource)
            {
                case InventoryItemIDs.Torch:
                    Add(Capsule(x, y + 15, x, y - 2, 3), l, 4, 3, wood);
                    Add(Union(Circle(x, y - 5, 6.5f), Lens(x + 1, y - 10, 20, 11, 0.1f)), l + 3, 3, 5, Glowing(crop.Color));
                    Add(Circle(x, y - 4, 3), l + 7, 2, 3, Glowing(new Color(255, 240, 150)));
                    break;
                case InventoryItemIDs.GlassWindowIron: Pane(x, y, l, crop.Color, iron, 2.2f, false); break;
                case InventoryItemIDs.GlassWindowGold: Pane(x, y, l, crop.Color, Steel(new Color(92, 98, 112)), 4, true); break;
                case InventoryItemIDs.BrassCasing:
                    Shell(x - 8, y, l, -0.22f, own);
                    Shell(x + 7, y + 1, l + 3, 0.18f, own);
                    break;
                case InventoryItemIDs.LanternFancyBlock:
                    Add(Circle(x, y, 10.5f), l, 8, 10, Glowing(crop.Color));
                    Add(Box(x, y + 12, 8, 3, 1.5f), l + 3, 4, 3, gold);
                    Add(Box(x, y - 11, 7, 2.6f, 1.5f), l + 3, 4, 3, gold);
                    Add(Ring(x, y - 16, 3.6f, 2), l + 2, 3, 1, gold);
                    Add(Box(x, y, 1.1f, 10, 0), l + 8, 3, 1, gold);
                    break;
                case InventoryItemIDs.Crate:
                    Add(Box(x, y, 14, 13, 1), l, 3, 2, Plain(new Color(140, 92, 48), 0.6f, 0));
                    Add(Capsule(x - 11, y + 10, x + 11, y - 10, 2.2f), l + 2, 3, 2, Plain(new Color(190, 134, 76), 0.5f, 0));
                    Add(Frame(x, y, 14, 13, 4), l + 4, 3, 2, Plain(new Color(196, 140, 80), 0.5f, 0));
                    break;
                case InventoryItemIDs.IronDoor:
                    Add(Box(x, y, 9, 16.5f, 1.2f), l, 4, 2, own);
                    Add(Box(x, y - 7.5f, 5.5f, 5, 0.5f), l + 2, 1, 1, dark);
                    Add(Box(x, y - 7.5f, 0.9f, 5, 0), l + 4, 2, 1, iron);
                    Groove(Box(x, y + 8, 5.8f, 5.5f, 0.5f), 1.6f);
                    Add(Circle(x + 6, y + 1, 1.8f), l + 5, 2, 2, gold);
                    break;
                case InventoryItemIDs.IronWall: Bricks(x, y, l, own); break;
                case InventoryItemIDs.DiamondWall:
                    Bricks(x, y, l, Plain(crop.Color, 0.25f, 0.9f));
                    Add(Polygon(x, y - 9, x + 8, y, x, y + 9, x - 8, y), l + 6, 5, 6, Glowing(new Color(215, 250, 255)));
                    break;
                case InventoryItemIDs.StickyGrenade:
                    Add(Circle(x - 1, y + 4, 12), l, 9, 12, Plain(new Color(150, 156, 140), 0.3f, 0.5f));
                    Shape ball = Circle(x - 1, y + 4, 12.6f);
                    Change(delegate(float px, float py) { return Math.Max(ball(px, py), py - y - 3 - 4.5f * (float)Math.Sin((px - x) * 0.62f)); }, delegate(float px, float py, ref Spot s) { s.Color = V(crop.Color); s.Height += 1.6f; s.Gloss = 1; });
                    Add(Box(x - 1, y - 11, 4, 4, 1), l + 6, 4, 3, iron);
                    Add(Capsule(x + 2, y - 13, x + 13, y - 5, 1.8f), l + 8, 3, 2, iron);
                    break;
                case InventoryItemIDs.SpawnBasic:
                    Add(Ellipse(x, y + 12, 14, 5, 0), l, 4, 4, iron);
                    Add(Polygon(x, y - 17, x + 7.5f, y - 4, x, y + 8, x - 7.5f, y - 4), l + 3, 7, 7, Glowing(crop.Color));
                    Add(Frame2(x, y - 3, 14, 5), l + 8, 3, 1.4f, gold);
                    break;
                case InventoryItemIDs.RocketLauncher: Missile(x, y, l, 6.2f, own, Plain(new Color(210, 62, 36), 0.1f, 0.7f)); break;
                case InventoryItemIDs.RocketLauncherGuided:
                    Missile(x, y, l, 4.2f, own, Plain(new Color(50, 110, 235), 0.1f, 0.7f));
                    Add(Ring(x + 6, y - 7, 8, 1.8f), l + 12, 2, 0.9f, Glowing(new Color(255, 70, 60)));
                    break;
                case (InventoryItemIDs)Farm.SouliumDustId: SouliumBadge(x, y, l); break;
                case (InventoryItemIDs)HandTools.FirstFishId: FishBadge(x, y, l, own); break;
                case InventoryItemIDs.C4:
                    for (int i = 0; i < 3; i++) Add(Box(x, y - 8 + i * 8.6f, 14.5f, 3.9f, 1.2f), l, 4, 3, Plain(crop.Color, 0.35f, 0.1f));
                    Add(Box(x, y, 6.5f, 7, 1), l + 4, 4, 2, dark);
                    Add(Box(x, y - 2, 4.5f, 2.4f, 0.3f), l + 8, 1, 1, Glowing(new Color(255, 60, 40)));
                    break;
                default:
                    if (crop.Index >= Elements.FirstCrop) ElementMark(crop.Index - Elements.FirstCrop, x, y, l, 1);
                    break;
            }
        }

        static Finish Glowing(Color color)
        {
            Vector3 c = V(color);
            return delegate(float x, float y, ref Spot s) { s.Color = c; s.Glow = 0.55f; s.Gloss = 0.7f; };
        }

        static Shape Frame(float cx, float cy, float hx, float hy, float thick)
        {
            Shape outer = Box(cx, cy, hx, hy, 1), inner = Box(cx, cy, hx - thick, hy - thick, 0.5f);
            return delegate(float x, float y) { return Math.Max(outer(x, y), -inner(x, y)); };
        }

        /// <summary>The front half of a flat ring seen from the side.</summary>
        static Shape Frame2(float cx, float cy, float rx, float ry)
        {
            Shape outer = Ellipse(cx, cy, rx, ry, 0), inner = Ellipse(cx, cy - 1.6f, rx - 1.8f, ry - 1.2f, 0);
            return delegate(float x, float y) { return Math.Max(Math.Max(outer(x, y), -inner(x, y)), cy - y); };
        }

        void Pane(float x, float y, float lift, Color glass, Finish frame, float bar, bool bolts)
        {
            Add(Box(x, y, 14, 14, 1), lift, 1, 1, Plain(glass, 0.1f, 1));
            Add(Capsule(x - 7, y + 7, x + 7, y - 7, 1.5f), lift + 1, 1, 1, Plain(new Color(250, 255, 255), 0, 1));
            Add(Box(x, y, bar * 0.45f, 13, 0), lift + 2, 3, 1.5f, frame);
            Add(Box(x, y, 13, bar * 0.45f, 0), lift + 2, 3, 1.5f, frame);
            Add(Frame(x, y, 15, 15, bar), lift + 3, 3, 2, frame);
            if (!bolts) return;
            for (int i = 0; i < 4; i++) Add(Circle(x + (i % 2 * 2 - 1) * 13, y + (i / 2 * 2 - 1) * 13, 1.8f), lift + 6, 2, 2, Steel(Gold));
        }

        void Shell(float x, float y, float lift, float angle, Finish brass)
        {
            Add(Turned(Box(0, 1, 5, 13, 1), x, y, angle), lift, 6, 5, brass);
            Add(Turned(Box(0, 14, 6.4f, 2.2f, 1), x, y, angle), lift + 2, 5, 3, brass);
            Add(Turned(Ellipse(0, -12, 5, 2.4f, 0), x, y, angle), lift + 5, 0.5f, 1, Plain(new Color(46, 32, 16), 0.1f, 0));
        }

        void Bricks(float x, float y, float lift, Finish finish)
        {
            for (int row = 0; row < 3; row++)
            {
                float cy = y - 10 + row * 10;
                if (row != 1) { Add(Box(x - 7.4f, cy, 7, 4.5f, 1), lift, 4, 2.5f, finish); Add(Box(x + 7.4f, cy, 7, 4.5f, 1), lift, 4, 2.5f, finish); }
                else { Add(Box(x, cy, 6.6f, 4.5f, 1), lift, 4, 2.5f, finish); Add(Box(x - 11.2f, cy, 3.6f, 4.5f, 1), lift, 4, 2.5f, finish); Add(Box(x + 11.2f, cy, 3.6f, 4.5f, 1), lift, 4, 2.5f, finish); }
            }
        }

        /// <summary>A rocket that flies to the upper right.</summary>
        void Missile(float x, float y, float lift, float w, Finish body, Finish nose)
        {
            const float turn = 0.7854f;
            Add(Turned(Polygon(-w * 0.6f, 4, -w - 6, 15, -w - 6, 19, w + 6, 19, w + 6, 15, w * 0.6f, 4), x, y, turn), lift, 3, 2, nose);
            Add(Turned(Lens(0, -8, 22, w * 2, 0), x, y, turn), lift + 2, 6, w, nose);
            Add(Turned(Box(0, 4, w, 11, 1), x, y, turn), lift + 2, 6, w, body);
            Add(Turned(Lens(0, 18, 9, w * 1.5f, 0), x, y, turn), lift + 1, 3, 3, Glowing(new Color(255, 180, 60)));
        }
    }
}

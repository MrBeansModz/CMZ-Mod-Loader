using System;
using System.Collections.Concurrent;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        /// <summary>A six-sided plate in the color of the tier, with a pale sign on it and one gold stud per level.</summary>
        public static Color[] Augment(AugmentKind kind, Color tier, int level)
        {
            IconPainter p = new IconPainter(), plate = Plates.GetOrAdd(tier, delegate(Color c) { return new Lazy<IconPainter>(delegate { return Plate(c); }); }).Value;
            plate._spots.CopyTo(p._spots, 0);
            plate._solid.CopyTo(p._solid, 0);
            p.Add(Sign(kind), 9, 4, 5, Plain(new Color(238, 236, 224), 0.1f, 0.5f));
            if (level > 0) p.Studs(50, 82, level > 3 ? 9.5f : 13, level > 3 ? 4 : 4.5f, level);
            return p.Render();
        }

        /// <summary>The plate takes longer than all the rest and is the same for about ten augments. Forget clears this at the end.</summary>
        static readonly ConcurrentDictionary<Color, Lazy<IconPainter>> Plates = new ConcurrentDictionary<Color, Lazy<IconPainter>>();

        static IconPainter Plate(Color tier)
        {
            IconPainter p = new IconPainter();
            p.Add(Polygon(50, 3, 92, 26, 92, 74, 50, 97, 8, 74, 8, 26), 0, 7, 8, Steel(tier));
            p.Add(Polygon(50, 13, 83, 31, 83, 69, 50, 87, 17, 69, 17, 31), 4, 3, 3, Steel(new Color(48, 50, 58)));
            return p;
        }

        static Shape Sign(AugmentKind kind)
        {
            switch (kind)
            {
                case AugmentKind.Speed:         // two arrow heads to the right
                    return Union(Polygon(26, 28, 37, 28, 53, 48, 37, 68, 26, 68, 41, 48), Polygon(49, 28, 60, 28, 76, 48, 60, 68, 49, 68, 64, 48));
                case AugmentKind.JumpBoost:     // an arrow up
                    return Union(Polygon(50, 21, 74, 47, 26, 47), Box(50, 57, 9, 13, 2));
                case AugmentKind.NoFallDamage:  // an arrow that stops above the ground
                    return Union(Union(Box(50, 32, 7, 11, 2), Polygon(28, 41, 72, 41, 50, 60)), Box(50, 68, 24, 4, 2));
                case AugmentKind.NightVision:   // an eye
                    return Union(Cut(Lens(50, 48, 60, 36, 1.5708f), Circle(50, 48, 13)), Circle(50, 48, 8));
                case AugmentKind.Haste:         // a small pickaxe
                    return Union(Turned(Box(0, 6, 3.5f, 27, 1.5f), 50, 48, 0.7854f), Turned(Cut(Circle(0, 7, 31), Circle(0, 15, 33)), 50, 48, 0.7854f));
                case AugmentKind.Strength:      // a small sword
                    return Turned(Union(Polygon(0, -34, 6, -26, 6, 12, -6, 12, -6, -26), Union(Box(0, 14, 15, 3.5f, 1.5f), Box(0, 25, 3.5f, 9, 1.5f))), 50, 49, 0.7854f);
                case AugmentKind.Mining:        // nine blocks
                    Shape blocks = Box(33, 31, 6.8f, 6.8f, 1.5f);
                    for (int i = 1; i < 9; i++) blocks = Union(blocks, Box(33 + i % 3 * 17, 31 + i / 3 * 17, 6.8f, 6.8f, 1.5f));
                    return blocks;
                case AugmentKind.FireResistance:    // a flame
                    return Cut(Union(Union(Circle(50, 54, 18), Polygon(33, 50, 40, 32, 45, 38, 53, 17, 67, 48)), Polygon(60, 42, 68, 32, 67, 52)), Lens(50, 60, 24, 13, 0));
                case AugmentKind.Sweep:         // a ring of points around a middle
                    Shape points = Circle(50, 48, 9);
                    for (int i = 0; i < 8; i++) points = Union(points, Lens(50 + 24 * (float)Math.Sin(i * Math.PI / 4), 48 - 24 * (float)Math.Cos(i * Math.PI / 4), 18, 9, (float)(i * Math.PI / 4)));
                    return points;
                case AugmentKind.Luck:          // a clover leaf
                    return Union(Union(Union(Circle(40, 35, 11), Circle(60, 35, 11)), Union(Circle(40, 55, 11), Circle(60, 55, 11))), Union(Circle(50, 45, 9), Capsule(52, 50, 58, 74, 2.5f)));
                case AugmentKind.SlowFalling:   // a feather
                    return Union(Cut(Lens(53, 43, 56, 24, 0.6f), Capsule(46, 58, 64, 31, 1.3f)), Capsule(30, 72, 46, 54, 2.5f));
                case AugmentKind.Health:        // a heart
                    return Union(Union(Circle(39, 39, 13), Circle(61, 39, 13)), Polygon(28, 46, 50, 38, 72, 46, 50, 72));
                case AugmentKind.Absorption:    // a shield around a heart
                    return Union(Cut(Shield(22), Shield(17)), Union(Union(Circle(44.5f, 42, 7), Circle(55.5f, 42, 7)), Polygon(38.5f, 46, 50, 42, 61.5f, 46, 50, 60)));
                case AugmentKind.StepAssist:    // stairs and an arrow up over them
                    return Union(Polygon(26, 72, 26, 61, 41, 61, 41, 50, 56, 50, 56, 39, 74, 39, 74, 72), Union(Turned(Box(0, 0, 13, 2.6f, 1), 38, 38, -0.7854f), Polygon(53, 23, 52, 37, 39, 24)));
                case AugmentKind.Endurance:     // a flash of lightning in a ring
                    return Union(Cut(Circle(50, 46, 26), Circle(50, 46, 21.5f)), Polygon(55, 28, 39, 49, 48, 49, 45, 65, 61, 43, 52, 43));
                case AugmentKind.WaterBreathing:    // bubbles
                    return Union(Union(Cut(Circle(44, 54, 18), Circle(44, 54, 13)), Circle(37.5f, 48, 3)), Union(Cut(Circle(65, 33, 10), Circle(65, 33, 6)), Circle(47, 27, 4)));
                case AugmentKind.SwiftSwimming: // a fish over a wave
                    return Union(Union(Cut(Lens(54, 39, 44, 24, 1.5708f), Circle(66, 36, 2.8f)), Polygon(37, 39, 24, 27, 28, 39, 24, 51)), delegate(float x, float y)
                    {
                        float wave = Math.Abs(y - 65 - 3.5f * (float)Math.Sin((x - 26) * Math.PI / 12)) * 0.75f - 2.8f;
                        return Math.Max(wave, Math.Abs(x - 50) - 25);
                    });
                case AugmentKind.Magnet:        // a horseshoe magnet with its ends up
                    return Union(Cut(Union(Circle(50, 52, 22), Box(50, 41, 22, 11, 0)), Union(Circle(50, 52, 10), Box(50, 38, 10, 14, 0))), Union(Box(34, 25, 6, 3.4f, 0.5f), Box(66, 25, 6, 3.4f, 0.5f)));
                case AugmentKind.Tilling:       // a hoe over furrows
                    return Union(HoeSign(), Union(Box(50, 63, 26, 2.4f, 1.5f), Box(50, 72, 20, 2.4f, 1.5f)));
                default:                        // two wings
                    return Union(Wing(1), Wing(-1));
            }
        }

        static Shape Shield(float r)
        {
            return Union(Polygon(50 - r, 48 - r, 50 + r, 48 - r, 50 + r, 50, 50 + r * 0.6f, 50 + r * 0.72f, 50, 48 + r * 1.2f, 50 - r * 0.6f, 50 + r * 0.72f, 50 - r, 50), Box(50, 48 - r, r, 2, 2));
        }

        static Shape Wing(int side)
        {
            Shape one = Union(Union(Lens(17, -9, 36, 13, 1.15f), Lens(15, 2, 29, 12, 1.45f)), Lens(12, 12, 21, 11, 1.8f));
            return delegate(float x, float y) { return one((x - 50) * side, y - 46); };
        }
    }
}

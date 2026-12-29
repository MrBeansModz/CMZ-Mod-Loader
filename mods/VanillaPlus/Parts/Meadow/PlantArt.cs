using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Meadow
{
    /// <summary>
    /// Paints the pictures of all plants when the game starts, so the mod needs no picture files. Everything comes from fixed
    /// seeds, so every player gets the same sheet.
    /// </summary>
    static class PlantArt
    {
        public const int Tile = 256, Columns = 8, Rows = 4;

        /// <summary>The sheet and its smaller copies, not premultiplied. Takes part of a second: call it on a background thread.</summary>
        public static Color[][] Paint() { return new Painter().Paint(); }

        /// <summary>Own random numbers, because System.Random may differ between versions of .NET.</summary>
        sealed class Dice
        {
            uint state;
            public Dice(int seed) { state = (uint)seed * 2654435761u ^ 0x5bd1e995u; Next(); Next(); }

            /// <summary>From 0 up to but not including 1.</summary>
            public float Next()
            {
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                return (state >> 8) / 16777216f;
            }
            public float Range(float low, float high) { return low + (high - low) * Next(); }
            /// <summary>Mostly near 0, seldom more than twice the spread.</summary>
            public float Bell(float spread)
            {
                double size = Math.Sqrt(-2 * Math.Log(1 - Next()));
                return (float)(size * Math.Cos(Next() * 2 * Math.PI)) * spread;
            }
            public int Sign() { return Next() < .5f ? -1 : 1; }
        }

        /// <summary>How the width of a strip changes along it.</summary>
        enum Form { Blade, Leaf, Grain, Stem }

        /// <summary>One leaf of a vine, kept until all are known, because they are drawn from the back to the front.</summary>
        struct VineLeaf { public float Order, X, Y, Angle, Length, Bend, FlowerSize; public Vector3 Color; }

        sealed class Painter
        {
            // Plants are drawn four times as large with hard edges; shrinking them makes the edges smooth.
            const int S = 1024, Shrink = S / Tile;
            const int TileLevels = 9, Levels = 12;                          // 256 to 1, 2048 to 1
            const float Pi = (float)Math.PI;

            readonly int[] canvas = new int[S * S];                         // 0 is empty, otherwise 0xffRRGGBB
            readonly float[] cornerX = new float[64], cornerY = new float[64], cuts = new float[64];
            readonly Vector2[] shape = new Vector2[64];
            // The tile in work and its smaller copies: color times covered part, and the covered part (0 to 1).
            readonly Vector3[][] paint = new Vector3[TileLevels][], filled = new Vector3[TileLevels][];
            readonly float[][] cover = new float[TileLevels][];
            readonly int[] counts = new int[256];
            Dice dice;
            bool openTop, openBottom, openSides;                            // the plant may touch that edge of its tile

            static readonly Vector3 Foot = new Vector3(58, 70, 22);

            public Color[][] Paint()
            {
                Color[][] sheet = new Color[Levels][];
                for (int l = 0; l < Levels; l++) sheet[l] = new Color[Size(Columns, l) * Size(Rows, l)];
                for (int l = 0; l < TileLevels; l++)
                {
                    int n = (Tile >> l) * (Tile >> l);
                    paint[l] = new Vector3[n]; filled[l] = new Vector3[n]; cover[l] = new float[n];
                }
                for (int i = 0; i < (int)Plant.Count; i++)
                {
                    Array.Clear(canvas, 0, canvas.Length);
                    dice = new Dice(i + 1);
                    openTop = openSides = false; openBottom = true;
                    Draw((Plant)i);
                    ShrinkCanvas();
                    Finish((Plant)i);
                    Store(sheet, i);
                }
                for (int l = TileLevels; l < Levels; l++) Halve(sheet[l - 1], Size(Columns, l - 1), Size(Rows, l - 1), sheet[l]);
                return sheet;
            }

            static int Size(int tiles, int level) { return Math.Max(1, tiles * Tile >> level); }

            /// <summary>What is drawn with lines and leaves.</summary>
            void Draw(Plant plant)
            {
                switch (plant)
                {
                    case Plant.Tall0: case Plant.Tall1: Tuft(64, .45f, .93f, 27, .30f, 5); break;
                    case Plant.Tall2: Tuft(66, .45f, .93f, 27, .30f, 0); break;
                    case Plant.Short0: case Plant.Short1: case Plant.Short2: Tuft(54, .18f, .52f, 23, .40f, 0); break;
                    case Plant.Poppy: Flower(new Vector3(214, 44, 28), new Vector3(36, 30, 26), 5, 3, 92, .58f, .86f, 1.0f, .24f, true, .68f); break;
                    case Plant.Daisy: Flower(new Vector3(244, 242, 232), new Vector3(230, 174, 36), 15, 5, 78, .50f, .86f, .30f, .32f, false, 1); break;
                    case Plant.Cornflower: Flower(new Vector3(74, 104, 222), new Vector3(50, 44, 122), 10, 5, 68, .50f, .87f, .48f, .28f, true, .8f); break;
                    case Plant.Buttercup: Flower(new Vector3(248, 204, 42), new Vector3(206, 140, 22), 5, 7, 52, .40f, .85f, .98f, .28f, false, .9f); break;
                    case Plant.Pink: Flower(new Vector3(228, 128, 176), new Vector3(240, 212, 112), 6, 4, 80, .50f, .86f, .74f, .22f, false, .68f); break;
                    case Plant.Lavender: Lavender(); break;
                    case Plant.Fern: case Plant.FrostFern: Fern(); break;
                    case Plant.Vine0: case Plant.Vine1: Vine(false, false); break;
                    case Plant.VineEnd0: case Plant.VineEnd1: Vine(true, false); break;
                    case Plant.FlowerVine: Vine(false, true); break;
                    case Plant.FlowerVineEnd: Vine(true, true); break;
                    case Plant.DeadBush: DeadBush(); break;
                    case Plant.Reed: Reeds(); break;
                    case Plant.LilyPad: LilyPad(); break;
                    case Plant.Clover: Clover(); break;
                    case Plant.FallenLeaves: FallenLeaves(); break;
                    case Plant.FrostGrass: Tuft(60, .25f, .62f, 25, .36f, 0); break;
                    case Plant.Roots: Roots(); break;
                    case Plant.DryGrass: Tuft(56, .30f, .70f, 19, .30f, 4); break;
                }
            }

            /// <summary>What is worked out for each pixel of the tile: skins of solid shapes, frost and dryness.</summary>
            void Finish(Plant plant)
            {
                switch (plant)
                {
                    case Plant.RedMushroom: MushroomSkin(new Vector3(192, 38, 24), plant); break;
                    case Plant.BrownMushroom: MushroomSkin(new Vector3(152, 104, 62), plant); break;
                    case Plant.GlowMushroom: MushroomSkin(new Vector3(56, 200, 190), plant); break;
                    case Plant.LilyPad: LilySkin(); break;
                    case Plant.Pebbles: StoneSkin(); break;
                    case Plant.FrostGrass: case Plant.FrostFern: Frost(); break;
                    case Plant.DryGrass: Dry(); break;
                }
            }

            // ---- plants ----

            Vector3 Green()
            {
                Vector3 c = new Vector3(126 + dice.Range(-14, 18), 142 + dice.Range(-14, 16), 44 + dice.Range(-10, 12));
                return dice.Next() < .12f ? Vector3.Lerp(c, new Vector3(165, 150, 76), .55f) : c;
            }

            void Tuft(int blades, float lowest, float highest, float width, float spread, int ears)
            {
                for (int i = 0; i < blades; i++)
                {
                    float x = MathHelper.Clamp(dice.Bell(spread * .5f), -.36f, .36f), h = dice.Range(lowest, highest) * (1 - Math.Abs(x) * .8f);
                    float angle = x * .8f + dice.Bell(.15f), bend = dice.Bell(.65f) + angle;
                    Strip(Curve(S / 2 + x * S * .8f, S + 6, angle, h * S, bend, 24), width * dice.Range(.7f, 1.2f), Foot, Green(), Form.Blade, 0, true, .62f + .42f * i / blades);
                }
                for (int i = 0; i < ears; i++)
                {
                    float x = ears > 1 ? (i - (ears - 1) * .5f) * .07f + dice.Bell(.02f) : 0;
                    Vector2[] stem = Curve(S / 2 + x * S * .8f, S, x * .5f, highest * S * dice.Range(.96f, 1.03f), x * 1.3f + dice.Bell(.16f), 26);
                    Strip(stem, 8, Foot, new Vector3(150, 142, 72), Form.Stem, 0, false, 1);
                    for (int q = 16; q <= 26; q++)
                        for (int side = -1; side <= 1; side += 2)
                            Strip(Curve(stem[q].X, stem[q].Y, side * .5f + x, 25 * (1.4f - (q - 16) / 14f), .3f * side, 6), 10, new Vector3(140, 122, 62), new Vector3(198, 178, 106), Form.Grain, 0, false, 1);
                }
            }

            void Leaf(float x, float y, float angle, float length, float width, Vector3 c, float light, float bend)
            {
                Strip(Curve(x, y, angle, length, bend, 9), width, Vector3.Lerp(c, new Vector3(20, 30, 8), .35f), c, Form.Leaf, 0, true, light);
            }

            /// <summary>A few stems with leaves and one blossom each, above a small tuft.</summary>
            /// <param name="flat">How flat the blossoms look from the side: below 1 they face up, 1 is a round face.</param>
            void Flower(Vector3 petal, Vector3 heart, int petals, int stems, float radius, float lowest, float highest, float petalWidth, float heartSize, bool two, float flat)
            {
                for (int i = 0; i < 18; i++)
                {
                    float x = dice.Bell(.11f);
                    Strip(Curve(S / 2 + x * S, S + 4, x + dice.Bell(.32f), S * dice.Range(.12f, .34f), dice.Bell(.7f) + x * 2, 20), 18, Foot, Green(), Form.Blade, 0, true, .76f);
                }
                Vector2[] heads = new Vector2[stems];
                for (int i = 0; i < stems; i++)
                {
                    float x = (i - (stems - 1) * .5f) * .46f / (stems - 1) + dice.Bell(.02f);
                    // Neighbors stand at different heights, so blossoms do not cover each other.
                    float h = MathHelper.Lerp(lowest, highest, ((i * 2 + 1) % stems + dice.Next() * .8f) / stems);
                    Vector2[] stem = Curve(S / 2 + x * S * .5f, S, x * .6f, h * S, x * .7f + dice.Bell(.13f), 26);
                    Strip(stem, 12, Foot, new Vector3(100, 124, 46), Form.Stem, .3f, false, 1);
                    for (int q = 6; q <= 16; q += 5)
                        Leaf(stem[q].X, stem[q].Y, dice.Sign() * dice.Range(.6f, 1.1f), S * dice.Range(.11f, .14f), 28, new Vector3(94, 120, 42), .92f, dice.Bell(.3f));
                    heads[i] = stem[26];
                }
                Array.Sort(heads, delegate(Vector2 a, Vector2 b) { return a.Y.CompareTo(b.Y); });
                foreach (Vector2 head in heads)
                {
                    float r = radius * dice.Range(.88f, 1.1f), squeeze = MathHelper.Clamp(flat * dice.Range(.85f, 1.05f), .4f, 1), lean = dice.Bell(.14f);
                    if (two) Blossom(head.X, head.Y, r * 1.1f, petals, petal, petalWidth, .78f, heart, 0, squeeze, .3f, lean);
                    Blossom(head.X, head.Y, r, petals, petal, petalWidth, 1, heart, heartSize, squeeze, 0, lean);
                }
            }

            void Blossom(float x, float y, float r, int petals, Vector3 c, float width, float light, Vector3 heart, float heartSize, float squeeze, float turn, float lean)
            {
                for (int i = 0; i < petals; i++)
                {
                    // Every second petal first, so the others lie on top of them.
                    int n = petals > 5 ? (i * 2 < petals ? i * 2 : (i * 2 - petals) | 1) : i;
                    float a = turn + n * 2 * Pi / petals + dice.Bell(.06f), l = r * dice.Range(.9f, 1.08f);
                    float k = light * dice.Range(.88f, 1.04f) * (Math.Cos(a) > 0 ? 1 : .88f);
                    Petal(x, y, a, l, r * width, squeeze, lean, 0, 1, 1, Shade(c, k * .64f));
                    Petal(x, y, a, l * .97f, r * width - 5, squeeze, lean, 0, 1, 1, Shade(c, k));
                    Petal(x, y, a, l, r * width, squeeze, lean, .05f, .72f, .42f, Shade(c, k * .86f));       // a fold in the middle
                    if (heartSize > 0) Petal(x, y, a, l, r * width, squeeze, lean, .05f, .46f, .5f, Shade(Vector3.Lerp(c, heart, .45f), k * .8f));
                }
                if (heartSize <= 0) return;
                float q = r * heartSize;
                Ellipse(x, y, q, q * squeeze, Shade(heart, .72f));
                Ellipse(x - q * .06f, y - q * squeeze * .14f, q * .8f, q * squeeze * .76f, Shade(heart, 1.08f));
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.4f, d = q * .27f * (float)Math.Sqrt(i);
                    Ellipse(x + (float)Math.Cos(a) * d, y + (float)Math.Sin(a) * d * squeeze - q * .1f, q * .11f, q * .11f, Shade(heart, i % 2 == 0 ? 1.4f : .82f));
                }
            }

            /// <summary>Part of a petal: from and to along it, narrowed by the last number.</summary>
            void Petal(float x, float y, float angle, float length, float width, float squeeze, float lean, float from, float to, float narrow, int color)
            {
                const int steps = 9;
                float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle), leanSin = (float)Math.Sin(lean), leanCos = (float)Math.Cos(lean);
                for (int i = 0; i <= steps * 2 + 1; i++)
                {
                    bool back = i > steps;
                    float t = (float)(back ? steps * 2 + 1 - i : i) / steps;
                    float v = width * .5f * narrow * (float)Math.Pow(Math.Sin(Pi * Math.Min(1, .10f + t * .84f)), .7);
                    float u = MathHelper.Lerp(from, to, t) * length;
                    if (back) v = -v;
                    float px = sin * u + cos * v, py = -(cos * u - sin * v) * squeeze;
                    shape[i] = new Vector2(x + px * leanCos - py * leanSin, y + px * leanSin + py * leanCos);
                }
                Fill(steps * 2 + 2, color);
            }

            void Lavender()
            {
                Vector3 flower = new Vector3(136, 102, 200);
                for (int i = 0; i < 22; i++)
                {
                    float x = dice.Bell(.10f);
                    Strip(Curve(S / 2 + x * S, S + 4, x * 1.6f, S * dice.Range(.2f, .42f), x * 2, 20), 15, Foot, new Vector3(120, 130, 76), Form.Blade, 0, true, .8f);
                }
                for (int i = 0; i < 6; i++)
                {
                    float x = (i - 2.5f) * .1f + dice.Bell(.02f);
                    Vector2[] stem = Curve(S / 2 + x * S * .55f, S, x * .7f, dice.Range(.62f, .9f) * S, x * .8f, 26);
                    Strip(stem, 10, Foot, new Vector3(108, 122, 60), Form.Stem, 0, false, 1);
                    // Rings of small blossoms, dark ones behind, light ones on top.
                    for (int q = 14; q <= 26; q++)
                    {
                        float z = (q - 14) / 12f;
                        for (int n = 0; n < 7; n++)
                        {
                            float r = dice.Range(9, 15) * (1.15f - .5f * z), k = .55f + .11f * n;
                            Ellipse(stem[q].X + dice.Bell(15 * (1.15f - z)), stem[q].Y + dice.Bell(9), r, r * .8f, Shade(flower, k));
                        }
                    }
                }
            }

            void Fern()
            {
                float[] fronds = { -.95f, .95f, -.6f, .62f, -.28f, .3f, .02f };
                foreach (float a in fronds)
                {
                    Vector2[] stem = Curve(S / 2, S, a * .62f, S * dice.Range(.86f, .92f) * (1 - .3f * Math.Abs(a)), a * 1.1f, 30);
                    Strip(stem, 11, Foot, new Vector3(104, 118, 46), Form.Stem, .6f, false, 1);
                    for (int q = 4; q <= 30; q++)
                    {
                        float z = q / 30f, length = S * .155f * (float)Math.Pow(Math.Sin(Pi * Math.Min(1, .18f + z * .8f)), .9) + 10;
                        float angle = (float)Math.Atan2(stem[q].X - stem[q - 1].X, stem[q - 1].Y - stem[q].Y);
                        for (int side = -1; side <= 1; side += 2)
                            Leaf(stem[q].X, stem[q].Y, angle + side * 1.12f, length * (1 - .25f * Math.Abs(a)), 20, new Vector3(80 + dice.Range(-8, 12), 110 + dice.Range(-8, 12), 38), .62f + .44f * z, -side * .35f + dice.Bell(.1f));
                    }
                    Leaf(stem[30].X, stem[30].Y, a * 1.6f, 30, 16, new Vector3(88, 118, 40), 1.06f, 0);
                }
            }

            /// <summary>
            /// All pieces of vines share their stems and leaves near the upper and lower edge, so any piece fits below any other.
            /// </summary>
            void Vine(bool end, bool flowers)
            {
                const int strands = 9;
                const float edge = 100;                                     // leaves hang down by less than this
                Dice own = dice;
                List<VineLeaf> leaves = new List<VineLeaf>(700);
                openTop = true; openBottom = !end;
                for (int i = 0; i < strands; i++)
                {
                    dice = new Dice(500 + i);
                    float x = S * (.06f + .88f * (i + .5f) / strands) + dice.Bell(12), swing = dice.Range(8, 20), phase = dice.Range(0, 2 * Pi);
                    for (int n = 0; n < 7; n++)
                    {
                        VineLeaf leaf = NewLeaf(0, dice.Range(4 - edge, 36), 1);
                        leaf.X = Strand(x, swing, phase, 0, 0, leaf.Y) + dice.Bell(7);
                        leaves.Add(leaf);
                        if (!end) { leaf.Y += S; leaves.Add(leaf); }
                    }
                    dice = own;
                    float extra = dice.Range(-30, 30), extraPhase = dice.Range(0, 2 * Pi);
                    // Long and short strands take turns, so the end has a ragged edge.
                    float length = end ? S * (i % 2 == 0 ? dice.Range(.55f, .88f) : dice.Range(.28f, .55f)) : S;
                    Vector2[] stem = new Vector2[41];
                    for (int n = 0; n <= 40; n++)
                    {
                        float y = -10 + (length + (end ? 10 : 20)) * n / 40;
                        stem[n] = new Vector2(Strand(x, swing, phase, extra, extraPhase, y), y);
                    }
                    Strip(stem, 12, new Vector3(100, 84, 48), new Vector3(100, 84, 48), Form.Stem, end ? .5f : 0, false, .9f);
                    for (float y = 40; y < (end ? length : S - edge - 4); y += 22)
                    {
                        VineLeaf leaf = NewLeaf(0, y + dice.Range(-4, 4), end ? 1 - .4f * y / length : 1);
                        leaf.X = Strand(x, swing, phase, extra, extraPhase, leaf.Y) + dice.Bell(9);
                        if (flowers && leaf.Order > .85f && y > 60) leaf.FlowerSize = dice.Range(26, 33);
                        leaves.Add(leaf);
                    }
                }
                leaves.Sort(delegate(VineLeaf a, VineLeaf b) { return a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Y.CompareTo(b.Y); });
                foreach (VineLeaf leaf in leaves)
                {
                    Leaf(leaf.X, leaf.Y, leaf.Angle, leaf.Length, leaf.Length * .64f, leaf.Color, .5f + .62f * leaf.Order, leaf.Bend);
                    if (leaf.FlowerSize > 0) Blossom(leaf.X, leaf.Y, leaf.FlowerSize, 5, new Vector3(214, 140, 214), .95f, 1.04f, new Vector3(244, 220, 124), .28f, .95f, leaf.Bend, 0);
                }
            }

            VineLeaf NewLeaf(float x, float y, float size)
            {
                VineLeaf leaf = new VineLeaf();
                leaf.X = x; leaf.Y = y;
                leaf.Order = dice.Next();
                leaf.Angle = dice.Sign() * dice.Range(1.5f, 2.6f);
                leaf.Length = dice.Range(54, 92) * size;
                leaf.Bend = dice.Range(-.5f, .5f);
                leaf.Color = new Vector3(76 + dice.Range(-14, 22), 106 + dice.Range(-14, 18), 34 + dice.Range(-8, 10));
                return leaf;
            }

            /// <summary>Where a strand is at a height. The second swing fades out at the edges of the tile.</summary>
            static float Strand(float x, float swing, float phase, float extra, float extraPhase, float y)
            {
                float t = y / S * 2 * Pi, middle = MathHelper.Clamp(Math.Min(y - 10, S - 110 - y) / 200, 0, 1);
                return x + swing * (float)Math.Sin(t + phase) + extra * middle * (float)Math.Sin(t * 2 + extraPhase);
            }

            void DeadBush()
            {
                float[] branches = { -.62f, -.30f, .04f, .34f, .66f };
                foreach (float a in branches) Branch(new Vector2(S / 2, S), a, S * dice.Range(.50f, .62f), 26, 2);
            }

            void Branch(Vector2 from, float angle, float length, float width, int more)
            {
                Vector2[] p = Curve(from.X, from.Y, angle, length, dice.Bell(.45f), 12);
                Strip(p, width, new Vector3(78, 55, 33), new Vector3(156, 118, 76), Form.Stem, .62f, false, 1);
                if (more == 0) return;
                for (int q = 4; q <= 12; q += q == 7 ? 2 : 3)
                    Branch(p[q], angle + dice.Sign() * dice.Range(.4f, .95f) * (q == 12 ? .5f : 1), length * dice.Range(.4f, .62f), width * .58f, more - 1);
            }

            void Reeds()
            {
                for (int i = 0; i < 36; i++)
                {
                    float x = MathHelper.Clamp(dice.Bell(.18f), -.34f, .34f);
                    Strip(Curve(S / 2 + x * S * .8f, S + 4, x * .4f, S * dice.Range(.5f, .95f), x * .7f + dice.Bell(.16f), 24), 22, new Vector3(34, 44, 16), new Vector3(124, 142, 60), Form.Blade, 0, true, .66f + .4f * i / 36);
                }
                for (int i = 0; i < 5; i++)
                {
                    float x = (i - 2) * .14f + dice.Bell(.02f);
                    Vector2[] stem = Curve(S / 2 + x * S * .8f, S, x * .3f, S * dice.Range(.74f, .94f), x * .4f, 26);
                    Strip(stem, 11, new Vector3(42, 52, 20), new Vector3(136, 138, 68), Form.Stem, 0, false, 1);
                    Vector2 a = stem[18], b = stem[24], side = new Vector2(1, 0);
                    Vector3 dark = new Vector3(74, 44, 22), light = new Vector3(134, 86, 44);
                    // The brown spike: rounder with each lighter line toward the lit side.
                    for (int n = 0; n < 5; n++)
                    {
                        float w = 19 - n * 3.4f;
                        Vector2 off = side * (-n * 2.2f);
                        Rod(a + off, b + off, w, Shade(Vector3.Lerp(dark, light, n / 4f), 1));
                    }
                }
            }

            void Rod(Vector2 a, Vector2 b, float r, int color)
            {
                Vector2 along = Vector2.Normalize(b - a) * r;
                for (int i = 0; i < 20; i++)
                {
                    float t = (i < 10 ? i : i - 10) * Pi / 9 - Pi / 2;
                    Vector2 d = along * (float)Math.Cos(t) + new Vector2(-along.Y, along.X) * (float)Math.Sin(t);
                    shape[i] = i < 10 ? b + d : a - d;
                }
                Fill(20, color);
            }

            void Clover()
            {
                openBottom = false;
                for (int i = 0; i < 170; i++)
                {
                    Vector2 p = Scatter(.44f, .62f);
                    float a = dice.Range(0, 2 * Pi), k = .55f + .5f * i / 170, size = dice.Range(27, 39);
                    Vector3 c = new Vector3(80 + dice.Range(-8, 10), 118 + dice.Range(-10, 10), 42);
                    for (int t = 0; t < 3; t++)
                    {
                        Heart(p, a + t * 2 * Pi / 3, size, Shade(c, k * .72f));
                        Heart(p, a + t * 2 * Pi / 3, size * .9f, Shade(c, k));
                        Heart(p, a + t * 2 * Pi / 3, size * .55f, Shade(Vector3.Lerp(c, new Vector3(170, 196, 130), .35f), k));
                        Heart(p, a + t * 2 * Pi / 3, size * .38f, Shade(c, k * .9f));
                    }
                    if (i % 15 != 14) continue;
                    p = Scatter(.40f, .62f);
                    for (int n = 0; n < 26; n++)
                    {
                        float r = 18 * (1 - n / 40f), b = dice.Range(0, 2 * Pi);
                        Ellipse(p.X + (float)Math.Cos(b) * r, p.Y + (float)Math.Sin(b) * r - n * .2f, 7, 7, Shade(new Vector3(240, 230, 236), .72f + .34f * n / 26));
                    }
                }
            }

            /// <summary>A place on the ground, thinner toward the edge.</summary>
            Vector2 Scatter(float radius, float power)
            {
                float a = dice.Range(0, 2 * Pi), r = radius * S * (float)Math.Pow(dice.Next(), power);
                return new Vector2(S / 2 + (float)Math.Cos(a) * r, S / 2 + (float)Math.Sin(a) * r);
            }

            static readonly float[] HeartShape = { 0, 0, .45f, .36f, .8f, .5f, 1, .36f, 1.02f, .16f, .88f, 0 };

            void Heart(Vector2 p, float angle, float size, int color)
            {
                float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle);
                for (int i = 0; i < 10; i++)
                {
                    int n = i < 6 ? i : 10 - i;
                    float u = HeartShape[n * 2] * size, v = HeartShape[n * 2 + 1] * size * (i < 6 ? 1 : -1);
                    shape[i] = new Vector2(p.X + sin * u + cos * v, p.Y - cos * u + sin * v);
                }
                Fill(10, color);
            }

            void FallenLeaves()
            {
                Vector3[] colors = { new Vector3(158, 96, 36), new Vector3(180, 128, 48), new Vector3(118, 74, 38), new Vector3(126, 120, 48), new Vector3(166, 74, 34) };
                openBottom = false;
                for (int i = 0; i < 64; i++)
                {
                    Vector2 p = Scatter(.43f, .6f);
                    float a = dice.Range(0, 2 * Pi), size = dice.Range(58, 82), k = .68f + .42f * i / 64;
                    Vector3 c = colors[(int)(dice.Next() * colors.Length)];
                    bool lobes = dice.Next() < .6f;
                    LeafShape(p, a, size + 5, lobes, Shade(c, k * .55f));
                    LeafShape(p, a, size - 2, lobes, Shade(c, k));
                    Vector2 up = new Vector2((float)Math.Sin(a), -(float)Math.Cos(a)), side = new Vector2(-up.Y, up.X);
                    int vein = Shade(Vector3.Lerp(c, new Vector3(220, 190, 120), .3f), k * 1.12f);
                    Line(p - up * size * .68f, p + up * size * .42f, 4, vein);
                    for (int n = 0; n < 3; n++)
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Vector2 at = p + up * size * (n * .2f - .32f);
                            Line(at, at + up * size * .15f + side * (s * size * .19f), 3, vein);
                        }
                }
            }

            void LeafShape(Vector2 p, float angle, float size, bool lobes, int color)
            {
                float sin = (float)Math.Sin(angle), cos = (float)Math.Cos(angle);
                for (int i = 0; i < 40; i++)
                {
                    float t = (i < 20 ? i : 39 - i) / 19f;
                    float v = size * .33f * (float)Math.Pow(Math.Sin(Pi * Math.Min(1, .03f + t * .95f)), .75) * (lobes ? .80f + .28f * (float)Math.Cos(t * 6 * Pi) : 1), u = (t - .5f) * size;
                    if (i >= 20) v = -v;
                    shape[i] = new Vector2(p.X + sin * u + cos * v, p.Y - cos * u + sin * v);
                }
                Fill(40, color);
            }

            void Roots()
            {
                openTop = true; openBottom = false;
                for (int i = 0; i < 17; i++)
                {
                    float x = S * (.08f + .84f * (i * 7 % 17 + dice.Next()) / 17), k = .6f + .4f * i / 17;
                    Vector2[] p = Curve(x, -5, Pi + dice.Bell(.14f), S * dice.Range(.3f, .93f), dice.Bell(.4f), 24);
                    for (int q = 3; q < 23; q += 3)
                        Strip(Curve(p[q].X, p[q].Y, Pi + dice.Sign() * dice.Range(.4f, .9f), dice.Range(50, 120), dice.Bell(.5f), 8), 8, new Vector3(104, 82, 54), new Vector3(164, 136, 98), Form.Stem, .5f, false, k);
                    Strip(p, 17, new Vector3(94, 72, 48), new Vector3(160, 132, 94), Form.Stem, .66f, false, k);
                }
            }

            // ---- skins of solid shapes ----

            /// <summary>Left half: stem. Right half: cap from its middle (top) to its rim, below it the gills.</summary>
            void MushroomSkin(Vector3 cap, Plant plant)
            {
                bool red = plant == Plant.RedMushroom, glow = plant == Plant.GlowMushroom;
                Vector3 stem = glow ? new Vector3(168, 214, 200) : new Vector3(222, 211, 186);
                Vector3 gill = glow ? new Vector3(110, 232, 216) : red ? new Vector3(226, 214, 186) : new Vector3(178, 148, 106);
                Vector3 wart = glow ? new Vector3(190, 255, 244) : new Vector3(240, 232, 212);
                int rings = red ? 4 : glow ? 5 : 0;
                Vector3[] warts = new Vector3[rings * 13];                   // place on the cap seen from above, size
                int found = 0;
                for (int ring = 0; ring < rings; ring++)
                {
                    int n = ring == 0 ? 1 : ring * 3 + 1;
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i + ring * .4f + dice.Range(-.2f, .2f)) * 2 * Pi / n, r = ring == 0 ? 0 : (ring + dice.Range(-.18f, .18f)) / rings;
                        warts[found++] = new Vector3((float)Math.Cos(a) * r, (float)Math.Sin(a) * r, (red ? dice.Range(.07f, .115f) : dice.Range(.03f, .055f)) * (1 - r * .25f));
                    }
                }
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile / 2; x++)
                    {
                        float u = x / 128f, v = (y + .5f) / 256;
                        // Bark: long threads that run around the stem without a seam.
                        float thread = Noise(u, v, 32, 5, 1) * .6f + Noise(u, v, 16, 3, 2) * .4f, blotch = Noise(u, v, 4, 6, 3);
                        float k = .74f + .30f * thread + .10f * blotch;
                        if (thread < .32f) k -= (.32f - thread) * .9f;
                        k *= 1.02f - .30f * MathHelper.Clamp((v - .72f) / .28f, 0, 1) - .16f * MathHelper.Clamp((.10f - v) / .10f, 0, 1);
                        Vector3 c = Vector3.Lerp(stem, new Vector3(134, 112, 78), MathHelper.Clamp((v - .78f) * 2.2f + (blotch - .5f) * .3f, 0, .55f));
                        Put(x, y, c * k);
                    }
                for (int y = 0; y < 192; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        float u = x / 128f, v = (y + .5f) / 192, turn = (x + .5f) / 128 * 2 * Pi;
                        float px = (float)Math.Cos(turn) * v, py = (float)Math.Sin(turn) * v;
                        // Noise laid over the cap from above, so it does not run together in the middle.
                        float mottle = Noise(px * .5f + .5f, py * .5f + .5f, 9, 9, 4) * .6f + Noise(px * .5f + .5f, py * .5f + .5f, 23, 23, 5) * .4f;
                        float streak = Noise(u, v, 40, 3, 6);
                        float k = 1.06f + .20f * (mottle - .5f) + (red ? .08f : .16f) * v * (streak - .5f) - .22f * v * v;
                        Vector3 c = cap * k;
                        if (!red && !glow) c = Vector3.Lerp(c, new Vector3(98, 60, 34), .5f * (1 - Smooth(.05f, .5f, v)));
                        if (glow) c = Vector3.Lerp(c, new Vector3(150, 255, 236), .45f * Smooth(.72f, 1, v));
                        if (red) c = Vector3.Lerp(c, new Vector3(222, 92, 40), .35f * Smooth(.8f, 1, v));
                        for (int i = 0; i < found; i++)
                        {
                            float dx = px - warts[i].X, dy = py - warts[i].Y, size = warts[i].Z;
                            float d = dx * dx + dy * dy;
                            if (d > size * size * 2.4f) continue;
                            d = (float)Math.Sqrt(d) / size + (mottle - .5f) * (red ? .7f : 0);
                            if (red) c *= 1 - .4f * (1 - Smooth(1, 1.35f, d));                  // shadow around the wart
                            c = Vector3.Lerp(c, wart * (1.02f - .16f * d + .1f * (mottle - .5f)), 1 - Smooth(.82f, 1.04f, d));
                        }
                        Put(128 + x, y, c);
                    }
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        // 16 gills of 8 pixels close the ring. Each second one is paler.
                        float wave = .5f + .5f * (float)Math.Cos((x + .5f) / 8 * 2 * Pi);
                        float k = .50f + .50f * wave + ((x >> 3) % 2 == 0 ? .05f : -.05f) + .08f * (Noise(x / 128f, y / 64f, 32, 4, 7) - .5f);
                        Put(128 + x, 192 + y, gill * k);
                    }
            }

            /// <summary>Upper left: the pad with its notch at the right. Upper right: one petal.</summary>
            void LilyPad()
            {
                openTop = openSides = true;                                 // drawn to fit, nothing to bend
                Vector2 middle = new Vector2(S / 4, S / 4);
                Vector3 green = new Vector3(84, 124, 48);
                const float r = 240;
                Pad(middle, r, .24f, Shade(new Vector3(66, 92, 38), 1));
                Pad(middle, r * .955f, .255f, Shade(green, .94f));
                for (int i = 6; i > 0; i--) Pad(middle, r * (.12f + .13f * i), .26f, Shade(green, 1.12f - .03f * i));
                for (int i = 0; i < 13; i++)
                {
                    float a = .42f + i * (2 * Pi - .84f) / 12;
                    Vector2 d = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
                    int vein = Shade(new Vector3(124, 156, 78), 1);
                    Line(middle, middle + d * r * .62f, 7, vein);
                    for (int s = -1; s <= 1; s += 2)
                        Line(middle + d * r * .62f, middle + new Vector2((float)Math.Cos(a + s * .11f), (float)Math.Sin(a + s * .11f)) * r * .92f, 5, vein);
                }
                Ellipse(middle.X, middle.Y, 13, 13, Shade(new Vector3(150, 172, 96), 1));

                // Pale foot, pink tip, in thin steps.
                float x = S * .75f, foot = S * .5f - 14;
                for (int i = 0; i <= 14; i++)
                {
                    float t = i / 14f;
                    Vector3 c = Vector3.Lerp(new Vector3(222, 124, 164), new Vector3(252, 226, 234), (float)Math.Pow(t, .7));
                    float size = S * .46f * (1 - .5f * t);
                    LeafShape(new Vector2(x, foot - size * .5f), 0, size, false, Shade(c, 1));
                }
                for (int i = -2; i <= 2; i++)
                    Strip(Curve(x + i * 7, foot - 8, i * .13f, S * (.36f - .035f * Math.Abs(i)), -i * .16f, 12), 6, new Vector3(238, 190, 208), new Vector3(210, 112, 154), Form.Stem, .6f, false, 1);
            }

            void Pad(Vector2 middle, float r, float notch, int color)
            {
                shape[0] = middle;
                for (int i = 0; i < 48; i++)
                {
                    float a = notch + i * (2 * Pi - 2 * notch) / 47;
                    float edge = r * (1 + .006f * (float)Math.Sin(a * 7));
                    shape[i + 1] = middle + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * edge;
                }
                Fill(49, color);
            }

            /// <summary>Lower left: the yellow heart of the flower. Lower right: the pad from below.</summary>
            void LilySkin()
            {
                for (int y = 0; y < 128; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        float px = (x - 63.5f) / 64, py = (y - 63.5f) / 64, d = (float)Math.Sqrt(px * px + py * py), a = (float)Math.Atan2(py, px);
                        float grain = Noise(x / 128f, y / 128f, 18, 18, 8);
                        float thread = .5f + .5f * (float)Math.Cos(a * 22 + d * 5);
                        Put(x, 128 + y, Vector3.Lerp(new Vector3(250, 206, 62), new Vector3(214, 142, 28), MathHelper.Clamp(d * .8f, 0, 1)) * (.76f + .24f * grain + .16f * thread * Math.Min(1, d * 2)));
                        float rib = Math.Max(0, (float)Math.Cos(a * 13) - .82f) / .18f * Smooth(.04f, .2f, d);
                        float net = Noise(x / 128f, y / 128f, 12, 12, 9);
                        Put(128 + x, 128 + y, Vector3.Lerp(new Vector3(92, 108, 54), new Vector3(140, 146, 90), rib * .7f) * (.80f + .24f * net));
                    }
            }

            /// <summary>Gray stone that repeats without a seam on all four sides.</summary>
            void StoneSkin()
            {
                float[] height = new float[Tile * Tile];
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        float u = x / 256f, v = y / 256f;
                        height[y * Tile + x] = .46f * Noise(u, v, 5, 5, 10) + .26f * Noise(u, v, 12, 12, 11) + .17f * Noise(u, v, 30, 30, 12) + .11f * Noise(u, v, 80, 80, 13);
                    }
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        float u = x / 256f, v = y / 256f, h = height[y * Tile + x];
                        float slope = height[(y + 1 & 255) * Tile + (x + 1 & 255)] - height[(y - 1 & 255) * Tile + (x - 1 & 255)];
                        float speck = Noise(u, v, 128, 128, 16), grain = Noise(u, v, 60, 60, 14);
                        float k = .72f + .55f * h + 2.4f * slope + .10f * (grain - .5f);
                        if (speck > .84f) k += .15f; else if (speck < .15f) k -= .14f;
                        Put(x, y, Vector3.Lerp(new Vector3(116, 118, 122), new Vector3(128, 123, 114), Smooth(.2f, .8f, Noise(u, v, 4, 4, 17))) * k);
                    }
            }

            // ---- frost and dryness ----

            void Frost()
            {
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        int i = y * Tile + x;
                        if (cover[0][i] <= 0) continue;
                        Vector3 c = paint[0][i] / cover[0][i];
                        float gray = (c.X + c.Y + c.Z) / 3, white = MathHelper.Clamp((1 - y / 255f) * 1.6f + .06f + dice.Range(-.09f, .09f), 0, 1) * .86f;
                        c = Vector3.Lerp(c * .4f + new Vector3(gray * .6f), new Vector3(222, 232, 242) * (.57f + gray / 215), white);
                        paint[0][i] = Vector3.Clamp(c, Vector3.Zero, new Vector3(255)) * cover[0][i];
                    }
            }

            /// <summary>Keeps light and shadow of the green grass and gives it the color of straw.</summary>
            void Dry()
            {
                for (int i = 0; i < Tile * Tile; i++)
                {
                    if (cover[0][i] <= 0) continue;
                    float light = paint[0][i].Y / cover[0][i] / 120;
                    paint[0][i] = Vector3.Min(new Vector3(188, 160, 97) * light, new Vector3(255)) * cover[0][i];
                }
            }

            // ---- drawing ----

            static int Shade(Vector3 c, float light)
            {
                return -16777216 | Whole(c.X * light) << 16 | Whole(c.Y * light) << 8 | Whole(c.Z * light);
            }
            static int Whole(float v) { return v <= 0 ? 0 : v >= 255 ? 255 : (int)(v + .5f); }
            static float Smooth(float a, float b, float v) { v = MathHelper.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }

            /// <summary>A line that bends more and more toward its tip. Angle 0 points up, larger ones to the right.</summary>
            static Vector2[] Curve(float x, float y, float angle, float length, float bend, int steps)
            {
                Vector2[] p = new Vector2[steps + 1];
                p[0] = new Vector2(x, y);
                for (int i = 0; i < steps; i++)
                {
                    angle += bend / steps * (.4f + 1.4f * i / steps);
                    x += (float)Math.Sin(angle) * length / steps; y -= (float)Math.Cos(angle) * length / steps;
                    p[i + 1] = new Vector2(x, y);
                }
                return p;
            }

            /// <summary>A blade, leaf or stem along a curve: one half in light, one in shadow, and a bright rib between them.</summary>
            void Strip(Vector2[] p, float width, Vector3 from, Vector3 to, Form form, float taper, bool rib, float light)
            {
                int n = p.Length - 1;
                Vector2 side = Vector2.Zero;
                float half = 0;
                for (int i = 0; i <= n; i++)
                {
                    float t = (float)i / n, w;
                    if (form == Form.Blade) w = (float)Math.Pow(1 - t, .7);
                    else if (form == Form.Leaf) w = Math.Max(.03f, (float)Math.Pow(Math.Sin(Pi * Math.Min(1, t * .92f + .06f)), .8));
                    else if (form == Form.Grain) w = (float)Math.Sin(Pi * (t * .9f + .1f)) + .05f;
                    else w = 1 - taper * t;
                    w *= width * .5f;
                    Vector2 d = p[Math.Min(n, i + 1)] - p[Math.Max(0, i - 1)];
                    float l = d.Length();
                    Vector2 s = l > 0 ? new Vector2(-d.Y / l, d.X / l) : side;
                    if (i > 0)
                    {
                        Vector3 c = Vector3.Lerp(from, to, (float)Math.Pow((i - 1f) / n, .8));
                        bool lit = s.X < 0;
                        Quad(p[i - 1] + side * half, p[i] + s * w, p[i], p[i - 1], Shade(c, light * (lit ? 1.14f : .8f)));
                        Quad(p[i - 1], p[i], p[i] - s * w, p[i - 1] - side * half, Shade(c, light * (lit ? .8f : 1.14f)));
                        if (rib && half > 4) Quad(p[i - 1] + side * 1.3f, p[i] + s * 1.3f, p[i] - s * 1.3f, p[i - 1] - side * 1.3f, Shade(c, light * 1.3f));
                    }
                    side = s; half = w;
                }
            }

            void Line(Vector2 a, Vector2 b, float width, int color)
            {
                Vector2 d = Vector2.Normalize(b - a) * (width * .5f), s = new Vector2(-d.Y, d.X);
                Quad(a + s, b + s, b - s, a - s, color);
            }

            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int color)
            {
                shape[0] = a; shape[1] = b; shape[2] = c; shape[3] = d;
                Fill(4, color);
            }

            void Ellipse(float x, float y, float rx, float ry, int color)
            {
                for (int i = 0; i < 16; i++) shape[i] = new Vector2(x + Round[i].X * rx, y + Round[i].Y * ry);
                Fill(16, color);
            }

            static readonly Vector2[] Round = MakeRound();
            static Vector2[] MakeRound()
            {
                Vector2[] p = new Vector2[16];
                for (int i = 0; i < 16; i++) p[i] = new Vector2((float)Math.Cos(i * Pi / 8), (float)Math.Sin(i * Pi / 8));
                return p;
            }

            /// <summary>Bends what would reach over the edge of the tile back inside, so no blade is cut off.</summary>
            static float Inside(float v, bool openLow, bool openHigh)
            {
                const float soft = S * .37f, hard = S * .5f - 10;            // 2 pixels of the sheet stay free
                float d = v - S * .5f;
                if (d > soft && !openHigh) return S * .5f + soft + (hard - soft) * (1 - (float)Math.Exp(-(d - soft) / (hard - soft)));
                if (d < -soft && !openLow) return S * .5f - soft - (hard - soft) * (1 - (float)Math.Exp((d + soft) / (hard - soft)));
                return v;
            }

            /// <summary>Fills the first corners of the shape with one color.</summary>
            void Fill(int corners, int color)
            {
                float top = S, bottom = 0;
                for (int i = 0; i < corners; i++)
                {
                    cornerX[i] = Inside(shape[i].X, openSides, openSides);
                    float y = cornerY[i] = Inside(shape[i].Y, openTop, openBottom);
                    if (y < top) top = y;
                    if (y > bottom) bottom = y;
                }
                int last = Math.Min(S - 1, (int)Math.Ceiling(bottom - .5f) - 1);
                for (int y = Math.Max(0, (int)Math.Ceiling(top - .5f)); y <= last; y++)
                {
                    float middle = y + .5f;
                    int found = 0;
                    for (int i = 0, j = corners - 1; i < corners; j = i++)
                    {
                        float a = cornerY[j], b = cornerY[i];
                        if (a <= middle == b <= middle) continue;
                        float x = cornerX[j] + (cornerX[i] - cornerX[j]) * (middle - a) / (b - a);
                        int n = found++;
                        while (n > 0 && cuts[n - 1] > x) { cuts[n] = cuts[n - 1]; n--; }
                        cuts[n] = x;
                    }
                    for (int n = 0; n + 1 < found; n += 2)
                    {
                        int end = Math.Min(S, (int)Math.Ceiling(cuts[n + 1] - .5f));
                        for (int x = Math.Max(0, (int)Math.Ceiling(cuts[n] - .5f)); x < end; x++) canvas[y * S + x] = color;
                    }
                }
            }

            // ---- noise ----

            static float Grid(int x, int y, int seed)
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xffff) / 65535f;
            }

            /// <summary>Soft noise from 0 to 1 that repeats after 1 in both directions.</summary>
            static float Noise(float u, float v, int cellsX, int cellsY, int seed)
            {
                u *= cellsX; v *= cellsY;
                int x = (int)u, y = (int)v;
                u -= x; v -= y;
                u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
                x %= cellsX; y %= cellsY;
                int right = (x + 1) % cellsX, below = (y + 1) % cellsY;
                float a = Grid(x, y, seed), b = Grid(right, y, seed), c = Grid(x, below, seed), d = Grid(right, below, seed);
                a += (b - a) * u; c += (d - c) * u;
                return a + (c - a) * v;
            }

            // ---- from the drawing to the sheet ----

            void Put(int x, int y, Vector3 c)
            {
                paint[0][y * Tile + x] = Vector3.Clamp(c, Vector3.Zero, new Vector3(255));
                cover[0][y * Tile + x] = 1;
            }

            void ShrinkCanvas()
            {
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        int r = 0, g = 0, b = 0, n = 0;
                        for (int j = 0; j < Shrink; j++)
                            for (int i = 0, at = (y * Shrink + j) * S + x * Shrink; i < Shrink; i++)
                            {
                                int c = canvas[at + i];
                                if (c == 0) continue;
                                r += c >> 16 & 255; g += c >> 8 & 255; b += c & 255; n++;
                            }
                        const float part = 1f / (Shrink * Shrink);
                        paint[0][y * Tile + x] = new Vector3(r * part, g * part, b * part);
                        cover[0][y * Tile + x] = n * part;
                    }
            }

            /// <summary>Makes the smaller copies of the tile and writes all of them to their place.</summary>
            void Store(Color[][] sheet, int index)
            {
                for (int l = 1; l < TileLevels; l++)
                {
                    int size = Tile >> l, wide = size * 2;
                    Vector3[] big = paint[l - 1], small = paint[l];
                    float[] bigCover = cover[l - 1], smallCover = cover[l];
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            int a = y * 2 * wide + x * 2, b = a + wide;
                            small[y * size + x] = (big[a] + big[a + 1] + big[b] + big[b + 1]) * .25f;
                            smallCover[y * size + x] = (bigCover[a] + bigCover[a + 1] + bigCover[b] + bigCover[b + 1]) * .25f;
                        }
                }
                int solid = 0;
                foreach (float c in cover[0]) if (c >= .5f) solid++;
                float wanted = (float)solid / (Tile * Tile);
                // From small to large, because empty places take their color from the smaller copy.
                for (int l = TileLevels - 1; l >= 0; l--) StoreLevel(sheet[l], index, l, l == 0 ? 1 : Boost(cover[l], wanted));
            }

            /// <summary>By how much to raise the alpha of a smaller copy so that as large a part of it is solid as in the full picture.</summary>
            float Boost(float[] part, float wanted)
            {
                Array.Clear(counts, 0, counts.Length);
                foreach (float c in part) counts[(int)(c * 255 + .5f)]++;
                int target = (int)(wanted * part.Length + .5f), sum = 0, best = 255, miss = int.MaxValue;
                for (int limit = 255; limit > 0; limit--)
                {
                    sum += counts[limit];
                    if (Math.Abs(sum - target) >= miss) continue;
                    miss = Math.Abs(sum - target); best = limit;
                }
                return 128f / best;
            }

            void StoreLevel(Color[] sheet, int index, int level, float boost)
            {
                int size = Tile >> level, stride = size * Columns, corner = index / Columns * size * stride + index % Columns * size;
                Vector3[] from = paint[level], to = filled[level];
                float[] part = cover[level];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        float weight = part[i];
                        Vector3 sum = from[i];
                        if (weight <= 0)
                        {
                            for (int j = Math.Max(0, y - 1); j <= y + 1 && j < size; j++)
                                for (int k = Math.Max(0, x - 1); k <= x + 1 && k < size; k++) { sum += from[j * size + k]; weight += part[j * size + k]; }
                        }
                        Vector3 c = weight > 0 ? sum / weight : level + 1 < TileLevels ? filled[level + 1][(y >> 1) * (size >> 1) + (x >> 1)] : Vector3.Zero;
                        to[i] = c;
                        sheet[corner + y * stride + x] = new Color(Whole(c.X), Whole(c.Y), Whole(c.Z), Whole((int)(part[i] * 255 + .5f) * boost));
                    }
            }

            static void Halve(Color[] big, int width, int height, Color[] small)
            {
                int w = Math.Max(1, width / 2), h = Math.Max(1, height / 2);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int left = Math.Min(width - 1, x * 2), right = Math.Min(width - 1, x * 2 + 1), top = Math.Min(height - 1, y * 2) * width, low = Math.Min(height - 1, y * 2 + 1) * width;
                        Color a = big[top + left], b = big[top + right], c = big[low + left], d = big[low + right];
                        small[y * w + x] = new Color((a.R + b.R + c.R + d.R + 2) / 4, (a.G + b.G + c.G + d.G + 2) / 4, (a.B + b.B + c.B + d.B + 2) / 4, (a.A + b.A + c.A + d.A + 2) / 4);
                    }
            }
        }
    }
}

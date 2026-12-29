using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// The 3D shapes of the crops and of the tilled soil. Shadows and shine are painted into the corner colors, so
    /// the game only has to multiply by the light at that spot. The middle of the block's top is (0, 0, 0).
    /// Every shape has a far version with a fraction of the triangles. Building needs no graphics device.
    /// </summary>
    public sealed partial class Plants
    {
        // Quarters of Art.PlantSkin: left, top.
        static readonly Vector2 LeafSkin = new Vector2(0, 0), StemSkin = new Vector2(0.5f, 0), StoneSkin = new Vector2(0, 0.5f), CrystalSkin = new Vector2(0.5f, 0.5f);

        static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-0.45f, 0.75f, 0.48f));

        readonly List<VertexPositionColorTexture> _v = new List<VertexPositionColorTexture>();
        bool _far;

        // ---- finished shapes ----

        // By growth stage: 0-3 grow leaves, 4 buds, 5-6 swell, 7 is ripe.
        static readonly float[] MainHeight = { 0.10f, 0.20f, 0.32f, 0.44f, 0.50f, 0.55f, 0.58f, 0.60f };
        static readonly float[] SideHeight = { 0, 0.09f, 0.18f, 0.26f, 0.31f, 0.34f, 0.36f, 0.37f };
        static readonly float[] FruitSize = { 0, 0, 0, 0, 0.045f, 0.08f, 0.125f, 0.165f };

        public static VertexPositionColorTexture[] Crop(CropDef crop, int stage, bool far)
        {
            Plants p = new Plants();
            p._far = far;
            p.Stalk(crop, stage, 0, 0, MainHeight[stage], 0.030f, FruitSize[stage], 3, stage < 3 ? 3 + stage : 7);
            if (SideHeight[stage] > 0)
            {
                p.Stalk(crop, stage, -0.31f, 0.10f, SideHeight[stage], 0.018f, FruitSize[stage] * 0.58f, 17, stage < 3 ? 3 : 4);
                p.Stalk(crop, stage, 0.31f, 0.13f, SideHeight[stage] * 1.1f, 0.018f, FruitSize[stage] * 0.58f, 29, stage < 3 ? 3 : 4);
            }
            return p._v.ToArray();
        }

        /// <summary>A bed of furrows just above the block, flat along its sides.</summary>
        public static VertexPositionColorTexture[] Bed(bool far)
        {
            const float low = 0.02f, rise = 0.055f;
            Plants p = new Plants();
            int across = far ? 1 : 8, along = far ? 1 : 24;
            Func<int, int, VertexPositionColorTexture> corner = delegate(int i, int j)
            {
                float x = i / (float)across, y = j / (float)along;
                float side = Math.Min(Math.Min(x, 1 - x), Math.Min(y, 1 - y));
                float h = low + rise * Art.SoilHeight(x, y) * MathHelper.Clamp(side / 0.06f, 0, 1);
                return new VertexPositionColorTexture(new Vector3(x - 0.5f, h, y - 0.5f), Color.White, new Vector2(x, y));
            };
            for (int j = 0; j < along; j++)
                for (int i = 0; i < across; i++) p.Quad(corner(i, j), corner(i + 1, j), corner(i + 1, j + 1), corner(i, j + 1));
            return p._v.ToArray();
        }

        // ---- plant parts ----

        void Stalk(CropDef crop, int stage, float x, float z, float height, float width, float fruit, int seed, int leaves)
        {
            Vector3[] line = new Vector3[_far ? 3 : 7];
            for (int i = 0; i < line.Length; i++)
            {
                float t = i / (line.Length - 1f);
                line[i] = new Vector3(x * (0.80f + 0.20f * t) + 0.022f * (float)Math.Sin(t * 4 + seed), t * height, z + 0.022f * (float)Math.Sin(t * 3 + seed * 2));
            }
            Tube(line, width * (0.6f + 0.4f * stage / 7f), width * 0.55f);

            float turn = seed;
            for (int i = 0; i < leaves; i++)
            {
                float t = 0.10f + 0.72f * i / leaves;
                float length = (width > 0.02f ? 0.33f : 0.21f) * (1.1f - 0.4f * t) * (0.45f + 0.55f * Math.Min(1, stage / 3f));
                Leaf(Along(line, t), turn, length, length * 0.42f, 0.95f, 1.5f);
                turn += 2.4f;
            }
            Vector3 top = line[line.Length - 1];
            if (fruit <= 0)
            {
                for (int i = 0; i < 3; i++) Leaf(top, turn + i * 2.1f, height * 0.45f + 0.04f, height * 0.18f + 0.02f, 1.25f, 0.8f);
                return;
            }
            // Small leaves that hold the fruit.
            bool neck = crop.Index == Farm.DragonCrop && seed == 3 && stage == 7;     // it is thin and stands free, so the leaves must stay low
            bool low = crop.Index >= FirstMore;      // the leaves would go through these fruits
            for (int i = 0; i < (_far ? 3 : 5); i++)
                Leaf(top - new Vector3(0, 0.01f, 0), turn + i * MathHelper.TwoPi / (_far ? 3 : 5), fruit * 1.45f, fruit * 0.75f, low ? 1.6f : neck ? 1.45f : 0.45f, low || neck ? 0.5f : 0.9f);

            if (crop.Index == Farm.DragonCrop) { Dragon(top, fruit, stage, seed == 3); return; }

            // Unripe fruit is still partly green.
            Vector3 c = crop.Color.ToVector3();
            if (stage < 7) c = Vector3.Lerp(new Vector3(0.45f, 0.70f, 0.28f), c, stage == 4 ? 0.35f : stage == 5 ? 0.6f : 0.85f);
            Fruit(crop, top, fruit, c, seed);
        }

        static Vector3 Along(Vector3[] line, float t)
        {
            t *= line.Length - 1;
            int i = Math.Min((int)t, line.Length - 2);
            return Vector3.Lerp(line[i], line[i + 1], t - i);
        }

        void Tube(Vector3[] line, float bottom, float top)
        {
            int sides = _far ? 3 : 6;
            for (int i = 0; i + 1 < line.Length; i++)
                for (int k = 0; k < sides; k++)
                    Quad(OnTube(line, i + 1, k, sides, bottom, top), OnTube(line, i + 1, k + 1, sides, bottom, top),
                        OnTube(line, i, k + 1, sides, bottom, top), OnTube(line, i, k, sides, bottom, top));
        }

        static VertexPositionColorTexture OnTube(Vector3[] line, int i, int k, int sides, float bottom, float top)
        {
            float t = i / (line.Length - 1f), a = k * MathHelper.TwoPi / sides;
            Vector3 n = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
            return Corner(line[i] + n * MathHelper.Lerp(bottom, top, t), Lit(Vector3.One, n, 0) * (0.55f + 0.45f * t), StemSkin, k / (float)sides, 1 - t);
        }

        /// <summary>A leaf that starts out steeply and bends over, folded along its middle.</summary>
        void Leaf(Vector3 from, float turn, float length, float width, float lean, float bend)
        {
            int parts = _far ? 1 : 5;
            Vector3 outward = new Vector3((float)Math.Cos(turn), 0, (float)Math.Sin(turn)), across = new Vector3(-outward.Z, 0, outward.X);
            Vector3[] mid = new Vector3[parts + 1], up = new Vector3[parts + 1];
            Vector3 at = from;
            for (int i = 0; i <= parts; i++)
            {
                float a = lean + bend * i / parts - 0.3f;       // 0 = straight up
                Vector3 way = outward * (float)Math.Sin(a) + Vector3.Up * (float)Math.Cos(a);
                mid[i] = at;
                up[i] = Vector3.Up * (float)Math.Sin(a) - outward * (float)Math.Cos(a);
                at += way * (length / parts);
            }
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < parts; i++)
                {
                    VertexPositionColorTexture a = OnLeaf(mid, up, across, i, parts, 0, width), b = OnLeaf(mid, up, across, i + 1, parts, 0, width);
                    VertexPositionColorTexture c = OnLeaf(mid, up, across, i + 1, parts, s, width), d = OnLeaf(mid, up, across, i, parts, s, width);
                    if (_far)
                    {
                        // One triangle for each half, widest a third of the way along.
                        Vector3 wide = Vector3.Lerp(mid[0], mid[1], 0.4f) + across * (s * width / 2) + up[0] * (width * 0.15f);
                        _v.Add(a); _v.Add(b); _v.Add(Corner(wide, Lit(Vector3.One, up[0] - across * (s * 0.4f), 0.1f), LeafSkin, 0.5f + 0.45f * s, 0.6f));
                    }
                    else Quad(a, b, c, d);
                }
        }

        static VertexPositionColorTexture OnLeaf(Vector3[] mid, Vector3[] up, Vector3 across, int i, int parts, int s, float width)
        {
            float t = i / (float)parts;
            float w = width / 2 * (float)Math.Sin(Math.PI * Math.Pow(0.06f + 0.94f * t, 0.7));
            Vector3 n = up[i] - across * (s * 0.4f);
            return Corner(mid[i] + across * (s * w) + up[i] * (Math.Abs(s) * w * 0.4f), Lit(Vector3.One, n, 0.1f) * (0.60f + 0.40f * Math.Min(1, t * 2.5f)),
                LeafSkin, 0.5f + 0.48f * s, 1 - t);
        }

        // ---- fruit ----

        /// <summary>The shapes differ, so crops can be told apart by more than color.</summary>
        void Fruit(CropDef crop, Vector3 at, float r, Vector3 c, int seed)
        {
            if (FruitMore(crop, at, r, c)) return;
            if (crop.IsAmmo) { Cartridge(at, r, c); return; }
            if (crop.Soul != null) { Head(crop.Soul.Value, at, r, c, seed); return; }
            if (crop.Index == 0) { Ball(at, r, c, 0.7f, 0.04f, seed); return; }     // its Resource means nothing
            switch (crop.Resource)
            {
                case InventoryItemIDs.RockBlock: case InventoryItemIDs.DirtBlock: case InventoryItemIDs.SandBlock: Nugget(at, r, c, seed, 0); break;
                case InventoryItemIDs.Snow: Ball(at, r, c, 0.1f, 0.03f, seed); break;
                case InventoryItemIDs.TNT: Sticks(at, r, c); break;
                case InventoryItemIDs.Grenade: Ball(at, r, c, 0.3f, 0, seed); Fuse(at, r); break;
                case InventoryItemIDs.Coal: Nugget(at, r, c * 1.2f, seed, 0.35f); break;
                case InventoryItemIDs.Copper: case InventoryItemIDs.Iron: case InventoryItemIDs.Gold: Nugget(at, r, c, seed, 0.8f); break;
                case InventoryItemIDs.LogBlock: Stump(at, r, c); break;
                case InventoryItemIDs.LanternBlock: Lamp(at, r, c); break;
                case InventoryItemIDs.Diamond:
                    Spin(at, r, c, CrystalSkin, _far ? 5 : 8, true, 0.9f, 0, 0, 0.95f, 1.35f, 0.62f, 1.95f, 0, 2.05f);
                    break;
                case InventoryItemIDs.Ice: case InventoryItemIDs.BloodStoneBlock: case InventoryItemIDs.SpaceRockInventory: Shards(at, r, c); break;
                case InventoryItemIDs.Slime: Ball(at, r, c, 0.9f, 0.10f, seed); break;
                case InventoryItemIDs.ExplosivePowder: Ball(at, r, c, 0.3f, 0, seed); Fuse(at, r); break;
                default: Ball(at, r, c, 0.7f, 0.04f, seed); break;
            }
        }

        delegate Vector3 Skinned(Vector3 way);

        /// <summary>A closed shape around a middle. Flat gives every triangle its own light, for cut and broken surfaces.</summary>
        void Round(Vector3 middle, Vector3 c, Vector2 skin, bool flat, float shine, Skinned surface)
        {
            int rows = _far ? 3 : 8, columns = _far ? 5 : 12;
            for (int i = 0; i < rows; i++)
                for (int k = 0; k < columns; k++)
                {
                    Vector3 a = surface(Way(i, k, rows, columns)), b = surface(Way(i, k + 1, rows, columns));
                    Vector3 d = surface(Way(i + 1, k, rows, columns)), e = surface(Way(i + 1, k + 1, rows, columns));
                    Vector3 n = Facing(Vector3.Cross(b - d, e - a), a + b + d + e);
                    Vector2 ua = new Vector2(k / (float)columns, i / (float)rows), ue = new Vector2((k + 1) / (float)columns, (i + 1) / (float)rows);
                    Quad(Corner(middle + a, Lit(c, flat ? n : Vector3.Normalize(a), shine), skin, ua.X, ua.Y),
                        Corner(middle + b, Lit(c, flat ? n : Vector3.Normalize(b), shine), skin, ue.X, ua.Y),
                        Corner(middle + e, Lit(c, flat ? n : Vector3.Normalize(e), shine), skin, ue.X, ue.Y),
                        Corner(middle + d, Lit(c, flat ? n : Vector3.Normalize(d), shine), skin, ua.X, ue.Y));
                }
        }

        static Vector3 Way(int row, int column, int rows, int columns)
        {
            double a = Math.PI * row / rows, b = MathHelper.TwoPi * (column % columns) / columns;
            return new Vector3((float)(Math.Sin(a) * Math.Cos(b)), (float)Math.Cos(a), (float)(Math.Sin(a) * Math.Sin(b)));
        }

        void Ball(Vector3 at, float r, Vector3 c, float shine, float wobble, int seed)
        {
            Round(at + Vector3.Up * r * 0.92f, c, CrystalSkin, false, shine, delegate(Vector3 w)
            {
                return w * r * (1 + wobble * (float)Math.Sin(w.X * 5 + w.Y * 4 + seed));
            });
        }

        /// <summary>A rough lump: a ball with flat pieces cut off.</summary>
        void Nugget(Vector3 at, float r, Vector3 c, int seed, float shine)
        {
            Vector3[] cuts = new Vector3[13];
            for (int i = 0; i < cuts.Length; i++)
                cuts[i] = Vector3.Normalize(new Vector3(Noise.Hash(i, 1, seed) - 0.5f, Noise.Hash(i, 2, seed) - 0.5f, Noise.Hash(i, 3, seed) - 0.5f));
            Round(at + Vector3.Up * r * 0.88f, c, StoneSkin, true, shine, delegate(Vector3 w)
            {
                float reach = 1.08f;
                for (int i = 0; i < cuts.Length; i++)
                {
                    float toward = Vector3.Dot(w, cuts[i]);
                    if (toward > 0.1f) reach = Math.Min(reach, (0.74f + 0.22f * Noise.Hash(i, 4, seed)) / toward);
                }
                return w * r * reach;
            });
        }

        /// <summary>A shape turned on a lathe. Profile is pairs of width and height, from the bottom up, in fruit sizes.</summary>
        void Spin(Vector3 at, float r, Vector3 c, Vector2 skin, int sides, bool flat, float shine, params float[] profile)
        {
            Spin(at, Matrix.Identity, r, c, skin, sides, flat, shine, profile);
        }

        void Spin(Vector3 at, Matrix tilt, float r, Vector3 c, Vector2 skin, int sides, bool flat, float shine, params float[] profile)
        {
            for (int i = 0; i + 3 < profile.Length; i += 2)
                for (int k = 0; k < sides; k++)
                {
                    float a0 = k * MathHelper.TwoPi / sides + 0.3f, a1 = (k + 1) * MathHelper.TwoPi / sides + 0.3f;
                    Vector3 a = Turned(profile[i + 2], profile[i + 3], a0, r, tilt), b = Turned(profile[i + 2], profile[i + 3], a1, r, tilt);
                    Vector3 d = Turned(profile[i], profile[i + 1], a0, r, tilt), e = Turned(profile[i], profile[i + 1], a1, r, tilt);
                    // The slope of the profile gives the way each side faces.
                    float dw = profile[i + 2] - profile[i], dh = profile[i + 3] - profile[i + 1];
                    Vector3 n0 = Slope(dw, dh, flat ? (a0 + a1) / 2 : a0, tilt), n1 = flat ? n0 : Slope(dw, dh, a1, tilt);
                    float u0 = k / (float)sides, u1 = (k + 1) / (float)sides, v0 = 1 - i / (float)profile.Length, v1 = 1 - (i + 2) / (float)profile.Length;
                    Quad(Corner(at + a, Lit(c, n0, shine), skin, u0, v1), Corner(at + b, Lit(c, n1, shine), skin, u1, v1),
                        Corner(at + e, Lit(c, n1, shine), skin, u1, v0), Corner(at + d, Lit(c, n0, shine), skin, u0, v0));
                }
        }

        static Vector3 Turned(float width, float height, float angle, float r, Matrix tilt)
        {
            return Vector3.Transform(new Vector3(width * (float)Math.Cos(angle), height, width * (float)Math.Sin(angle)) * r, tilt);
        }

        static Vector3 Slope(float dw, float dh, float angle, Matrix tilt)
        {
            return Vector3.TransformNormal(Vector3.Normalize(new Vector3(dh * (float)Math.Cos(angle), -dw, dh * (float)Math.Sin(angle))), tilt);
        }

        void Shards(Vector3 at, float r, Vector3 c)
        {
            float[] lean = { 0, 0.55f, 0.60f, 0.50f, 0.62f }, size = { 1.15f, 0.80f, 0.72f, 0.68f, 0.76f };
            for (int i = 0; i < (_far ? 3 : 5); i++)
            {
                Matrix tilt = Matrix.CreateRotationZ(-lean[i]) * Matrix.CreateRotationY(i * 1.6f);
                Spin(at, tilt, r * size[i], c, CrystalSkin, _far ? 3 : 6, true, 0.9f, 0.16f, 0, 0.44f, 0.55f, 0.42f, 1.35f, 0, 2.15f);
            }
        }

        void Cartridge(Vector3 at, float r, Vector3 tip)
        {
            Vector3 brass = new Vector3(0.90f, 0.68f, 0.30f);
            int sides = _far ? 5 : 10;
            Spin(at, r, brass, StoneSkin, sides, false, 0.8f, 0, 0, 0.62f, 0, 0.62f, 0.16f, 0.50f, 0.20f, 0.54f, 0.28f, 0.54f, 1.35f, 0.42f, 1.50f);
            Spin(at, r, tip, StoneSkin, sides, false, 0.9f, 0.42f, 1.50f, 0.40f, 1.80f, 0.27f, 2.15f, 0, 2.45f);
        }

        void Stump(Vector3 at, float r, Vector3 c)
        {
            int sides = _far ? 5 : 10;
            Spin(at, r, c * 0.8f, StoneSkin, sides, true, 0, 0, 0, 0.78f, 0.02f, 0.72f, 0.7f, 0.80f, 1.45f);
            Spin(at, r, c * 1.35f, StoneSkin, sides, false, 0, 0.80f, 1.45f, 0.62f, 1.50f);
            Spin(at, r, c * 0.95f, StoneSkin, sides, false, 0, 0.62f, 1.50f, 0.54f, 1.47f);
            Spin(at, r, c * 1.5f, StoneSkin, sides, false, 0, 0.54f, 1.47f, 0, 1.50f);
        }

        void Lamp(Vector3 at, float r, Vector3 c)
        {
            Vector3 iron = new Vector3(0.34f, 0.33f, 0.36f);
            Spin(at, r, iron, StoneSkin, 4, true, 0.5f, 0, 0, 0.95f, 0, 0.95f, 0.22f, 0.70f, 0.28f);
            Spin(at, r, c * 1.4f, CrystalSkin, 4, true, 0.9f, 0.70f, 0.28f, 0.80f, 1.40f);
            Spin(at, r, iron, StoneSkin, 4, true, 0.5f, 0.80f, 1.40f, 1.0f, 1.42f, 0.95f, 1.60f, 0.25f, 1.95f, 0, 1.97f);
        }

        /// <summary>Three sticks in a bundle, held by a dark band.</summary>
        void Sticks(Vector3 at, float r, Vector3 c)
        {
            int sides = _far ? 4 : 8;
            for (int i = 0; i < 3; i++)
            {
                float a = i * MathHelper.TwoPi / 3;
                Vector3 foot = at + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (r * 0.42f);
                Spin(foot, r, c, StoneSkin, sides, false, 0.3f, 0, 0, 0.38f, 0, 0.38f, 1.7f, 0, 1.75f);
            }
            Spin(at, r, new Vector3(0.20f, 0.18f, 0.18f), StoneSkin, sides, false, 0.2f, 0.84f, 0.70f, 0.84f, 1.05f);
            Spin(at, r, new Vector3(1f, 0.75f, 0.30f), StoneSkin, 3, true, 0.8f, 0.10f, 1.5f, 0.08f, 2.2f, 0, 2.3f);
        }

        /// <summary>A small monster's head that looks towards +Z.</summary>
        void Head(SoulKind kind, Vector3 at, float r, Vector3 c, int seed)
        {
            bool alien = kind == SoulKind.Alien, skull = kind == SoulKind.Skeleton;
            float tall = alien ? 1.30f : 1.05f, wide = alien ? 0.92f : 1;
            Vector3 middle = at + Vector3.Up * r * tall * 0.92f;
            Round(middle, c, StoneSkin, false, alien ? 0.8f : 0.1f, delegate(Vector3 w)
            {
                // Narrower at the chin, and more so for an alien.
                float chin = w.Y < 0 ? 1 + w.Y * (alien ? 0.55f : skull ? 0.35f : 0.15f) : 1;
                float rough = kind == SoulKind.Zombie ? 1 + 0.06f * (float)Math.Sin(w.X * 7 + w.Y * 5 + seed) : 1;
                return new Vector3(w.X * wide * chin, w.Y * tall, w.Z * wide * chin) * (r * rough);
            });
            Vector3 dark = new Vector3(0.05f, 0.05f, 0.07f), eye = kind == SoulKind.Demon ? new Vector3(1.9f, 1.5f, 0.4f) : kind == SoulKind.Zombie ? new Vector3(1.4f, 0.25f, 0.2f) : dark;
            for (int side = -1; side <= 1; side += 2)
            {
                float size = alien ? 0.36f : skull ? 0.29f : 0.20f, lean = alien ? side * 0.5f : 0;
                Round(middle + new Vector3(side * 0.40f, 0.12f, 0.80f) * r * wide, eye, CrystalSkin, false, 0.9f, delegate(Vector3 w)
                {
                    float x = w.X * 0.8f, y = w.Y * (alien ? 1.4f : 1);
                    return new Vector3(x + y * lean, y, w.Z * 0.6f) * (r * size);
                });
                if (kind == SoulKind.Demon)
                    Spin(middle + new Vector3(side * 0.5f, 0.55f, 0) * r, Matrix.CreateRotationZ(side * -0.5f), r, new Vector3(0.28f, 0.22f, 0.20f), StoneSkin, _far ? 3 : 6, false, 0.4f, 0.27f, 0, 0.18f, 0.55f, 0, 1.15f);
            }
            if (alien || _far) return;
            Round(middle + new Vector3(0, -0.45f, 0.80f) * r, dark, CrystalSkin, false, 0, delegate(Vector3 w) { return new Vector3(w.X * 0.42f, w.Y * (skull ? 0.08f : 0.13f), w.Z * 0.2f) * r; });
        }

        void Fuse(Vector3 at, float r)
        {
            Spin(at, r, new Vector3(0.32f, 0.30f, 0.30f), StoneSkin, _far ? 4 : 8, false, 0.4f, 0.42f, 1.72f, 0.42f, 1.98f, 0, 2.0f);
            Spin(at, r, new Vector3(1f, 0.75f, 0.30f), StoneSkin, 3, true, 0.8f, 0.12f, 1.98f, 0.10f, 2.35f, 0, 2.45f);
        }

        // ---- triangles ----

        void Quad(VertexPositionColorTexture a, VertexPositionColorTexture b, VertexPositionColorTexture c, VertexPositionColorTexture d)
        {
            _v.Add(a); _v.Add(b); _v.Add(c);
            _v.Add(a); _v.Add(c); _v.Add(d);
        }

        /// <summary>u and v go from 0 to 1 across one quarter of the skin, kept off its border.</summary>
        static VertexPositionColorTexture Corner(Vector3 at, Vector3 color, Vector2 skin, float u, float v)
        {
            return new VertexPositionColorTexture(at, new Color(color), skin + new Vector2(0.02f + 0.46f * u, 0.02f + 0.46f * v));
        }

        static Vector3 Facing(Vector3 n, Vector3 outward)
        {
            if (n.LengthSquared() < 1e-12f) n = outward;
            return Vector3.Normalize(Vector3.Dot(n, outward) < 0 ? -n : n);
        }

        static Vector3 Lit(Vector3 c, Vector3 n, float shine)
        {
            n.Normalize();
            float direct = Math.Max(0, Vector3.Dot(n, Sun));
            Vector3 lit = c * (0.50f + 0.16f * n.Y + 0.62f * direct);
            float spark = shine * (float)Math.Pow(direct, 7);
            // Under a shiny lump the ground is mirrored, so the lower half gets a little light back.
            if (shine > 0.2f) lit += c * (0.22f * shine * Math.Max(0, -n.Y));
            return Vector3.Clamp(lit + new Vector3(spark * 0.55f), Vector3.Zero, Vector3.One);
        }
    }
}

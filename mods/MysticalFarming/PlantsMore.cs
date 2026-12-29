using System;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>The fruit of the crops from index 29 on: small models of what they make. All sizes are in fruit sizes.</summary>
    public sealed partial class Plants
    {
        const int FirstMore = 29;

        static readonly Vector3 FruitWood = new Vector3(0.62f, 0.42f, 0.23f), FruitIron = new Vector3(0.62f, 0.64f, 0.70f), FruitDark = new Vector3(0.20f, 0.20f, 0.23f), FruitGold = new Vector3(1f, 0.78f, 0.32f);

        /// <summary>False if the crop has none of these shapes. The color is greener while the fruit is not ripe.</summary>
        bool FruitMore(CropDef crop, Vector3 at, float r, Vector3 c)
        {
            if (crop.Index < FirstMore) return false;
            if (crop.Crux != 0) { InsaniumFruit(crop, at, r, c); return true; }
            switch (crop.Resource)
            {
                case InventoryItemIDs.Torch: TorchFruit(at, r, c); return true;
                case InventoryItemIDs.GlassWindowIron: Window(at, r, c, FruitIron * 0.85f, 0.09f, 1); return true;
                case InventoryItemIDs.GlassWindowGold: Window(at, r, c, FruitDark * 1.5f, 0.17f, 2); return true;
                case InventoryItemIDs.BrassCasing: Casings(at, r, c); return true;
                case InventoryItemIDs.LanternFancyBlock: FancyLamp(at, r, c); return true;
                case InventoryItemIDs.Crate: CrateFruit(at, r, c); return true;
                case InventoryItemIDs.IronDoor: DoorFruit(at, r, c); return true;
                case InventoryItemIDs.IronWall: WallFruit(at, r, c, StoneSkin, 0.7f); return true;
                case InventoryItemIDs.DiamondWall: WallFruit(at, r, c, CrystalSkin, 0.95f); return true;
                case InventoryItemIDs.StickyGrenade: StickyFruit(at, r, c); return true;
                case InventoryItemIDs.SpawnBasic: Beacon(at, r, c); return true;
                case InventoryItemIDs.RocketLauncher: Rocket(at, Matrix.Identity, r, c, new Vector3(0.85f, 0.25f, 0.15f), 1); return true;
                case InventoryItemIDs.RocketLauncherGuided: Rocket(at, Matrix.Identity, r, c, new Vector3(0.20f, 0.45f, 0.95f), 0.72f); return true;
                case (InventoryItemIDs)Farm.SouliumDustId: SouliumFruit(at, r, c); return true;
                case (InventoryItemIDs)HandTools.FirstFishId: FishFruit(at, r, c); return true;
                case InventoryItemIDs.C4: Charge(at, r, c); return true;
                default: return ElementFruit(crop.Index - Elements.FirstCrop, at, r, c);
            }
        }

        /// <summary>A box from one corner to the other, in fruit sizes above the stem.</summary>
        void Brick(Vector3 at, float r, Matrix tilt, Vector3 min, Vector3 max, Vector3 c, Vector2 skin, float shine)
        {
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 n = axis == 0 ? Vector3.UnitX : axis == 1 ? Vector3.UnitY : Vector3.UnitZ;
                    Vector3 u = axis == 0 ? Vector3.UnitZ : Vector3.UnitX, v = axis == 1 ? Vector3.UnitZ : Vector3.UnitY;
                    n *= side;
                    Vector3 middle = (min + max) / 2, half = (max - min) / 2, face = middle + n * half;
                    Vector3 light = Lit(c, Vector3.TransformNormal(n, tilt), shine);
                    Vector3 du = u * half, dv = v * half;
                    Quad(Corner(at + Vector3.Transform(face - du + dv, tilt) * r, light, skin, 0, 0), Corner(at + Vector3.Transform(face + du + dv, tilt) * r, light, skin, 1, 0),
                        Corner(at + Vector3.Transform(face + du - dv, tilt) * r, light, skin, 1, 1), Corner(at + Vector3.Transform(face - du - dv, tilt) * r, light, skin, 0, 1));
                }
        }

        void Brick(Vector3 at, float r, float x0, float y0, float z0, float x1, float y1, float z1, Vector3 c, Vector2 skin, float shine)
        {
            Brick(at, r, Matrix.Identity, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), c, skin, shine);
        }

        void TorchFruit(Vector3 at, float r, Vector3 c)
        {
            int sides = _far ? 4 : 8;
            Spin(at, r, FruitWood * 0.9f, StoneSkin, sides, false, 0, 0, 0, 0.20f, 0, 0.27f, 1.25f, 0, 1.25f);
            Spin(at, r, FruitDark, StoneSkin, sides, false, 0.3f, 0.36f, 1.05f, 0.42f, 1.42f, 0.30f, 1.46f, 0, 1.46f);
            // The flame shines by itself, so its color is brighter than the light can make it.
            Spin(at, r, c * 1.7f, CrystalSkin, sides, false, 0, 0.20f, 1.42f, 0.48f, 1.72f, 0.42f, 2.05f, 0.17f, 2.55f, 0, 2.95f);
            if (_far) return;
            Spin(at + new Vector3(0.22f, 0, 0.20f) * r, r, new Vector3(2.2f, 1.9f, 0.9f), CrystalSkin, 6, false, 0, 0.10f, 1.50f, 0.26f, 1.72f, 0.18f, 2.00f, 0, 2.35f);
            Spin(at + new Vector3(-0.24f, 0, 0.12f) * r, r, new Vector3(2.0f, 1.3f, 0.4f), CrystalSkin, 6, false, 0, 0.08f, 1.52f, 0.20f, 1.74f, 0, 2.25f);
        }

        /// <summary>Panes in a square frame, facing +Z and -Z.</summary>
        void Window(Vector3 at, float r, Vector3 glass, Vector3 frame, float bar, int bolts)
        {
            const float w = 1.0f, h = 2.1f, d = 0.17f;
            Brick(at, r, -w + 0.05f, 0.05f, -d * 0.45f, w - 0.05f, h - 0.05f, d * 0.45f, glass * 1.15f, CrystalSkin, 0.95f);
            Brick(at, r, -w, 0, -d, w, bar * 2, d, frame, StoneSkin, 0.7f);
            Brick(at, r, -w, h - bar * 2, -d, w, h, d, frame, StoneSkin, 0.7f);
            Brick(at, r, -w, 0, -d, -w + bar * 2, h, d, frame, StoneSkin, 0.7f);
            Brick(at, r, w - bar * 2, 0, -d, w, h, d, frame, StoneSkin, 0.7f);
            if (_far) return;
            Brick(at, r, -bar * 0.6f, 0, -d * 0.8f, bar * 0.6f, h, d * 0.8f, frame, StoneSkin, 0.7f);
            Brick(at, r, -w, h / 2 - bar * 0.6f, -d * 0.8f, w, h / 2 + bar * 0.6f, d * 0.8f, frame, StoneSkin, 0.7f);
            if (bolts < 2) return;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 * 2 - 1) * (w - bar), y = i / 2 == 0 ? bar : h - bar;
                Brick(at, r, x - 0.08f, y - 0.08f, -d - 0.06f, x + 0.08f, y + 0.08f, d + 0.06f, FruitGold, StoneSkin, 0.9f);
            }
        }

        /// <summary>Three empty shells, dark inside.</summary>
        void Casings(Vector3 at, float r, Vector3 c)
        {
            for (int i = 0; i < (_far ? 2 : 3); i++)
            {
                Matrix tilt = Matrix.CreateRotationZ(-0.28f) * Matrix.CreateRotationY(i * MathHelper.TwoPi / 3 + 0.5f);
                int sides = _far ? 5 : 9;
                float size = r * (i == 0 ? 1.05f : 0.9f);
                Vector3 foot = at + new Vector3((float)Math.Cos(-i * MathHelper.TwoPi / 3 - 0.5f), 0, (float)Math.Sin(-i * MathHelper.TwoPi / 3 - 0.5f)) * (r * 0.36f);
                Spin(foot, tilt, size, c * 1.15f, StoneSkin, sides, false, 0.9f, 0, 0, 0.42f, 0, 0.42f, 0.14f, 0.32f, 0.20f, 0.37f, 0.28f, 0.37f, 1.45f, 0.29f, 1.62f, 0.29f, 1.95f, 0.21f, 1.95f);
                Spin(foot, tilt, size, new Vector3(0.10f, 0.07f, 0.04f), StoneSkin, sides, false, 0, 0.21f, 1.95f, 0, 1.80f);
            }
        }

        /// <summary>A round glass lantern in golden rings.</summary>
        void FancyLamp(Vector3 at, float r, Vector3 c)
        {
            int sides = _far ? 6 : 10;
            Spin(at, r, FruitGold, StoneSkin, sides, false, 0.9f, 0, 0, 0.62f, 0, 0.74f, 0.12f, 0.60f, 0.26f, 0.42f, 0.32f);
            Spin(at, r, c * 1.6f, CrystalSkin, sides, false, 0.9f, 0.42f, 0.30f, 0.82f, 0.62f, 0.94f, 1.02f, 0.82f, 1.42f, 0.42f, 1.74f);
            Spin(at, r, FruitGold, StoneSkin, sides, false, 0.9f, 0.42f, 1.70f, 0.64f, 1.78f, 0.60f, 1.92f, 0.24f, 2.12f, 0.16f, 2.34f, 0, 2.38f);
            if (_far) return;
            for (int i = 0; i < 4; i++)
            {
                Matrix turn = Matrix.CreateRotationY(i * MathHelper.PiOver2 + 0.4f);
                float[] x = { 0.55f, 0.88f, 1.0f, 0.88f, 0.55f }, y = { 0.24f, 0.60f, 1.02f, 1.44f, 1.80f };
                for (int k = 0; k + 1 < x.Length; k++)
                {
                    float a = (float)Math.Atan2(y[k + 1] - y[k], x[k + 1] - x[k]), long_ = (float)Math.Sqrt((x[k + 1] - x[k]) * (x[k + 1] - x[k]) + (y[k + 1] - y[k]) * (y[k + 1] - y[k]));
                    Brick(at, r, Matrix.CreateRotationZ(a) * Matrix.CreateTranslation(x[k], y[k], 0) * turn, new Vector3(0, -0.05f, -0.06f), new Vector3(long_, 0.05f, 0.06f), FruitGold, StoneSkin, 0.9f);
                }
            }
        }

        void CrateFruit(Vector3 at, float r, Vector3 c)
        {
            const float w = 0.88f, h = 1.7f, b = 0.13f;
            Brick(at, r, -w, 0.04f, -w, w, h - 0.04f, w, c * 0.80f, StoneSkin, 0);
            if (_far) return;
            Vector3 trim = c * 1.25f;
            for (int i = 0; i < 4; i++)
            {
                Matrix turn = Matrix.CreateRotationY(i * MathHelper.PiOver2);
                const float o = w + 0.06f;
                Brick(at, r, turn, new Vector3(-o, 0, o - b * 1.6f), new Vector3(-o + b * 2, h, o), trim, StoneSkin, 0);
                Brick(at, r, turn, new Vector3(-o + b * 2, 0, o - b), new Vector3(o - b, b * 2, o), trim, StoneSkin, 0);
                Brick(at, r, turn, new Vector3(-o + b * 2, h - b * 2, o - b), new Vector3(o - b, h, o), trim, StoneSkin, 0);
                // A board from corner to corner.
                Brick(at, r, Matrix.CreateRotationZ(0.78f) * Matrix.CreateTranslation(0, h / 2, 0) * turn, new Vector3(-0.86f, -0.12f, w), new Vector3(0.86f, 0.12f, w + 0.04f), trim * 0.92f, StoneSkin, 0);
            }
            Brick(at, r, -0.16f, h * 0.78f, w, 0.16f, h * 0.98f, w + 0.12f, FruitIron, StoneSkin, 0.8f);
        }

        void DoorFruit(Vector3 at, float r, Vector3 c)
        {
            const float w = 0.70f, h = 2.5f, d = 0.13f;
            Brick(at, r, -w, 0, -d, w, h, d, c, StoneSkin, 0.6f);
            if (_far) return;
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * (d + 0.02f);
                // Two sunken panels, a barred window, hinges and a handle.
                Brick(at, r, -w * 0.72f, 0.22f, Math.Min(0, z), w * 0.72f, 1.02f, Math.Max(0, z), c * 0.62f, StoneSkin, 0.4f);
                Brick(at, r, -w * 0.58f, 0.36f, Math.Min(0, z * 1.35f), w * 0.58f, 0.88f, Math.Max(0, z * 1.35f), c * 1.1f, StoneSkin, 0.7f);
                Brick(at, r, -w * 0.72f, 1.45f, Math.Min(0, z), w * 0.72f, 2.25f, Math.Max(0, z), FruitDark * 0.6f, StoneSkin, 0);
                for (int i = -1; i <= 1; i++) Brick(at, r, i * 0.24f - 0.05f, 1.45f, Math.Min(0, z * 1.4f), i * 0.24f + 0.05f, 2.25f, Math.Max(0, z * 1.4f), FruitIron, StoneSkin, 0.8f);
                Brick(at, r, w * 0.56f, 1.12f, Math.Min(0, z * 2.2f), w * 0.86f, 1.34f, Math.Max(0, z * 2.2f), FruitGold, StoneSkin, 0.9f);
            }
            for (int i = 0; i < 2; i++) Brick(at, r, -w - 0.08f, 0.35f + i * 1.5f, -d - 0.05f, -w + 0.14f, 0.65f + i * 1.5f, d + 0.05f, FruitDark * 1.4f, StoneSkin, 0.6f);
        }

        /// <summary>Three courses of bricks, or cut stones for the diamond wall.</summary>
        void WallFruit(Vector3 at, float r, Vector3 c, Vector2 skin, float shine)
        {
            const float w = 1.05f, d = 0.36f, row = 0.62f, gap = 0.05f;
            if (_far) { Brick(at, r, -w, 0, -d, w, row * 3, d, c, skin, shine); return; }
            Brick(at, r, -w + 0.06f, 0.04f, -d + 0.07f, w - 0.06f, row * 3 - 0.06f, d - 0.07f, c * 0.35f, StoneSkin, 0);
            for (int i = 0; i < 3; i++)
            {
                float[] cuts = i == 1 ? new[] { -w, -0.52f, 0.52f, w } : new[] { -w, 0, w };
                for (int k = 0; k + 1 < cuts.Length; k++)
                    Brick(at, r, cuts[k] + (k == 0 ? 0 : gap), i * row, -d, cuts[k + 1] - (k + 2 == cuts.Length ? 0 : gap), (i + 1) * row - gap * 1.6f, d, c * (0.92f + 0.13f * ((i + k) % 2)), skin, shine);
            }
            if (skin != CrystalSkin) return;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                    Spin(at + new Vector3(i == 1 ? 0 : i == 0 ? 0.5f : -0.5f, row * (i + 0.45f), side * d) * r, Matrix.CreateRotationX(side * MathHelper.PiOver2), r, c * 1.35f, CrystalSkin, 6, true, 0.95f, 0.27f, 0, 0.17f, 0.13f, 0, 0.15f);
        }

        void StickyFruit(Vector3 at, float r, Vector3 c)
        {
            Ball(at, r * 0.92f, new Vector3(0.36f, 0.40f, 0.34f), 0.4f, 0, 3);
            // Slime runs down from the top and hangs in drops.
            Vector3 middle = at + Vector3.Up * r * 0.86f;
            Round(middle, c * 1.2f, CrystalSkin, false, 0.95f, delegate(Vector3 w)
            {
                double turn = Math.Atan2(w.Z, w.X);
                float low = -0.25f + 0.42f * (float)Math.Sin(turn * 3 + 0.6) + 0.18f * (float)Math.Sin(turn * 5);
                float thick = w.Y > low ? 1.02f : 0.84f;
                return w * r * thick;
            });
            Spin(at, r, FruitDark * 1.6f, StoneSkin, _far ? 4 : 8, false, 0.6f, 0.36f, 1.62f, 0.36f, 1.95f, 0.22f, 2.0f, 0.22f, 2.2f, 0, 2.2f);
            if (_far) return;
            Brick(at, r, Matrix.CreateRotationZ(-0.62f) * Matrix.CreateTranslation(0.1f, 2.15f, 0), new Vector3(0, -0.06f, -0.12f), new Vector3(0.95f, 0.06f, 0.12f), FruitIron, StoneSkin, 0.8f);
            Ball(at + new Vector3(0.80f, 0.02f, 0.45f) * r, r * 0.20f, c * 1.2f, 0.95f, 0, 1);
            Ball(at + new Vector3(-0.62f, -0.12f, 0.66f) * r, r * 0.16f, c * 1.2f, 0.95f, 0, 1);
        }

        /// <summary>A stone foot with a crystal that floats inside a golden ring.</summary>
        void Beacon(Vector3 at, float r, Vector3 c)
        {
            int sides = _far ? 4 : 8;
            Spin(at, r, FruitIron * 0.75f, StoneSkin, sides, true, 0.2f, 0, 0, 0.98f, 0, 0.98f, 0.20f, 0.70f, 0.28f, 0.70f, 0.46f, 0, 0.46f);
            Spin(at, r, c * 1.8f, CrystalSkin, sides, true, 0, 0.50f, 0.46f, 0.44f, 0.54f, 0, 0.54f);
            Spin(at, r, c * 1.6f, CrystalSkin, _far ? 4 : 6, true, 0.95f, 0, 0.72f, 0.46f, 1.35f, 0, 2.35f);
            if (_far) return;
            Spin(at, Matrix.CreateRotationX(0.22f) * Matrix.CreateRotationZ(0.16f), r, FruitGold, StoneSkin, 14, false, 0.9f, 0.80f, 1.36f, 0.92f, 1.30f, 0.98f, 1.40f, 0.90f, 1.50f, 0.80f, 1.44f, 0.80f, 1.36f);
        }

        /// <summary>A rocket that stands on its fins. Slim is its width.</summary>
        void Rocket(Vector3 at, Matrix tilt, float r, Vector3 c, Vector3 nose, float slim)
        {
            int sides = _far ? 5 : 10;
            float w = 0.50f * slim, tall = 1.55f + (1 - slim) * 0.9f;
            Spin(at, tilt, r, FruitDark, StoneSkin, sides, false, 0.5f, 0, 0.06f, w * 0.85f, 0, w * 0.6f, 0.28f);
            Spin(at, tilt, r, c, StoneSkin, sides, false, 0.6f, w * 0.7f, 0.24f, w, 0.42f, w, tall);
            Spin(at, tilt, r, nose, StoneSkin, sides, false, 0.8f, w, tall, w * 0.86f, tall + 0.32f, w * 0.48f, tall + 0.66f, 0, tall + 0.92f);
            if (_far) return;
            Spin(at, tilt, r, slim < 1 ? nose : new Vector3(0.95f, 0.80f, 0.25f), StoneSkin, sides, false, 0.6f, w + 0.02f, tall - 0.42f, w + 0.02f, tall - 0.24f);
            for (int i = 0; i < 4; i++)
            {
                Matrix turn = Matrix.CreateRotationY(i * MathHelper.PiOver2 + 0.45f) * tilt;
                Fin(at, turn, r, nose * 0.9f, w * 0.9f, 0.98f, 0.30f, 1.02f, 0.02f, 0.42f);
                if (slim < 1) Fin(at, turn, r, c * 0.75f, w * 0.9f, 0.70f, tall - 0.80f, tall - 0.46f, tall - 0.82f, tall - 0.68f);
            }
        }

        /// <summary>A thin plate from the body (x0) outwards (x1), with its lower and upper edge at both ends.</summary>
        void Fin(Vector3 at, Matrix turn, float r, Vector3 c, float x0, float x1, float low0, float high0, float low1, float high1)
        {
            const float t = 0.05f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 light = Lit(c, Vector3.TransformNormal(Vector3.UnitZ * side, turn), 0.4f);
                Quad(Corner(at + Vector3.Transform(new Vector3(x0, high0, side * t), turn) * r, light, StoneSkin, 0, 0), Corner(at + Vector3.Transform(new Vector3(x1, high1, side * t), turn) * r, light, StoneSkin, 1, 0),
                    Corner(at + Vector3.Transform(new Vector3(x1, low1, side * t), turn) * r, light, StoneSkin, 1, 1), Corner(at + Vector3.Transform(new Vector3(x0, low0, side * t), turn) * r, light, StoneSkin, 0, 1));
            }
            float[] x = { x0, x1, x1, x0 }, y = { high0, high1, low1, low0 };
            for (int i = 0; i < 3; i++)
            {
                Vector3 n = Vector3.Normalize(new Vector3(y[i] - y[i + 1], x[i + 1] - x[i], 0));
                Vector3 light = Lit(c * 1.1f, Vector3.TransformNormal(n, turn), 0.4f);
                Quad(Corner(at + Vector3.Transform(new Vector3(x[i], y[i], -t), turn) * r, light, StoneSkin, 0, 0), Corner(at + Vector3.Transform(new Vector3(x[i + 1], y[i + 1], -t), turn) * r, light, StoneSkin, 1, 0),
                    Corner(at + Vector3.Transform(new Vector3(x[i + 1], y[i + 1], t), turn) * r, light, StoneSkin, 1, 1), Corner(at + Vector3.Transform(new Vector3(x[i], y[i], t), turn) * r, light, StoneSkin, 0, 1));
            }
        }

        /// <summary>Four pale bars held by a dark strap, with a timer and a wire.</summary>
        void Charge(Vector3 at, float r, Vector3 c)
        {
            if (_far) { Brick(at, r, -0.85f, 0, -0.45f, 0.85f, 1.35f, 0.45f, c, StoneSkin, 0); return; }
            for (int i = 0; i < 4; i++)
            {
                float y = i / 2 * 0.66f, x = i % 2 == 0 ? -0.86f : 0.03f;
                Brick(at, r, x, y, -0.46f, x + 0.83f, y + 0.62f, 0.46f, c * (1 + 0.08f * (i % 3 - 1)), StoneSkin, 0.1f);
            }
            for (int side = -1; side <= 1; side += 2) Brick(at, r, side * 0.56f - 0.09f, -0.03f, -0.50f, side * 0.56f + 0.09f, 1.33f, 0.50f, FruitDark, StoneSkin, 0.2f);
            Brick(at, r, -0.36f, 0.40f, 0.44f, 0.36f, 1.02f, 0.66f, FruitDark * 1.5f, StoneSkin, 0.6f);
            Brick(at, r, -0.26f, 0.66f, 0.60f, 0.26f, 0.92f, 0.69f, new Vector3(2.2f, 0.25f, 0.15f), CrystalSkin, 0);
            Brick(at, r, -0.20f, 0.48f, 0.60f, -0.06f, 0.58f, 0.70f, new Vector3(0.3f, 1.4f, 0.3f), CrystalSkin, 0);
            Vector3[] wire = { new Vector3(0.30f, 1.0f, 0.55f), new Vector3(0.42f, 1.55f, 0.40f), new Vector3(0.20f, 1.75f, 0.05f), new Vector3(-0.15f, 1.60f, -0.15f), new Vector3(-0.25f, 1.28f, -0.15f) };
            for (int i = 0; i + 1 < wire.Length; i++)
            {
                Vector3 way = wire[i + 1] - wire[i];
                float a = (float)Math.Atan2(way.X, way.Z), b = (float)Math.Asin(way.Y / way.Length());
                Brick(at, r, Matrix.CreateRotationX(-b) * Matrix.CreateRotationY(a) * Matrix.CreateTranslation(wire[i]), new Vector3(-0.045f, -0.045f, -0.02f), new Vector3(0.045f, 0.045f, way.Length() + 0.02f),
                    new Vector3(0.85f, 0.18f, 0.14f), StoneSkin, 0.4f);
            }
        }
    }
}

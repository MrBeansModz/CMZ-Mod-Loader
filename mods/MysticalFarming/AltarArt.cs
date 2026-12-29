using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>The textures of the altars, and flat pictures of all items, also of the game's own.</summary>
    static class AltarArt
    {
        internal static Texture2D Skin, Star, Circle, Beam;
        internal static readonly Dictionary<int, Texture2D> Icons = new Dictionary<int, Texture2D>();

        internal static void Paint()
        {
            Art.Paint(DrawSkin, delegate(Texture2D t) { Skin = t; });
            Art.PaintExact(DrawStar, delegate(Texture2D t) { Star = t; });
            Art.PaintExact(DrawCircle, delegate(Texture2D t) { Circle = t; });
            Art.PaintExact(DrawBeam, delegate(Texture2D t) { Beam = t; });
            Icon(Altar.PedestalId, IconPainter.AltarPedestal);
            Icon(Altar.AltarId, delegate { return IconPainter.AltarStone(false); });
            Icon(Altar.AwakeningId, delegate { return IconPainter.AltarStone(true); });
            Icon(Altar.VesselId, IconPainter.EssenceVessel);
            Icon(Altar.WandId, IconPainter.InfusionWand);
            Icon(Crystals.CrystalId, delegate { return IconPainter.InfusionCrystal(false); });
            Icon(Crystals.MasterId, delegate { return IconPainter.InfusionCrystal(true); });
        }

        static void Icon(int id, Func<Color[]> paint) { Art.Paint(paint, delegate(Texture2D t) { Icons[id] = t; }); }

        // ---- textures ----

        const int SkinSize = 512, Half = SkinSize / 2;

        /// <summary>Four gray pictures that the colors of the models are multiplied with: stone, metal, crystal, and plain white.</summary>
        internal static Color[] DrawSkin()
        {
            Color[] px = new Color[SkinSize * SkinSize];
            for (int y = 0; y < SkinSize; y++)
                for (int x = 0; x < SkinSize; x++)
                {
                    float u = x % Half / (float)Half * 32, v = y % Half / (float)Half * 32, k = 1;
                    int part = y / Half * 2 + x / Half;
                    if (part == 0)
                    {
                        float edge, middle, id, soft = Noise.Fractal(u * 0.5f, v * 0.5f, 16, 71, 4), grain = Noise.Fractal(u * 3, v * 3, 96, 73, 3);
                        Noise.Cells(u * 0.35f + soft, v * 0.35f + soft, 0x4000, 75, out edge, out middle, out id);
                        k = 0.70f + 0.26f * soft + 0.20f * grain;
                        if (edge < 0.030f && id > 0.45f) k *= 0.62f + 11 * edge;     // fine cracks
                        if (Noise.Hash(x, y, 77) > 0.992f) k *= 0.8f;
                    }
                    else if (part == 1) k = 0.74f + 0.18f * Noise.Fractal(u * 0.5f, v * 0.5f, 16, 81, 3) + 0.16f * Noise.Fractal(u * 0.7f, v * 7, 224, 83, 2);
                    else if (part == 2)
                    {
                        float edge, middle, id, bend = Noise.Fractal(u * 0.4f, v * 0.4f, 16, 91, 3);
                        Noise.Cells(u * 0.5f + bend * 2, v * 0.3f + bend * 2, 0x4000, 93, out edge, out middle, out id);
                        k = 0.60f + 0.30f * id + 0.15f * bend + (edge < 0.07f ? 0.25f : 0);
                    }
                    px[y * SkinSize + x] = new Color(new Vector3(MathHelper.Clamp(k, 0, 1)));
                }
            return px;
        }

        /// <summary>Soft light with a bright core and four faint rays.</summary>
        internal static Color[] DrawStar()
        {
            const int size = 64;
            return Draw(size, delegate(float x, float y)
            {
                float r = (float)Math.Sqrt(x * x + y * y), soft = Math.Max(0, 1 - r);
                float rays = Math.Max(0, 1 - Math.Abs(x) * 14) * Math.Max(0, 1 - Math.Abs(y)) + Math.Max(0, 1 - Math.Abs(y) * 14) * Math.Max(0, 1 - Math.Abs(x));
                return 0.55f * soft * soft + 0.9f * (float)Math.Pow(soft, 7) + 0.35f * rays * soft * soft;
            }, false);
        }

        internal static Color[] DrawBeam()
        {
            return Draw(64, delegate(float x, float y)
            {
                float across = Math.Max(0, 1 - Math.Abs(y)), ends = Math.Min(1, (1 - Math.Abs(x)) * 6);
                return ends * (0.45f * across * across + 0.8f * (float)Math.Pow(across, 9)) * (0.85f + 0.15f * (float)Math.Sin(x * 25));
            }, false);
        }

        /// <summary>Two rings with signs in between, a star of eight points and a small ring in the middle.</summary>
        internal static Color[] DrawCircle()
        {
            return Draw(512, delegate(float x, float y)
            {
                float r = (float)Math.Sqrt(x * x + y * y), a = (float)Math.Atan2(y, x);
                float d = Math.Min(Math.Min(Math.Abs(r - 0.955f) - 0.018f, Math.Abs(r - 0.755f) - 0.014f), Math.Abs(r - 0.19f) - 0.015f);
                // Two squares, one of them turned.
                for (int i = 0; i < 2; i++)
                {
                    float t = i * MathHelper.PiOver4, c = (float)Math.Cos(t), s = (float)Math.Sin(t);
                    float square = Math.Max(Math.Abs(x * c + y * s), Math.Abs(y * c - x * s));
                    if (r < 0.755f) d = Math.Min(d, Math.Abs(square - 0.52f) - 0.011f);
                }
                if (r > 0.755f && r < 0.955f)
                {
                    float turn = (a + MathHelper.Pi) / MathHelper.TwoPi * 16;
                    int n = Math.Min(15, (int)turn);
                    d = Math.Min(d, Sign(n, (turn - n - 0.5f) * 0.335f, 0.855f - r) - 0.012f);
                }
                if (r < 0.52f && r > 0.19f)
                {
                    float turn = (a + MathHelper.Pi) / MathHelper.PiOver4;
                    d = Math.Min(d, Math.Max(Math.Abs((turn - (float)Math.Round(turn)) * MathHelper.PiOver4 * r) - 0.009f, r - 0.40f));
                }
                return MathHelper.Clamp(0.5f - d * 128, 0, 1);
            }, true);
        }

        static readonly float[][] Signs =
        {
            new[] { -3f, 6, -3, -6, -3, -6, 3, -2, 3, -2, -3, 2 }, new[] { 0f, 6, 0, -6, 0, -6, -4, -1, 0, -6, 4, -1 }, new[] { -3f, 6, -3, -6, 3, 6, 3, -6, -3, -2, 3, 2 },
            new[] { 0f, -6, 4, 0, 4, 0, 0, 6, 0, 6, -4, 0, -4, 0, 0, -6 }, new[] { -3f, -6, 3, 6, 3, -6, -3, 6, -3, -6, 3, -6 }, new[] { -4f, 6, 0, -6, 0, -6, 4, 6, -2, 1, 2, 1 },
            new[] { -4f, -6, 4, -6, 0, -6, 0, 6, -4, 1, 0, 4 }, new[] { -2f, -6, -2, 6, -2, -6, 4, -4, -2, 0, 4, -2 }
        };

        /// <summary>The distance to the strokes of a sign that is about 0.13 high.</summary>
        static float Sign(int n, float x, float y)
        {
            float[] s = Signs[n % Signs.Length];
            float best = 1;
            for (int i = 0; i < s.Length; i += 4)
            {
                Vector2 a = new Vector2(s[i], s[i + 1]) * 0.0105f, b = new Vector2(s[i + 2], s[i + 3]) * 0.0105f, p = new Vector2(x, y);
                float t = MathHelper.Clamp(Vector2.Dot(p - a, b - a) / (b - a).LengthSquared(), 0, 1);
                best = Math.Min(best, Vector2.Distance(p, a + (b - a) * t));
            }
            return best;
        }

        /// <summary>White that is as strong as the function says, from -1 to 1. See-through pictures get it as alpha, the others are black in between.</summary>
        static Color[] Draw(int size, Func<float, float, float> light, bool seeThrough)
        {
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float k = MathHelper.Clamp(light((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1), 0, 1);
                    px[y * size + x] = seeThrough ? new Color(1f, 1f, 1f, 1f) * k : new Color(k, k, k, 1f);
                }
            return px;
        }

        // ---- pictures of items ----

        const int LargestTries = 20;
        static readonly Dictionary<int, Texture2D> Copies = new Dictionary<int, Texture2D>();
        static int _tries;

        /// <summary>
        /// The picture of an item, or null. Our own items have one. The game draws its items onto one big sheet when it starts:
        /// a copy of one field of that is made once, so nothing here depends on a render target that may lose its content.
        /// </summary>
        internal static Texture2D PictureOf(int id)
        {
            InventoryItem.InventoryItemClass c = InventoryItem.GetClass((InventoryItemIDs)id);
            CustomItemClass own = c as CustomItemClass;
            if (own != null && own.Icon != null && !own.Icon.IsDisposed) return own.Icon;
            if (c == null || own != null) id = (int)InventoryItemIDs.Coal;     // as the loader does for items without an icon

            Texture2D copy;
            if (Copies.TryGetValue(id, out copy) && !copy.IsDisposed) return copy;
            RenderTarget2D large = InventoryItem._2DImagesLarge, sheet = large != null && !large.IsDisposed && !large.IsContentLost ? large : InventoryItem._2DImages;
            if (sheet == null || sheet.IsDisposed || sheet.IsContentLost || _tries >= LargestTries) return null;
            Rectangle field = Field(id, sheet.Width);
            if (field.Bottom > sheet.Height) return null;
            _tries++;       // counts only failures: see below
            Color[] px = new Color[field.Width * field.Height];
            sheet.GetData(0, field, px, 0, px.Length);
            copy = new Texture2D(sheet.GraphicsDevice, field.Width, field.Height, false, SurfaceFormat.Color);
            copy.SetData(Solid(px));
            Copies[id] = copy;
            _tries--;
            return copy;
        }

        /// <summary>Eight items in a row, as in InventoryItemClass.Draw2D.</summary>
        internal static Rectangle Field(int id, int sheetWidth)
        {
            int size = sheetWidth / 8;
            return new Rectangle((id & 7) * size, id / 8 * size, size, size);
        }

        /// <summary>The sheet may hold any alpha where something was drawn. Here it is either there or not.</summary>
        internal static Color[] Solid(Color[] px)
        {
            for (int i = 0; i < px.Length; i++)
                px[i] = px[i].A > 60 || px[i].R + px[i].G + px[i].B > 60 ? new Color(px[i].R, px[i].G, px[i].B, (byte)255) : new Color(0, 0, 0, 0);
            return px;
        }
    }
}

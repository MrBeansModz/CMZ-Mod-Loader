using System;
using System.Threading.Tasks;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;

namespace MoreBlocks
{
    /// <summary>Draws the inventory pictures of blocks, slabs and stairs, seen from above a corner.</summary>
    static class Icons
    {
        public const int Size = 128;
        const int Fine = 3;     // each dot is the mean of 3 x 3

        static readonly Matrix Turn = Matrix.CreateRotationY(MathHelper.ToRadians(-38)) * Matrix.CreateRotationX(MathHelper.ToRadians(28));
        static readonly Vector3 Ahead = Vector3.TransformNormal(new Vector3(0, 0, -1), Matrix.Invert(Turn));

        /// <param name="picture">The block's picture, square.</param>
        public static Color[] Draw(int solid, Color[] picture)
        {
            int side = (int)Math.Sqrt(picture.Length);
            Matrix back = Matrix.Invert(Turn);
            float lift = solid == 0xFF || (solid & 0xCC) != 0 ? 0 : -0.25f;       // a slab sits in the middle of its icon
            Color[] o = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float r = 0, g = 0, b = 0;
                    int hits = 0;
                    for (int s = 0; s < Fine * Fine; s++)
                    {
                        Vector3 from = new Vector3(((x + (s % Fine + 0.5f) / Fine) / Size - 0.5f) * 1.66f, (0.5f - (y + (s / Fine + 0.5f) / Fine) / Size) * 1.66f, 3);
                        Vector3 color;
                        if (!Look(solid, Vector3.Transform(from, back) + new Vector3(0.5f, 0.5f + lift, 0.5f), picture, side, out color)) continue;
                        hits++;
                        r += color.X; g += color.Y; b += color.Z;
                    }
                    // SpriteBatch expects colours already multiplied by their alpha.
                    float all = Fine * Fine;
                    o[y * Size + x] = new Color((int)Math.Min(255, r / all), (int)Math.Min(255, g / all), (int)Math.Min(255, b / all), 255 * hits / (Fine * Fine));
                }
            return o;
        }

        /// <summary>Follows one line of sight through the eighths of the block. The nearest face wins.</summary>
        static bool Look(int solid, Vector3 from, Color[] picture, int side, out Vector3 color)
        {
            float nearest = float.MaxValue;
            color = Vector3.Zero;
            for (int plane = 0; plane < 6; plane++)
            {
                int axis = plane / 2;
                float ahead = axis == 0 ? Ahead.X : axis == 1 ? Ahead.Y : Ahead.Z, start = axis == 0 ? from.X : axis == 1 ? from.Y : from.Z;
                int layer = ahead < 0 ? 1 + plane % 2 : plane % 2;       // the planes whose faces look this way
                float t = (layer * 0.5f - start) / ahead;
                if (t <= 0 || t >= nearest) continue;
                Vector3 p = from + Ahead * t;
                float a = axis == 0 ? p.Z : p.X, b = axis == 1 ? p.Z : p.Y;
                if (a < 0 || b < 0 || a >= 1 || b >= 1) continue;
                int i = (int)(a * 2), j = (int)(b * 2), inside = ahead < 0 ? layer - 1 : layer, outside = ahead < 0 ? layer : layer - 1;
                if (!Has(solid, axis, inside, i, j) || Has(solid, axis, outside, i, j)) continue;
                nearest = t;
                Color c = picture[Math.Min(side - 1, (int)((axis == 1 ? b : 1 - b) * side)) * side + Math.Min(side - 1, (int)(a * side))];
                float light = axis == 1 ? 1.25f : axis == 2 ? 0.95f : 0.68f;
                color = new Vector3(c.R, c.G, c.B) * light;
            }
            return nearest < float.MaxValue;
        }

        static bool Has(int solid, int axis, int layer, int i, int j)
        {
            return axis == 0 ? ShapeMesh.Has(solid, layer, j, i) : axis == 1 ? ShapeMesh.Has(solid, i, layer, j) : ShapeMesh.Has(solid, i, j, layer);
        }
    }
}

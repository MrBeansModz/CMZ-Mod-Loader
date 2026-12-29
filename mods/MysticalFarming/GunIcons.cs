using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Pictures of the 3D guns, drawn by a small rasterizer. Needs no graphics device.</summary>
    static class GunIcons
    {
        const int Size = IconPainter.Size, Fine = 3, Grid = Size * Fine;

        public static Color[] Draw(GunKind kind, Color tier)
        {
            int glowStart;
            VertexPositionColor[] v = GunModels.Build(kind, tier, out glowStart);
            // Seen from the side and a bit from above, pointing up to the right.
            Matrix turn = Matrix.CreateRotationY(-MathHelper.PiOver2) * Matrix.CreateRotationY(0.35f) * Matrix.CreateRotationX(0.30f) * Matrix.CreateRotationZ(0.70f);
            return Draw(v, glowStart, turn);
        }

        /// <summary>Any model, turned so that +Z points at the viewer. What comes after glowStart is not shaded.</summary>
        internal static Color[] Draw(VertexPositionColor[] v, int glowStart, Matrix turn)
        {
            Vector3[] p = new Vector3[v.Length];
            Vector2 low = new Vector2(float.MaxValue), high = new Vector2(float.MinValue);
            for (int i = 0; i < v.Length; i++)
            {
                p[i] = Vector3.Transform(v[i].Position, turn);
                low = Vector2.Min(low, new Vector2(p[i].X, p[i].Y));
                high = Vector2.Max(high, new Vector2(p[i].X, p[i].Y));
            }
            float scale = (Grid - 6 * Fine) / Math.Max(high.X - low.X, high.Y - low.Y);
            Vector2 middle = (low + high) / 2;
            for (int i = 0; i < p.Length; i++) p[i] = new Vector3(Grid / 2f + (p[i].X - middle.X) * scale, Grid / 2f - (p[i].Y - middle.Y) * scale, p[i].Z * scale);

            float[] depth = new float[Grid * Grid];
            Vector3[] color = new Vector3[Grid * Grid];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
            for (int i = 0; i < p.Length; i += 3) Triangle(p[i], p[i + 1], p[i + 2], v[i].Color.ToVector3(), v[i + 1].Color.ToVector3(), v[i + 2].Color.ToVector3(), i >= glowStart, depth, color);

            // Shrunk to the size of an icon, with a dark outline around it so that it reads on any background.
            Color[] o = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    Vector3 sum = Vector3.Zero;
                    int solid = 0, near = 0, tested = 0;
                    for (int b = -Fine; b < 2 * Fine; b++)
                        for (int a = -Fine; a < 2 * Fine; a++)
                        {
                            int gx = x * Fine + a, gy = y * Fine + b;
                            tested++;
                            if (gx < 0 || gy < 0 || gx >= Grid || gy >= Grid || depth[gy * Grid + gx] == float.MinValue) continue;
                            near++;
                            if (a >= 0 && b >= 0 && a < Fine && b < Fine) { solid++; sum += color[gy * Grid + gx]; }
                        }
                    if (near == 0) continue;
                    float cover = solid / (float)(Fine * Fine), edge = Math.Min(1, near * 2.2f / tested), alpha = Math.Max(cover, edge * 0.9f);
                    Vector3 c = sum / (Fine * Fine) + new Vector3(0.055f, 0.050f, 0.070f) * (1 - cover);
                    o[y * Size + x] = new Color(new Vector4(Vector3.Min(c, new Vector3(alpha)), alpha));     // premultiplied, like every icon
                }
            return o;
        }

        static void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 ca, Vector3 cb, Vector3 cc, bool glows, float[] depth, Vector3[] color)
        {
            float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(area) < 1e-6f) return;
            Vector3 n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            if (n.Z < 0) n = -n;
            // The colors hold daylight already. This adds what a picture this small needs: more light, and a shine from the top left.
            float shine = glows ? 0 : 0.30f * (float)Math.Pow(Math.Max(0, Vector3.Dot(n, Vector3.Normalize(new Vector3(-0.35f, -0.60f, 0.72f)))), 6), gain = glows ? 1 : 1.35f;
            int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Math.Min(Grid - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)) + 1);
            int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Math.Min(Grid - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((px - a.X) * (c.Y - a.Y) - (py - a.Y) * (c.X - a.X)) / area, w = ((b.X - a.X) * (py - a.Y) - (b.Y - a.Y) * (px - a.X)) / area;
                    if (u < 0 || w < 0 || u + w > 1) continue;
                    float z = a.Z + u * (b.Z - a.Z) + w * (c.Z - a.Z);
                    if (z <= depth[y * Grid + x]) continue;
                    depth[y * Grid + x] = z;
                    color[y * Grid + x] = Vector3.Min(Vector3.One, (ca + u * (cb - ca) + w * (cc - ca)) * gain + new Vector3(shine));
                }
        }
    }
}

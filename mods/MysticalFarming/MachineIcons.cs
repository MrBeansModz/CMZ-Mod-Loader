using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Pictures of the machines, drawn from their 3D models when the game starts.</summary>
    static class MachineIcons
    {
        internal const int Big = 512;
        /// <summary>The color of the trim without an upgrade.</summary>
        internal static readonly Color NoTier = new Color(196, 200, 208);

        /// <summary>The texture of all machine models, which have their colors in the corners.</summary>
        internal static Color[] White()
        {
            Color[] px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.White;
            return px;
        }

        internal static Color[] Machine(Machine machine)
        {
            Color[] px = new Color[Big * Big];
            float[] depth = new float[Big * Big];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;
            Matrix view = Matrix.CreateLookAt(new Vector3(2.4f, 2.6f, 3.4f), new Vector3(0, 0.80f, 0), Vector3.Up) * Matrix.CreateOrthographic(2, 2, 0.1f, 10);
            // Fills the picture, whatever stands on top.
            BoundingBox all = new BoundingBox(new Vector3(9), new Vector3(-9));
            foreach (MachinePart part in machine.IconLook)
                if (part.Name != "water")
                    foreach (VertexPositionColorTexture v in part.Near.Corners)
                    {
                        Vector3 at = Vector3.Transform(v.Position, machine.Move(part.Name, 0.55f, 1) * view);
                        all = new BoundingBox(Vector3.Min(all.Min, at), Vector3.Max(all.Max, at));
                    }
            Vector3 size = all.Max - all.Min, middle = (all.Max + all.Min) / 2;
            view *= Matrix.CreateTranslation(-middle.X, -middle.Y, 0) * Matrix.CreateScale(1.90f / Math.Max(size.X, size.Y), 1.90f / Math.Max(size.X, size.Y), 1);
            foreach (MachinePart part in machine.IconLook)
            {
                if (part.When == false || part.Name == "water") continue;
                Color tint = part.Name == "lamp" ? new Color(110, 255, 110) : part.Name == "gem" ? new Color(190, 140, 255) : part.Tinted ? NoTier : Color.White;
                Fill(part.Near.Tinted(tint), machine.Move(part.Name, 0.55f, 1) * view, px, depth);
            }
            Outline(px, 9);
            px = IconPainter.Halve(IconPainter.Halve(px, Big), Big / 2);
            return machine.Number > 5 ? IconPainter.Halve(px, Big / 4) : px;       // newer icons are small, to save memory
        }

        internal static void Fill(VertexPositionColorTexture[] v, Matrix m, Color[] px, float[] depth)
        {
            for (int i = 0; i + 2 < v.Length; i += 3)
            {
                Vector3 a = Place(v[i].Position, m), b = Place(v[i + 1].Position, m), c = Place(v[i + 2].Position, m);
                float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                if (Math.Abs(area) < 1e-6f) continue;
                Vector3 ca = v[i].Color.ToVector3(), cb = v[i + 1].Color.ToVector3(), cc = v[i + 2].Color.ToVector3();
                int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Math.Min(Big - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)) + 1);
                int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Math.Min(Big - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float qx = x + 0.5f, qy = y + 0.5f;
                        float wb = ((qx - a.X) * (c.Y - a.Y) - (c.X - a.X) * (qy - a.Y)) / area, wc = ((b.X - a.X) * (qy - a.Y) - (qx - a.X) * (b.Y - a.Y)) / area, wa = 1 - wb - wc;
                        if (wa < 0 || wb < 0 || wc < 0) continue;
                        float z = a.Z * wa + b.Z * wb + c.Z * wc;
                        if (z >= depth[y * Big + x]) continue;
                        depth[y * Big + x] = z;
                        px[y * Big + x] = new Color((ca * wa + cb * wb + cc * wc) * 1.12f);
                    }
            }
        }

        static Vector3 Place(Vector3 p, Matrix m)
        {
            Vector3 t = Vector3.Transform(p, m);
            return new Vector3((t.X + 1) * Big / 2, (1 - t.Y) * Big / 2, t.Z);
        }

        /// <summary>A dark edge, as on the painted icons.</summary>
        internal static void Outline(Color[] px, int width)
        {
            // Distance to the shape, spread row by row and back.
            float[] d = new float[px.Length];
            for (int i = 0; i < px.Length; i++) d[i] = px[i].A > 0 ? 0 : 999;
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < px.Length; k++)
                {
                    int i = pass == 0 ? k : px.Length - 1 - k, x = i % Big, y = i / Big, way = pass == 0 ? -1 : 1;
                    bool side = x + way >= 0 && x + way < Big, row = y + way >= 0 && y + way < Big;
                    if (side) d[i] = Math.Min(d[i], d[i + way] + 1);
                    if (!row) continue;
                    d[i] = Math.Min(d[i], d[i + way * Big] + 1);
                    if (x > 0) d[i] = Math.Min(d[i], d[i + way * Big - 1] + 1.41f);
                    if (x < Big - 1) d[i] = Math.Min(d[i], d[i + way * Big + 1] + 1.41f);
                }
            for (int i = 0; i < px.Length; i++)
                if (px[i].A == 0 && d[i] < width + 1) px[i] = new Color(14, 13, 18) * Math.Min(1, width + 1 - d[i]);
        }
    }

    public sealed partial class IconPainter
    {
        /// <summary>A gear in the color of the tier with a glowing crystal in it, and one arrow head for each tier.</summary>
        public static Color[] MachineUpgrade(int tierIndex)
        {
            IconPainter p = new IconPainter();
            Color tier = Farm.TierColors[tierIndex];
            Shape gear = Circle(50, 44, 31);
            for (int k = 0; k < 4; k++) gear = Union(gear, Turned(Box(0, 0, 7, 41, 3), 50, 44, k * 0.7854f));
            p.Add(gear, 0, 10, 6, Steel(new Color(150, 154, 164)));
            p.Add(Circle(50, 44, 25), 8, 6, 5, Steel(tier));
            p.Add(Circle(50, 44, 17), 6, 1, 1, Plain(new Color(34, 32, 42), 0.3f, 0.2f));
            p.Add(Polygon(50, 28, 61, 38, 61, 50, 50, 60, 39, 50, 39, 38), 8, 12, 10, Gem(tier, 50, 44, 15));
            int count = tierIndex + 1;
            for (int k = 0; k < count; k++)
            {
                float x = 50 + (k - (count - 1) / 2f) * 13;
                p.Add(Polygon(x, 82, x + 7, 90, x + 7, 97, x, 90, x - 7, 97, x - 7, 90), 14, 4, 2.5f, Plain(Gold, 0.2f, 0.8f));
            }
            return p.Render();
        }
    }
}

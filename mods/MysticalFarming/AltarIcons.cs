using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    public sealed partial class IconPainter
    {
        static Lazy<Color[]> AltarSkin = new Lazy<Color[]>(AltarArt.DrawSkin);
        static readonly Vector3 RuneLight = new Vector3(0.35f, 1f, 0.70f), RoseLight = new Vector3(1f, 0.50f, 0.85f);

        public static Color[] AltarPedestal()
        {
            Photo p = new Photo(new Vector3(0, 0.76f, 0), 1.02f);
            p.Add(AltarModels.Pedestal, Vector3.One, Matrix.Identity);
            p.Add(AltarModels.PedestalGlow, RuneLight, Matrix.Identity);
            return p.Done();
        }

        public static Color[] AltarStone(bool awakens)
        {
            Photo p = new Photo(new Vector3(0, awakens ? 0.98f : 0.86f, 0), awakens ? 1.42f : 1.22f);
            Matrix up = Matrix.CreateRotationX(0.08f) * Matrix.CreateTranslation(0, 1.74f, 0);
            p.Add(awakens ? AltarModels.Awakening : AltarModels.Altar, Vector3.One, Matrix.Identity);
            p.Add(awakens ? AltarModels.AwakeningGlow : AltarModels.AltarGlow, awakens ? RoseLight : RuneLight, Matrix.Identity);
            if (awakens) p.Add(AltarModels.RingRose, Vector3.One, up);
            else p.Add(AltarModels.Ring, Vector3.One, up);
            return p.Done();
        }

        public static Color[] EssenceVessel()
        {
            Photo p = new Photo(new Vector3(0, 1.02f, 0), 1.22f);
            p.Add(AltarModels.Vessel, Vector3.One, Matrix.Identity);
            p.Add(AltarModels.VesselGlow, RoseLight, Matrix.Identity);
            Solid s = new Solid();
            s.Lathe(Vector3.Zero, 16, new Color(215, 215, 215), new Rectangle(1, 51, 48, 48), 0.32f, 1.185f, 0.32f, 1.55f, 0.27f, 1.57f, 0.001f, 1.575f);
            p.Add(s.Done(), Farm.TierColors[4].ToVector3() * 1.2f + new Vector3(0.12f), Matrix.Identity);
            return p.Done();
        }

        /// <summary>A golden staff with a green crystal held in two claws.</summary>
        public static Color[] InfusionWand()
        {
            IconPainter p = new IconPainter();
            const float turn = 0.7854f;
            p.Add(Turned(Box(0, 22, 3.6f, 44, 2), 50, 50, turn), 0, 6, 4, Shaft());
            for (int i = 0; i < 3; i++) p.Add(Turned(Box(0, 6 + i * 24, 5, 3, 1.5f), 50, 50, turn), 6, 4, 3, Steel(Gold));
            Shape claws = Union(Cut(Lens(-9, -30, 44, 20, 0), Lens(-5, -34, 44, 18, 0)), Cut(Lens(9, -30, 44, 20, 0), Lens(5, -34, 44, 18, 0)));
            p.Add(Turned(Polygon(0, -62, 11, -44, 8, -24, 0, -14, -8, -24, -11, -44), 50, 50, turn), 6, 12, 10, Gem(new Color(90, 235, 165), 76, 24, 20));
            p.Add(Turned(claws, 50, 50, turn), 10, 6, 4, Steel(Gold));
            p.Add(Turned(Circle(0, -10, 6), 50, 50, turn), 10, 6, 5, Steel(Gold));
            return p.Render();
        }

        /// <summary>A cut crystal in a golden ring, the master's with a crown of small ones and a brighter light.</summary>
        public static Color[] InfusionCrystal(bool master)
        {
            IconPainter p = new IconPainter();
            Color c = master ? new Color(255, 120, 200) : new Color(80, 225, 160);
            if (master)
            {
                p.Crystal(24, 76, 46, 17, -0.75f, 0, new Color(150, 110, 230));
                p.Crystal(76, 76, 46, 17, 0.75f, 0, new Color(150, 110, 230));
            }
            p.Crystal(33, 82, 50, 18, -0.38f, 3, c);
            p.Crystal(67, 82, 50, 18, 0.38f, 3, c);
            p.Crystal(50, 90, 88, 30, 0, 10, c);
            p.Add(Cut(Ellipse(50, 74, master ? 38 : 31, 12, 0), Ellipse(50, 70, master ? 31 : 25, 7.5f, 0)), 30, 7, 5, Steel(master ? new Color(240, 160, 140) : Gold));
            if (master) p.Add(Circle(50, 83, 5.5f), 40, 7, 6, Gem(Color.White, 50, 83, 6));
            return p.Render();
        }

        /// <summary>Takes a picture of our own 3D models without a graphics device.</summary>
        sealed class Photo
        {
            readonly Color[] _px = new Color[Grid * Grid];
            readonly float[] _depth = new float[Grid * Grid];
            readonly Matrix _view;

            internal Photo(Vector3 middle, float half)
            {
                _view = Matrix.CreateLookAt(middle + Vector3.Normalize(new Vector3(-0.62f, 0.62f, 1.05f)) * 5, middle, Vector3.Up) * Matrix.CreateOrthographic(half * 2, half * 2, 0.1f, 10);
                for (int i = 0; i < _depth.Length; i++) _depth[i] = float.MaxValue;
            }

            internal void Add(Mesh mesh, Vector3 tint, Matrix place) { Add(mesh.Corners, tint, place); }

            internal void Add(VertexPositionColorTexture[] v, Vector3 tint, Matrix place)
            {
                Matrix m = place * _view;
                Color[] skin = AltarSkin.Value;
                int side = (int)Math.Sqrt(skin.Length);
                for (int i = 0; i + 2 < v.Length; i += 3)
                {
                    Vector3 a = OnPicture(v[i].Position, ref m), b = OnPicture(v[i + 1].Position, ref m), c = OnPicture(v[i + 2].Position, ref m);
                    float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                    if (Math.Abs(area) < 1e-5f) continue;
                    int left = (int)Math.Max(0, Math.Min(a.X, Math.Min(b.X, c.X))), right = (int)Math.Min(Grid - 1, Math.Max(a.X, Math.Max(b.X, c.X)));
                    int top = (int)Math.Max(0, Math.Min(a.Y, Math.Min(b.Y, c.Y))), low = (int)Math.Min(Grid - 1, Math.Max(a.Y, Math.Max(b.Y, c.Y)));
                    for (int y = top; y <= low; y++)
                        for (int x = left; x <= right; x++)
                        {
                            float px = x + 0.5f - a.X, py = y + 0.5f - a.Y;
                            float s = (px * (c.Y - a.Y) - (c.X - a.X) * py) / area, t = ((b.X - a.X) * py - px * (b.Y - a.Y)) / area, r = 1 - s - t;
                            if (r < 0 || s < 0 || t < 0) continue;
                            float z = a.Z * r + b.Z * s + c.Z * t;
                            if (z >= _depth[y * Grid + x]) continue;
                            _depth[y * Grid + x] = z;
                            Vector2 uv = v[i].TextureCoordinate * r + v[i + 1].TextureCoordinate * s + v[i + 2].TextureCoordinate * t;
                            Vector3 k = v[i].Color.ToVector3() * r + v[i + 1].Color.ToVector3() * s + v[i + 2].Color.ToVector3() * t;
                            Vector3 cloth = skin[Math.Min(side - 1, (int)(uv.Y * side)) * side + Math.Min(side - 1, (int)(uv.X * side))].ToVector3();
                            // A bit brighter than in the world, because icons are small and lie on dark slots.
                            k = k * cloth * tint * 1.25f;
                            _px[y * Grid + x] = new Color(new Vector3(Shoulder(k.X), Shoulder(k.Y), Shoulder(k.Z)));
                        }
                }
            }

            static Vector3 OnPicture(Vector3 at, ref Matrix m)
            {
                Vector3 p = Vector3.Transform(at, m);
                return new Vector3((p.X + 1) * Grid / 2, (1 - p.Y) * Grid / 2, p.Z);
            }

            internal Color[] Done()
            {
                IconPainter shape = new IconPainter();
                for (int i = 0; i < _depth.Length; i++) shape._solid[i] = _depth[i] < float.MaxValue;
                for (int i = 0; i < _px.Length; i++)
                {
                    float edge = shape._solid[i] ? 0 : shape.Outline(i % Grid, i / Grid);
                    if (edge > 0) _px[i] = new Color(14, 13, 18) * edge;
                }
                return Halve(_px, Grid);
            }
        }
    }
}

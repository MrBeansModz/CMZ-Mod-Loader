using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Draws the parts of every device near the camera around the block it sits on.</summary>
    class DeviceRenderer : Entity
    {
        const float MaxDistance = 64f, DetailDistance = 18f;

        // Kept for all worlds, because every world gets a new renderer.
        static readonly Dictionary<string, ShapeBuffer> _shapes = new Dictionary<string, ShapeBuffer>(), _farShapes = new Dictionary<string, ShapeBuffer>();
        readonly List<KeyValuePair<DevicePart, Matrix>> _light = new List<KeyValuePair<DevicePart, Matrix>>();
        static GraphicsDevice _device;
        static AlphaTestEffect _effect;
        static readonly BoundingFrustum _frustum = new BoundingFrustum(Matrix.Identity);

        public DeviceRenderer()
        {
            DrawPriority = 151;     // just after the crops
            BlendState = BlendState.Opaque;
            DepthStencilState = DepthStencilState.Default;
            RasterizerState = RasterizerState.CullNone;
            SamplerState = SamplerState.AnisotropicClamp;
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (CastleMinerZGame.Instance.DrawingReflection || !Devices.Active) return;
            Farm.Guard("Drawing devices", delegate { DrawAll(device, view, projection); });
        }

        void DrawAll(GraphicsDevice device, Matrix view, Matrix projection)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            if (terrain == null || !terrain.IsReady) return;
            if (_effect == null || _effect.IsDisposed || _device != device)
            {
                _device = device;
                _shapes.Clear();
                _farShapes.Clear();
                _effect = new AlphaTestEffect(device);
                _effect.VertexColorEnabled = true;
                _effect.AlphaFunction = CompareFunction.Greater;
                _effect.ReferenceAlpha = 128;
            }
            _effect.View = view;
            _effect.Projection = projection;
            BoundingFrustum frustum = _frustum;
            frustum.Matrix = view * projection;
            Vector3 eye = Matrix.Invert(view).Translation;
            Vector3 sun = terrain.SunlightColor.ToVector3() * 0.6f + terrain.AmbientSunColor.ToVector3(), torch = terrain.TorchColor.ToVector3();

            _light.Clear();
            foreach (Device d in Devices.All)
            {
                if (d.BadChecks > 0 || d.Kind.DrawnElsewhere) continue;
                Vector3 corner = IntVector3.ToVector3(d.At), middle = corner + new Vector3(0.5f, 0.8f, 0.5f);
                float distance = Vector3.DistanceSquared(middle, eye);
                if (distance > MaxDistance * MaxDistance || !frustum.Intersects(new BoundingSphere(middle, d.Kind.Reach))) continue;
                bool far = distance > DetailDistance * DetailDistance;
                Vector3 light = Light(terrain, corner + new Vector3(0.5f), sun, torch);
                Matrix place = Matrix.CreateTranslation(corner + new Vector3(0.5f, 0, 0.5f));
                foreach (DevicePart part in d.Kind.Parts(d, Devices.Time))
                {
                    if (part.Adds) { _light.Add(new KeyValuePair<DevicePart, Matrix>(part, part.Place * place)); continue; }
                    DrawPart(device, part, part.Place * place, part.Glows ? part.Tint : light * part.Tint, far);
                }
            }
            if (_light.Count > 0)
            {
                device.BlendState = BlendState.Additive;
                device.DepthStencilState = DepthStencilState.DepthRead;
                _effect.AlphaFunction = CompareFunction.Always;
                try { foreach (KeyValuePair<DevicePart, Matrix> kv in _light) DrawPart(device, kv.Key, kv.Value, kv.Key.Tint, false); }
                finally
                {
                    _effect.AlphaFunction = CompareFunction.Greater;
                    device.BlendState = BlendState.Opaque;
                    device.DepthStencilState = DepthStencilState.Default;
                }
            }
            device.SetVertexBuffer(null);
        }

        static readonly Vector3[] Ways = { Vector3.Up, Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Backward };

        void DrawPart(GraphicsDevice device, DevicePart part, Matrix world, Vector3 color, bool far)
        {
            ShapeBuffer shape = Shape(part, far);
            if (shape == null || part.Texture == null || part.Texture.IsDisposed) return;
            _effect.World = world;
            _effect.Texture = part.Texture;
            _effect.DiffuseColor = color;
            _effect.CurrentTechnique.Passes[0].Apply();
            shape.Use(device);
            shape.Draw(device);
        }

        /// <summary>The best light of the cells above and beside it, because the block itself is dark inside.</summary>
        static Vector3 Light(BlockTerrain terrain, Vector3 middle, Vector3 sun, Vector3 torch)
        {
            Vector2 best = Vector2.Zero;
            foreach (Vector3 way in Ways)
                best = Vector2.Max(best, terrain.GetSimpleLightAtPoint(middle + way));      // (-1, -1) inside an opaque block
            return Vector3.Clamp(sun * best.X + torch * best.Y, new Vector3(0.05f), Vector3.One);
        }

        ShapeBuffer Shape(DevicePart part, bool far)
        {
            Dictionary<string, ShapeBuffer> shapes = far ? _farShapes : _shapes;
            ShapeBuffer b;
            if (shapes.TryGetValue(part.Key, out b)) return b;
            VertexPositionColorTexture[] v = part.Build(far);
            if (v.Length > 0) b = ShapeBuffer.Of(_device, v);
            return shapes[part.Key] = b;
        }
    }

    /// <summary>Builds shapes for devices. Light from the sun is baked into the colors; u and v run over the whole texture.</summary>
    public sealed class Solid
    {
        static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-0.45f, 0.75f, 0.48f));
        readonly List<VertexPositionColorTexture> _v = new List<VertexPositionColorTexture>();

        public VertexPositionColorTexture[] Done() { return _v.ToArray(); }

        /// <summary>A flat piece with four corners in order around it. Outward tells which side is lit.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color color, Rectangle? part = null)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.LengthSquared() < 1e-10f) n = Vector3.Cross(c - a, d - a);
            n.Normalize();
            if (Vector3.Dot(n, outward) < 0) n = -n;
            Color lit = new Color(color.ToVector3() * (0.55f + 0.45f * Math.Max(0, Vector3.Dot(n, Sun)) + 0.10f * n.Y));
            // The part of the texture is in hundredths of its size.
            Rectangle p = part ?? new Rectangle(0, 0, 100, 100);
            float l = (p.X + 0.5f) / 100f, r = (p.Right - 0.5f) / 100f, t = (p.Y + 0.5f) / 100f, u = (p.Bottom - 0.5f) / 100f;
            VertexPositionColorTexture va = new VertexPositionColorTexture(a, lit, new Vector2(l, t)), vb = new VertexPositionColorTexture(b, lit, new Vector2(r, t)),
                vc = new VertexPositionColorTexture(c, lit, new Vector2(r, u)), vd = new VertexPositionColorTexture(d, lit, new Vector2(l, u));
            _v.Add(va); _v.Add(vb); _v.Add(vc);
            _v.Add(va); _v.Add(vc); _v.Add(vd);
        }

        public void Box(Vector3 min, Vector3 max, Color color, Rectangle? part = null)
        {
            Vector3 a = new Vector3(min.X, max.Y, min.Z), b = new Vector3(max.X, max.Y, min.Z), c = new Vector3(max.X, max.Y, max.Z), d = new Vector3(min.X, max.Y, max.Z);
            Vector3 down = new Vector3(0, min.Y - max.Y, 0);
            Quad(a, b, c, d, Vector3.Up, color, part);
            Quad(d + down, c + down, b + down, a + down, Vector3.Down, color, part);
            Quad(d, c, c + down, d + down, Vector3.Backward, color, part);
            Quad(b, a, a + down, b + down, Vector3.Forward, color, part);
            Quad(c, b, b + down, c + down, Vector3.Right, color, part);
            Quad(a, d, d + down, a + down, Vector3.Left, color, part);
        }

        /// <summary>Turned on a lathe around a point of the ground. Profile is pairs of width and height, from the bottom up.</summary>
        public void Lathe(Vector3 foot, int sides, Color color, Rectangle? part, params float[] profile)
        {
            for (int i = 0; i + 3 < profile.Length; i += 2)
                for (int k = 0; k < sides; k++)
                {
                    float a0 = k * MathHelper.TwoPi / sides, a1 = (k + 1) * MathHelper.TwoPi / sides, am = (a0 + a1) / 2;
                    Vector3 w0 = new Vector3((float)Math.Cos(a0), 0, (float)Math.Sin(a0)), w1 = new Vector3((float)Math.Cos(a1), 0, (float)Math.Sin(a1));
                    Vector3 low = foot + new Vector3(0, profile[i + 1], 0), high = foot + new Vector3(0, profile[i + 3], 0);
                    float dw = profile[i + 2] - profile[i], dh = profile[i + 3] - profile[i + 1];
                    Quad(high + w0 * profile[i + 2], high + w1 * profile[i + 2], low + w1 * profile[i], low + w0 * profile[i],
                        new Vector3(dh * (float)Math.Cos(am), -dw, dh * (float)Math.Sin(am)), color, part);
                }
        }
    }
}

using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// The guns made in Blender (models/guns.py). The hand is at the origin, -Z is where they point, +Y is up. How the game's own
    /// gun lies in the hand is only known while the game runs, so FitTo measures it and puts ours in the same place.
    /// </summary>
    static partial class GunModels
    {
        // Both models are drawn at the size of the rifle, so that the hands hold both at the right spot.
        static readonly Vector3 RifleMuzzle = new Vector3(0, 0.075f, -0.62f), BlasterMuzzle = new Vector3(0, 0.075f, -0.48f);
        const float RifleLength = 0.94f;

        static Matrix? _fit;

        /// <summary>From our models to the space of the game's gun model. Null = draw the game's model instead.</summary>
        public static Matrix? Place { get { return _fit; } }

        public static Vector3 Muzzle(GunKind kind) { return kind == GunKind.Rifle ? RifleMuzzle : BlasterMuzzle; }

        public static void FitTo(Model model)
        {
            _fit = null;
            Farm.Guard("Measuring the game's gun", delegate
            {
                Matrix[] bones = new Matrix[model.Bones.Count];
                model.CopyAbsoluteBoneTransformsTo(bones);
                List<Vector3> points = new List<Vector3>();
                foreach (ModelMesh mesh in model.Meshes)
                    foreach (ModelMeshPart part in mesh.MeshParts)
                    {
                        VertexDeclaration layout = part.VertexBuffer.VertexDeclaration;
                        VertexElement position = Array.Find(layout.GetVertexElements(), delegate(VertexElement e) { return e.VertexElementUsage == VertexElementUsage.Position && e.UsageIndex == 0; });
                        if (position.VertexElementFormat != VertexElementFormat.Vector3 || part.NumVertices == 0) continue;
                        Vector3[] v = new Vector3[part.NumVertices];
                        part.VertexBuffer.GetData(part.VertexOffset * layout.VertexStride + position.Offset, v, 0, v.Length, layout.VertexStride);
                        foreach (Vector3 p in v) points.Add(Vector3.Transform(p, bones[mesh.ParentBone.Index]));
                    }
                Matrix tip = model.Bones["BarrelTip"].Transform;
                _fit = Fit(points, tip);
                BoundingBox box = points.Count == 0 ? new BoundingBox() : BoundingBox.CreateFromPoints(points);
                Log.Info("[MysticalFarming] The game's gun: " + points.Count + " points, " + box.Min + " to " + box.Max + ", muzzle " + tip.Translation + ". "
                    + (_fit == null ? "Essence guns use its model." : "Hand of the essence guns at " + _fit.Value.Translation + ", size " + _fit.Value.Up.Length().ToString("0.00") + "."));
            });
        }

        /// <summary>A gun is long, less high and thin. Its muzzle is at one end, and above the middle because grip and magazine hang below.</summary>
        internal static Matrix? Fit(IList<Vector3> points, Matrix tip)
        {
            if (points.Count < 8) return null;
            BoundingBox box = BoundingBox.CreateFromPoints(points);
            float[] size = { box.Max.X - box.Min.X, box.Max.Y - box.Min.Y, box.Max.Z - box.Min.Z };
            int[] order = { 0, 1, 2 };
            Array.Sort(order, delegate(int a, int b) { return size[b].CompareTo(size[a]); });
            Vector3[] axes = { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };
            float length = size[order[0]];
            // Anything else is no gun as we know it: then the game's own model is the safer choice.
            if (!(length > 0.2f && length < 5) || size[order[1]] > 0.75f * length || size[order[2]] > 0.95f * size[order[1]]) return null;

            Vector3 muzzle = tip.Translation, off = muzzle - (box.Min + box.Max) / 2;
            Vector3 forward = axes[order[0]], up = axes[order[1]];
            float ahead = Vector3.Dot(off, forward), above = Vector3.Dot(off, up);
            if (Math.Abs(ahead) < 0.25f * length || Math.Abs(ahead) > 0.75f * length) return null;
            if (ahead < 0) forward = -forward;
            if (above < 0) up = -up;
            Vector3 right = Vector3.Cross(forward, up);
            float s = length / RifleLength;
            Matrix m = Matrix.Identity;
            m.Right = right * s;
            m.Up = up * s;
            m.Backward = -forward * s;
            m.Translation = muzzle - Vector3.TransformNormal(RifleMuzzle, m);
            return m;
        }

        /// <summary>The whole gun as triangles: first what the light falls on, then what glows.</summary>
        public static VertexPositionColor[] Build(GunKind kind, Color tier, out int glowStart)
        {
            bool rifle = kind == GunKind.Rifle;
            List<VertexPositionColor> all = new List<VertexPositionColor>();
            foreach (VertexPositionColorTexture v in (rifle ? RifleBody : BlasterBody).Corners) all.Add(new VertexPositionColor(v.Position, v.Color));
            foreach (VertexPositionColorTexture v in (rifle ? RifleTint : BlasterTint).Tinted(tier)) all.Add(new VertexPositionColor(v.Position, v.Color));
            glowStart = all.Count;
            foreach (VertexPositionColorTexture v in (rifle ? RifleGlow : BlasterGlow).Corners) all.Add(new VertexPositionColor(v.Position, Color.Lerp(tier, Color.White, v.Color.R / 255f)));
            return all.ToArray();
        }

        sealed class Shape { public ShapeBuffer Buffer; public int GlowStart; }

        static readonly Shape[] Shapes = new Shape[2 * Guns.Tiers];
        static BasicEffect _effect;

        public static void Draw(GraphicsDevice device, GunKind kind, int tier, Matrix world, Matrix view, Matrix projection, Vector3 light, float glow)
        {
            if (_effect == null || _effect.IsDisposed || _effect.GraphicsDevice != device)
            {
                Array.Clear(Shapes, 0, Shapes.Length);
                _effect = new BasicEffect(device);
                _effect.VertexColorEnabled = true;
                _effect.LightingEnabled = false;
            }
            Shape shape = Shapes[(int)kind * Guns.Tiers + tier];
            if (shape == null || shape.Buffer.IsDisposed)
            {
                shape = new Shape();
                VertexPositionColor[] v = Build(kind, Farm.TierColors[tier], out shape.GlowStart);
                shape.Buffer = ShapeBuffer.Of(device, v);
                Shapes[(int)kind * Guns.Tiers + tier] = shape;
            }
            RasterizerState before = device.RasterizerState;
            device.RasterizerState = RasterizerState.CullNone;
            _effect.World = world;
            _effect.View = view;
            _effect.Projection = projection;
            shape.Buffer.Use(device);
            _effect.DiffuseColor = light;
            _effect.CurrentTechnique.Passes[0].Apply();
            shape.Buffer.Draw(device, 0, shape.GlowStart / 3);
            _effect.DiffuseColor = new Vector3(glow);
            _effect.CurrentTechnique.Passes[0].Apply();
            shape.Buffer.Draw(device, shape.GlowStart / 3, shape.Buffer.Triangles - shape.GlowStart / 3);
            device.SetVertexBuffer(null);
            device.RasterizerState = before;
        }
    }

    /// <summary>One of our guns in a hand or on the ground. It stays a gun of the game, so that the muzzle flash works.</summary>
    class EssenceGunEntity : GunEntity
    {
        GunKind _kind;
        int _tier;
        bool _ours;     // while ours is drawn, the game's model is not
        Vector3 _flashShift;

        EssenceGunEntity(Model model, ItemUse use, bool attachedToLocalPlayer) : base(model, use, attachedToLocalPlayer) { }

        public static Entity Make(Model model, ItemUse use, bool attachedToLocalPlayer, GunKind kind, int tier)
        {
            EssenceGunEntity e = new EssenceGunEntity(model, use, attachedToLocalPlayer);
            e.EnablePerPixelLighting();
            e.ToolColor = Farm.TierColors[tier];
            e._kind = kind;
            e._tier = tier;
            // The game's guns lie on their side in their own space.
            if (use == ItemUse.Pickup) e.LocalToParent = Matrix.CreateFromYawPitchRoll(0, -MathHelper.PiOver2, 0);
            Matrix? place = GunModels.Place;
            if (place != null)
            {
                e._ours = true;
                Vector3 muzzle = Vector3.Transform(GunModels.Muzzle(kind), place.Value);
                e._flashShift = muzzle - e.BarrelTipLocation;
                e.BarrelTipLocation = muzzle;
            }
            return e;
        }

        protected override bool SetEffectParams(ModelMesh mesh, Effect oeffect, GameTime gameTime, Matrix world, Matrix view, Matrix projection)
        {
            return !_ours && base.SetEffectParams(mesh, oeffect, gameTime, world, view, projection);
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            base.Draw(device, gameTime, view, projection);      // works out the light, and places the flash
            if (!_ours) return;
            bool done = false;
            Farm.Guard("Drawing a gun", delegate
            {
                foreach (Entity flash in Children) flash.LocalToParent = flash.LocalToParent * Matrix.CreateTranslation(_flashShift);
                Vector3 light = Vector3.Clamp(AmbientLight + (DirectLightColor[0] + DirectLightColor[1]) * 0.5f, new Vector3(0.10f), Vector3.One);
                float glow = 0.88f + 0.12f * (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 3);
                GunModels.Draw(device, _kind, _tier, GunModels.Place.Value * LocalToWorld, view, projection, light, glow);
                done = true;
            });
            if (!done) _ours = false;       // from the next frame on, the game's model
        }
    }
}

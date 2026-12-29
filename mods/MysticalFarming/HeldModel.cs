using System;
using System.Collections.Generic;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>What an item looks like in the hand: a part in the color of its tier, a part in its own colors, and how the fist holds it.</summary>
    sealed class HeldShape
    {
        public readonly Mesh Tint, Plain;
        /// <summary>Makes the whole model instead of the two meshes, or null.</summary>
        public Func<Color, VertexPositionColor[]> Whole;
        public Matrix InHand, OnGround = Matrix.Identity;

        /// <summary>The models have their fist at the origin, +Y up along it and -Z away from the player. In the hand of the game the fist
        /// is at (0, 0.111, 0), a tool stands up along +Z, and a gun points along -X.</summary>
        public HeldShape(Mesh tint, Mesh plain, Vector3 up, Vector3 forward)
        {
            Tint = tint;
            Plain = plain;
            up.Normalize();
            forward = Vector3.Normalize(forward - up * Vector3.Dot(forward, up));
            Matrix m = Matrix.Identity;
            m.Up = up;
            m.Forward = forward;
            m.Right = Vector3.Cross(forward, up);
            m.Translation = new Vector3(0, 0.11126f, 0);
            InHand = m;
        }

        public VertexPositionColor[] Build(Color tier)
        {
            if (Whole != null) return Whole(tier);
            List<VertexPositionColor> all = new List<VertexPositionColor>();
            if (Tint != null) foreach (VertexPositionColorTexture v in Tint.Tinted(tier)) all.Add(new VertexPositionColor(v.Position, v.Color));
            if (Plain != null) foreach (VertexPositionColorTexture v in Plain.Corners) all.Add(new VertexPositionColor(v.Position, v.Color));
            return all.ToArray();
        }
    }

    static partial class HeldModels
    {
        // Not fields with a value: the meshes are in other files of this class, and are only filled in after the fields of this file.
        static HeldShape _can, _scythe;
        public static HeldShape Can { get { return _can ?? (_can = new HeldShape(CanTint, CanPlain, new Vector3(-0.35f, 0.30f, 0.85f), new Vector3(-0.90f, -0.35f, -0.20f))); } }
        public static HeldShape Scythe { get { return _scythe ?? (_scythe = new HeldShape(ScytheTint, ScythePlain, Vector3.UnitZ, new Vector3(-0.7f, -0.7f, 0))); } }

        /// <summary>The model of an item in the hand and on the ground, or null.</summary>
        public static HeldShape For(int itemId) { return HeldItems.Of(itemId); }

        static readonly Dictionary<HeldShape, Dictionary<Color, ShapeBuffer>> Buffers = new Dictionary<HeldShape, Dictionary<Color, ShapeBuffer>>();
        static BasicEffect _effect;

        public static void Draw(GraphicsDevice device, HeldShape shape, Color tier, Matrix world, Matrix view, Matrix projection, Vector3 light)
        {
            if (_effect == null || _effect.IsDisposed || _effect.GraphicsDevice != device)
            {
                Buffers.Clear();
                _effect = new BasicEffect(device);
                _effect.VertexColorEnabled = true;
                _effect.LightingEnabled = false;
            }
            Dictionary<Color, ShapeBuffer> colors;
            if (!Buffers.TryGetValue(shape, out colors)) Buffers[shape] = colors = new Dictionary<Color, ShapeBuffer>();
            ShapeBuffer buffer;
            if (!colors.TryGetValue(tier, out buffer) || buffer.IsDisposed)
                colors[tier] = buffer = ShapeBuffer.Of(device, shape.Build(tier));
            RasterizerState before = device.RasterizerState;
            device.RasterizerState = RasterizerState.CullNone;
            _effect.World = world;
            _effect.View = view;
            _effect.Projection = projection;
            _effect.DiffuseColor = light;
            buffer.Use(device);
            _effect.CurrentTechnique.Passes[0].Apply();
            buffer.Draw(device);
            device.SetVertexBuffer(null);
            device.RasterizerState = before;
        }
    }

    /// <summary>An item with a model of our own in the hand or on the ground. The game's model is only drawn if ours fails.</summary>
    class HeldEntity : CastleMinerToolModel
    {
        readonly HeldShape _shape;
        bool _ours = true;

        public HeldEntity(Model model, ItemUse use, bool attachedToLocalPlayer, HeldShape shape, Color tier) : base(model, use, attachedToLocalPlayer)
        {
            _shape = shape;
            ToolColor = tier;
            EnablePerPixelLighting();
            if (use == ItemUse.Hand) LocalToParent = shape.InHand;
        }

        protected override bool SetEffectParams(ModelMesh mesh, Effect oeffect, GameTime gameTime, Matrix world, Matrix view, Matrix projection)
        {
            return !_ours && base.SetEffectParams(mesh, oeffect, gameTime, world, view, projection);
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            base.Draw(device, gameTime, view, projection);
            if (!_ours) return;
            bool done = false;
            Farm.Guard("Drawing a held item", delegate
            {
                Vector3 light = Vector3.Clamp(AmbientLight + (DirectLightColor[0] + DirectLightColor[1]) * 0.5f, new Vector3(0.10f), Vector3.One);
                HeldModels.Draw(device, _shape, ToolColor, Context == ItemUse.Pickup ? _shape.OnGround * LocalToWorld : LocalToWorld, view, projection, light);
                done = true;
            });
            if (!done) _ours = false;
        }
    }
}

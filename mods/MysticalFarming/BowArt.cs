using System;
using System.Collections.Generic;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Puts the parts from models/bows.py together: the limbs turn as the string is drawn, and the string keeps its length.
    /// The fist is at the origin, +Y is up and -Z where it shoots.</summary>
    static class BowShapes
    {
        internal struct Piece { public HeldShape Shape; public Color Color; public Matrix Place; }

        static HeldShape Make(Mesh tint, Mesh plain) { return new HeldShape(tint, plain, Vector3.UnitY, -Vector3.UnitZ); }

        static readonly HeldShape Bow = Make(BowModels.BowTint, BowModels.BowPlain), BowLimb = Make(BowModels.BowLimbTint, BowModels.BowLimbPlain),
            Crossbow = Make(BowModels.CrossbowTint, BowModels.CrossbowPlain), CrossbowLimb = Make(BowModels.CrossbowLimbTint, BowModels.CrossbowLimbPlain),
            Cord = Make(null, BowModels.Cord);
        static readonly HeldShape PlainArrow = ArrowInHand(BowModels.ArrowTint, BowModels.ArrowPlain), BoomArrow = ArrowInHand(BowModels.BoomTint, BowModels.BoomPlain);

        const float ArrowHalf = 0.31f, BoltSize = 0.6f, CordRadius = 0.0026f;

        public static HeldShape Arrow(ArrowKind kind) { return kind == ArrowKind.Explosive ? BoomArrow : PlainArrow; }

        // ---- in the hand ----

        // What the camera sees as right, up and ahead, in the space of the hand with the pose of the tools.
        static readonly Vector3 Right = new Vector3(0.16f, 0.86f, -0.49f), Up = new Vector3(-0.30f, 0.51f, 0.80f), Ahead = new Vector3(-0.94f, -0.02f, -0.34f);

        /// <summary>Up and forward of the item as the camera sees them.</summary>
        internal static Matrix Hold(Vector3 up, Vector3 forward, float size)
        {
            up = Vector3.Normalize(Right * up.X + Up * up.Y + Ahead * up.Z);
            forward = Right * forward.X + Up * forward.Y + Ahead * forward.Z;
            forward = Vector3.Normalize(forward - up * Vector3.Dot(forward, up));
            Matrix m = Matrix.Identity;
            m.Up = up * size;
            m.Forward = forward * size;
            m.Right = Vector3.Cross(forward, up) * size;
            m.Translation = new Vector3(0, 0.11126f, 0);
            return m;
        }

        static HeldShape ArrowInHand(Mesh tint, Mesh plain)
        {
            HeldShape s = Make(tint, plain);
            s.InHand = Matrix.CreateTranslation(0, 0, -0.06f) * Hold(new Vector3(0.2f, -0.3f, 1), new Vector3(-0.30f, 1, 0.45f), 0.75f);
            return s;
        }

        internal static Matrix InHand(BowKind kind, float pull)
        {
            if (kind == BowKind.Bow)    // upright and ahead when it is drawn
                return Hold(Vector3.Lerp(new Vector3(0.30f, 1, -0.05f), new Vector3(0.12f, 1, -0.12f), pull), Vector3.Lerp(new Vector3(-0.05f, 0.05f, 1), new Vector3(-0.10f, 0.10f, 1), pull), 0.55f);
            // Lowered while it is being loaded.
            float low = pull <= 0 || pull >= 1 ? 0 : Math.Min(1, Math.Min(pull, 1 - pull) * 6);
            return Hold(new Vector3(-0.1f, 1, -0.1f + 0.35f * low), new Vector3(-0.18f, 0.10f - 0.40f * low, 1), 0.75f);
        }

        /// <summary>For an arrow in the world. Position is its tip.</summary>
        internal static Matrix InWorld(Vector3 tip, Vector3 way, bool stuck)
        {
            Matrix m = Matrix.CreateWorld(Vector3.Zero, way, Math.Abs(way.Y) > 0.95f ? Vector3.UnitX : Vector3.Up);
            m.Translation = tip - way * (stuck ? ArrowHalf - 0.12f : ArrowHalf);
            return m;
        }

        // ---- the parts ----

        static readonly Vector3 BowRoot = new Vector3(0, 0.125f, -0.012f), BowTip = new Vector3(0, 0.455f, 0.105f);
        static readonly Vector3 CrossbowRoot = new Vector3(0.030f, 0.056f, -0.285f), CrossbowTip = new Vector3(0.290f, 0.056f, -0.190f);
        const float BowCord = 0.455f, CrossbowCord = 0.292f;    // half of its length

        internal static void Assemble(BowKind kind, float pull, ArrowKind? arrow, Color tier, List<Piece> into)
        {
            bool bow = kind == BowKind.Bow;
            Vector3 root = bow ? BowRoot : CrossbowRoot;
            Matrix limb = Matrix.CreateTranslation(-root) * (bow ? Matrix.CreateRotationX(0.40f * pull) : Matrix.CreateRotationY(-0.30f * pull)) * Matrix.CreateTranslation(root);
            Vector3 tip = Vector3.Transform(bow ? BowTip : CrossbowTip, limb), other = bow ? new Vector3(tip.X, -tip.Y, tip.Z) : new Vector3(-tip.X, tip.Y, tip.Z);
            float half = bow ? BowCord : CrossbowCord, wide = bow ? tip.Y : tip.X;
            Vector3 nock = new Vector3(0, bow ? 0.050f * Math.Min(1, pull * 4) : 0.074f, tip.Z + (float)Math.Sqrt(Math.Max(0, half * half - wide * wide)));

            Put(into, bow ? Bow : Crossbow, tier, Matrix.Identity);
            Put(into, bow ? BowLimb : CrossbowLimb, tier, limb);
            Put(into, bow ? BowLimb : CrossbowLimb, tier, limb * (bow ? Matrix.CreateScale(1, -1, 1) : Matrix.CreateScale(-1, 1, 1)));
            Put(into, Cord, Color.White, Between(tip, nock));
            Put(into, Cord, Color.White, Between(other, nock));
            if (arrow == null) return;
            Matrix at = bow ? Matrix.CreateTranslation(0, nock.Y, nock.Z - ArrowHalf) : Matrix.CreateScale(BoltSize) * Matrix.CreateTranslation(0, 0.080f, nock.Z - ArrowHalf * BoltSize);
            Put(into, Arrow(arrow.Value), Bows.ArrowColors[(int)arrow.Value], at);
        }

        static void Put(List<Piece> into, HeldShape shape, Color color, Matrix place)
        {
            Piece p;
            p.Shape = shape;
            p.Color = color;
            p.Place = place;
            into.Add(p);
        }

        /// <summary>The straight piece of string is one long and one thick.</summary>
        static Matrix Between(Vector3 a, Vector3 b)
        {
            float length = Vector3.Distance(a, b);
            Vector3 way = (b - a) / length;
            return Matrix.CreateScale(CordRadius, CordRadius, length) * Matrix.CreateWorld(a, way, Math.Abs(way.Y) > 0.9f ? Vector3.UnitX : Vector3.Up);
        }

        // ---- icons ----

        public static Color[] Icon(BowKind kind, Color tier)
        {
            List<Piece> pieces = new List<Piece>();
            bool bow = kind == BowKind.Bow;
            Assemble(kind, bow ? 0.35f : 1, bow ? (ArrowKind?)null : ArrowKind.Plain, tier, pieces);
            Matrix turn = bow ? Matrix.CreateRotationY(-MathHelper.PiOver2) * Matrix.CreateRotationY(0.45f) * Matrix.CreateRotationZ(0.72f)
                : Matrix.CreateRotationX(1.02f) * Matrix.CreateRotationZ(-0.70f);
            return Icon(pieces, turn);
        }

        public static Color[] ArrowIcon(ArrowKind kind)
        {
            List<Piece> pieces = new List<Piece>();
            // Thicker than it is, or it would be a line.
            Put(pieces, Arrow(kind), Bows.ArrowColors[(int)kind], Matrix.CreateScale(2.1f, 2.1f, 1));
            return Icon(pieces, Matrix.CreateRotationY(-MathHelper.PiOver2) * Matrix.CreateRotationX(0.5f) * Matrix.CreateRotationZ(MathHelper.PiOver4));
        }

        static Color[] Icon(List<Piece> pieces, Matrix turn)
        {
            List<VertexPositionColor> all = new List<VertexPositionColor>();
            foreach (Piece p in pieces)
            {
                Matrix place = p.Shape == Cord ? Matrix.CreateScale(2.5f, 2.5f, 1) * p.Place : p.Place;
                foreach (VertexPositionColor v in p.Shape.Build(p.Color)) all.Add(new VertexPositionColor(Vector3.Transform(v.Position, place), v.Color));
            }
            return IconPainter.Halve(GunIcons.Draw(all.ToArray(), all.Count, turn), IconPainter.Size);
        }
    }

    /// <summary>A bow or crossbow in a hand or on the ground. In the hand of the player it follows the shooting. The game's model is only drawn if ours fails.</summary>
    sealed class BowEntity : CastleMinerToolModel
    {
        readonly BowKind _kind;
        readonly List<BowShapes.Piece> _pieces = new List<BowShapes.Piece>(8);
        bool _ours = true;

        public BowEntity(Model model, ItemUse use, bool attachedToLocalPlayer, BowKind kind, int tier) : base(model, use, attachedToLocalPlayer)
        {
            _kind = kind;
            ToolColor = Farm.TierColors[tier];
            EnablePerPixelLighting();
            if (use == ItemUse.Hand) LocalToParent = BowShapes.InHand(kind, 0);
        }

        protected override void OnUpdate(GameTime gameTime)
        {
            base.OnUpdate(gameTime);
            if (Context != ItemUse.Hand || !AttachedToLocalPlayer) return;
            ArrowKind? arrow;
            LocalToParent = BowShapes.InHand(_kind, Bows.Pull(_kind, out arrow));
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
            Farm.Guard("Drawing a bow in the hand", delegate
            {
                ArrowKind? arrow = null;
                float pull = Context == ItemUse.Hand && AttachedToLocalPlayer ? Bows.Pull(_kind, out arrow) : 0;
                Vector3 light = Vector3.Clamp(AmbientLight + (DirectLightColor[0] + DirectLightColor[1]) * 0.5f, new Vector3(0.10f), Vector3.One);
                _pieces.Clear();
                BowShapes.Assemble(_kind, pull, arrow, ToolColor, _pieces);
                foreach (BowShapes.Piece p in _pieces) HeldModels.Draw(device, p.Shape, p.Color, p.Place * LocalToWorld, view, projection, light);
                done = true;
            });
            if (!done) _ours = false;
        }
    }
}

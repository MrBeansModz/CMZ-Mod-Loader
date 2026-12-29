using System;
using System.Collections.Generic;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Glowing crystals for decoration, in the color of a tier and in one of three shapes. LampRenderer draws them all at once.</summary>
    public sealed class CrystalLamp : DeviceKind
    {
        const int TierAt = 0, ShapeAt = 1;
        internal static readonly string[] Shapes = { "cluster", "lantern", "spire" };

        /// <summary>For the item that is just being placed.</summary>
        internal int NextTier;
        /// <summary>Goes up when the player changed a lamp, so that it is drawn right away.</summary>
        internal static int Version;

        public override int Number { get { return 45; } }
        public override int ItemId { get { return Blocks.FirstLampId; } }
        public override int ItemOf(Device d) { return Blocks.FirstLampId + Tier(d); }
        public override string Name { get { return "Crystal Lamp"; } }
        public override int DataSize { get { return 2; } }
        public override bool DrawnElsewhere { get { return true; } }
        public override float Above { get { return 0.7f; } }
        public override string Help { get { return "Decoration. Right click it with an empty hand to change its shape. On a lantern of the game it also gives real light. Dig it up to take it away."; } }

        public override bool CanSitOn(BlockTypeEnum block)
        {
            switch (block)
            {
                case BlockTypeEnum.Lantern: case BlockTypeEnum.LanternFancy: case BlockTypeEnum.Ice: case BlockTypeEnum.GlassBasic: case BlockTypeEnum.GlassIron: case BlockTypeEnum.GlassStrong: return true;
                default: return SoulGear.CanSitOn(block);
            }
        }

        internal static int Tier(Device d) { return Math.Max(0, Math.Min(Farm.AllTiers - 1, d.Data[TierAt])); }
        internal static int Shape(Device d) { return Math.Max(0, Math.Min(Shapes.Length - 1, d.Data[ShapeAt])); }

        public override void Placed(InGameHUD hud, Device d) { d.Data[TierAt] = NextTier; Version++; }

        public override string Text(Device d)
        {
            return Farm.TierNames[Tier(d)] + " " + Name + (SoulGear.Held(InGameHUD.Instance) == (int)InventoryItemIDs.BareHands ? " (right-click: change the shape)" : "");
        }

        public override bool RightClick(InGameHUD hud, Device d)
        {
            if (SoulGear.Held(hud) != (int)InventoryItemIDs.BareHands) return false;
            SoulGear.WhenSaved(hud, d, delegate
            {
                d.Data[ShapeAt] = (Shape(d) + 1) % Shapes.Length;
                Version++;
                Devices.Changed();
                Gameplay.Play("Click");
            });
            return true;
        }
    }

    /// <summary>
    /// All lamps near the camera in one buffer, so that hundreds of them take three draw calls. It is only filled again when a lamp or
    /// the camera has moved. They shine by themselves: how light the world is does not matter to them.
    /// </summary>
    class LampRenderer : Entity
    {
        internal const float MaxDistance = 64f, DetailDistance = 16f;
        const float Step = 4f;                  // blocks the camera may move before the lamps are chosen again
        internal const int MostCorners = 96000;         // 1.5 MB, only when hundreds are near. The nearest lamps get them first
        const int MostDetailed = 100;
        const int LookEvery = 15;               // frames

        // For all worlds, because every world gets a new renderer.
        static GraphicsDevice _device;
        static BasicEffect _effect;
        static DynamicVertexBuffer _buffer;
        static VertexPositionColor[] _corners = new VertexPositionColor[3072];
        static readonly VertexPositionColor[][] Models = new VertexPositionColor[CrystalLamp.Shapes.Length * 4][];      // glow, stand, and both for far away

        readonly List<KeyValuePair<float, Device>> _near = new List<KeyValuePair<float, Device>>();
        int _stands, _glow, _light;             // corners of each part, in this order
        int _frame, _seen = -1, _version = -1;
        Vector3 _from = new Vector3(float.MaxValue);

        public LampRenderer()
        {
            DrawPriority = 152;     // just after the devices
            BlendState = BlendState.Opaque;
            DepthStencilState = DepthStencilState.Default;
            RasterizerState = RasterizerState.CullNone;
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (CastleMinerZGame.Instance.DrawingReflection || !Devices.Active) return;
            Farm.Guard("Drawing lamps", delegate { DrawAll(device, view, projection); });
        }

        /// <summary>For the GlowAndReflections mod, which finds it by name: see CropRenderer.DrawGlow.</summary>
        public void DrawGlow(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (_glow == 0 || _device != device || _buffer == null || _buffer.IsDisposed || _buffer.IsContentLost) return;
            Farm.Guard("The glow of lamps", delegate
            {
                _effect.View = view;
                _effect.Projection = projection;
                _effect.Alpha = 0.8f;
                device.SetVertexBuffer(_buffer);
                Part(device, _stands, _glow, 1);
                _effect.Alpha = 1;
                device.SetVertexBuffer(null);
            });
        }

        void DrawAll(GraphicsDevice device, Matrix view, Matrix projection)
        {
            if (_effect == null || _effect.IsDisposed || _device != device)
            {
                _device = device;
                _effect = new BasicEffect(device);
                _effect.VertexColorEnabled = true;
                _effect.LightingEnabled = false;
                _effect.TextureEnabled = false;
                _buffer = null;
            }
            Vector3 eye = Matrix.Invert(view).Translation;
            bool lost = _buffer != null && (_buffer.IsDisposed || _buffer.IsContentLost);
            if (lost || _version != CrystalLamp.Version || _frame++ % LookEvery == 0 || Vector3.DistanceSquared(eye, _from) > Step * Step)
            {
                int seen = Choose(eye);
                if (lost || seen != _seen || _version != CrystalLamp.Version || Vector3.DistanceSquared(eye, _from) > Step * Step) Fill(device, eye);
                _seen = seen;
                _version = CrystalLamp.Version;
            }
            if (_glow == 0) return;

            _effect.World = Matrix.Identity;
            _effect.View = view;
            _effect.Projection = projection;
            float breath = (float)Math.Sin(Devices.Time * 1.6);
            device.SetVertexBuffer(_buffer);
            Part(device, 0, _stands, 1);
            Part(device, _stands, _glow, 0.94f + 0.06f * breath);
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            try { Part(device, _stands + _glow, _light, 0.85f + 0.15f * breath); }
            finally
            {
                device.BlendState = BlendState.Opaque;
                device.DepthStencilState = DepthStencilState.Default;
                device.SetVertexBuffer(null);
            }
        }

        static void Part(GraphicsDevice device, int first, int corners, float strength)
        {
            if (corners == 0) return;
            _effect.DiffuseColor = new Vector3(strength);
            _effect.CurrentTechnique.Passes[0].Apply();
            device.DrawPrimitives(PrimitiveType.TriangleList, first, corners / 3);
        }

        /// <summary>The lamps that are near enough, the nearest first. Returns a number that changes when they do.</summary>
        int Choose(Vector3 eye)
        {
            _near.Clear();
            int seen = 17;
            foreach (Device d in Devices.All)
            {
                if (d.Kind != Blocks.Lamp || d.BadChecks > 0) continue;
                float distance = Vector3.DistanceSquared(Middle(d), eye);
                if (distance > MaxDistance * MaxDistance) continue;
                _near.Add(new KeyValuePair<float, Device>(distance, d));
                unchecked { seen += (BlockComparer.One.GetHashCode(d.At) * 31 + CrystalLamp.Tier(d) * 7 + CrystalLamp.Shape(d) + 1) * 486187739; }
            }
            return seen;
        }

        static Vector3 Middle(Device d) { return new Vector3(d.At.X + 0.5f, d.At.Y + 1.3f, d.At.Z + 0.5f); }

        void Fill(GraphicsDevice device, Vector3 eye)
        {
            _from = eye;
            _near.Sort(delegate(KeyValuePair<float, Device> a, KeyValuePair<float, Device> b) { return a.Key.CompareTo(b.Key); });
            int all = Compose(_near, ref _corners, out _stands, out _glow, out _light);
            if (all == 0) return;
            if (_buffer == null || _buffer.IsDisposed || _buffer.VertexCount < all)
            {
                if (_buffer != null) _buffer.Dispose();
                _buffer = new DynamicVertexBuffer(device, typeof(VertexPositionColor), _corners.Length, BufferUsage.WriteOnly);
            }
            _buffer.SetData(_corners, 0, all, SetDataOptions.Discard);
        }

        /// <summary>Writes all corners: first the stands, then what glows, then the light on the blocks. Returns how many.</summary>
        internal static int Compose(List<KeyValuePair<float, Device>> lamps, ref VertexPositionColor[] to, out int stands, out int glow, out int light)
        {
            stands = glow = light = 0;
            int count = 0, all = 0;
            foreach (KeyValuePair<float, Device> kv in lamps)
            {
                int model = Model(kv, count), s = Shape(model + 1).Length, g = Shape(model).Length;
                if (all + s + g + LightCorners > MostCorners) break;
                all += s + g + LightCorners;
                stands += s;
                glow += g;
                light += LightCorners;
                count++;
            }
            int size = to.Length;
            while (size < all) size *= 2;
            if (size != to.Length) to = new VertexPositionColor[Math.Min(size, MostCorners)];

            int atStand = 0, atGlow = stands, atLight = stands + glow;
            for (int i = 0; i < count; i++)
            {
                Device d = lamps[i].Value;
                int model = Model(lamps[i], i);
                Vector3 foot = new Vector3(d.At.X + 0.5f, d.At.Y, d.At.Z + 0.5f), color = Farm.TierColors[CrystalLamp.Tier(d)].ToVector3();
                // Each cluster is turned a little differently. A lantern stays straight.
                float angle = CrystalLamp.Shape(d) == 1 ? 0 : Noise.Hash(d.At.X, d.At.Z, d.At.Y) * MathHelper.TwoPi, cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                // The stand is lit by its own crystal.
                Copy(Shape(model + 1), to, ref atStand, foot, cos, sin, Vector3.Lerp(Vector3.One, color, 0.45f), 0);
                Copy(Shape(model), to, ref atGlow, foot, cos, sin, color, 0.18f);
                Light(to, ref atLight, foot, color);
            }
            return all;
        }

        static int Model(KeyValuePair<float, Device> lamp, int nearer) { return CrystalLamp.Shape(lamp.Value) * 4 + (nearer >= MostDetailed || lamp.Key > DetailDistance * DetailDistance ? 2 : 0); }

        /// <summary>White is mixed into the bright faces, so that they look hot.</summary>
        static void Copy(VertexPositionColor[] from, VertexPositionColor[] to, ref int at, Vector3 foot, float cos, float sin, Vector3 color, float white)
        {
            for (int i = 0; i < from.Length; i++)
            {
                Vector3 p = from[i].Position, c = from[i].Color.ToVector3();
                float hot = white * c.X * c.X * c.X * 2;
                to[at].Position = new Vector3(foot.X + p.X * cos + p.Z * sin, foot.Y + p.Y, foot.Z + p.Z * cos - p.X * sin);
                to[at++].Color = new Color(c.X * color.X + hot, c.Y * color.Y + hot, c.Z * color.Z + hot);
            }
        }

        const int LightSides = 8, LightCorners = LightSides * 3;

        /// <summary>A pool of light on the top of the block, dark at its edge.</summary>
        static void Light(VertexPositionColor[] to, ref int at, Vector3 foot, Vector3 color)
        {
            Vector3 middle = foot + new Vector3(0, 1.012f, 0);
            for (int k = 0; k < LightSides; k++)
            {
                float a = k * MathHelper.TwoPi / LightSides, b = (k + 1) * MathHelper.TwoPi / LightSides;
                to[at++] = new VertexPositionColor(middle, new Color(color * 0.75f));
                to[at++] = new VertexPositionColor(middle + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * 0.5f, Color.Black);
                to[at++] = new VertexPositionColor(middle + new Vector3((float)Math.Cos(b), 0, (float)Math.Sin(b)) * 0.5f, Color.Black);
            }
        }

        static VertexPositionColor[] Shape(int model)
        {
            if (Models[model] != null) return Models[model];
            Mesh[] all =
            {
                BlockModels.Cluster, BlockModels.ClusterStand, BlockModels.ClusterFar, BlockModels.ClusterStandFar, BlockModels.Lantern, BlockModels.LanternStand, BlockModels.LanternFar, BlockModels.LanternStandFar,
                BlockModels.Spire, BlockModels.SpireStand, BlockModels.SpireFar, BlockModels.SpireStandFar
            };
            return Models[model] = Array.ConvertAll(all[model].Corners, delegate(VertexPositionColorTexture v) { return new VertexPositionColor(v.Position, v.Color); });
        }
    }
}

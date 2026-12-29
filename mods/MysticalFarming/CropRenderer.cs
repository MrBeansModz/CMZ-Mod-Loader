using System;
using System.Collections.Generic;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Draws every crop near the camera as a 3D plant on a bed of tilled soil, and glowing marks on every
    /// block of soil with accelerators. Things further away use shapes with fewer triangles.</summary>
    partial class CropRenderer : Entity
    {
        const float MaxDistance = 64f, DetailDistance = 18f;
        const float GlowStrength = 0.8f;    // above the alpha test's half

        /// <summary>Something to draw this frame.</summary>
        struct Item
        {
            public ShapeBuffer Shape;
            public Texture2D Texture;
            public Matrix World;
            public Vector3 Light;
        }

        // Kept for all worlds, because every world gets a new renderer.
        static readonly ShapeBuffer[] _plants = new ShapeBuffer[Farm.CropSlots * Farm.Stages * 2];
        static readonly ShapeBuffer[] _beds = new ShapeBuffer[2];
        readonly List<Item> _soil = new List<Item>(), _marks = new List<Item>(), _crops = new List<Item>();
        static GraphicsDevice _device;
        static AlphaTestEffect _effect;
        static readonly BoundingFrustum _frustum = new BoundingFrustum(Matrix.Identity);

        public CropRenderer()
        {
            DrawPriority = 150;                 // after the terrain, before the water
            BlendState = BlendState.Opaque;     // the alpha test cuts the marks out
            DepthStencilState = DepthStencilState.Default;
            RasterizerState = RasterizerState.CullNone;
            SamplerState = SamplerState.AnisotropicClamp;
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (CastleMinerZGame.Instance.DrawingReflection) return;
            _soil.Clear(); _marks.Clear(); _crops.Clear();
            Dictionary<IntVector3, Crop> crops = CropField.All;
            Dictionary<IntVector3, Boost> boosts = CropField.AllBoosts;
            Dictionary<IntVector3, Farmland> farmland = CropField.AllFarmland;
            if (crops == null || crops.Count + boosts.Count + farmland.Count + CropField.AllCruxes.Count == 0) return;
            Farm.Guard("Drawing crops", delegate { DrawCrops(device, crops, boosts, farmland, view, projection); });
        }

        /// <summary>Draws this frame's glowing marks once more, with alpha saying how strongly they glow. Only the
        /// GlowAndReflections mod calls this: it finds the method by name and sets the blend and depth states itself.</summary>
        public void DrawGlow(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (_marks.Count == 0 || _device != device) return;
            Farm.Guard("Drawing the glow", delegate
            {
                _effect.View = view;
                _effect.Projection = projection;
                _effect.Alpha = GlowStrength;
                Flush(_marks);
                _effect.Alpha = 1;
                device.SetVertexBuffer(null);
            });
        }

        void DrawCrops(GraphicsDevice device, Dictionary<IntVector3, Crop> crops, Dictionary<IntVector3, Boost> boosts,
            Dictionary<IntVector3, Farmland> farmland, Matrix view, Matrix projection)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            if (terrain == null || !terrain.IsReady || Art.Soil == null || Art.Soil.IsDisposed) return;

            if (_effect == null || _effect.IsDisposed || _device != device)
            {
                _device = device;
                Array.Clear(_plants, 0, _plants.Length);
                Array.Clear(_beds, 0, _beds.Length);
                Array.Clear(_cruxes, 0, _cruxes.Length);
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
            Vector3 sunColor = terrain.SunlightColor.ToVector3() * 0.6f + terrain.AmbientSunColor.ToVector3();
            Vector3 torchColor = terrain.TorchColor.ToVector3();

            foreach (KeyValuePair<IntVector3, Crop> kv in crops)
            {
                if (kv.Value.BadChecks > 0) continue;       // it sleeps, see CropField.CheckSoil
                Vector3 cell;
                bool far;
                if (!InView(kv.Key, frustum, eye, out cell, out far)) continue;

                Farmland land;
                Item item = SoilBed(terrain, cell, far, farmland.TryGetValue(kv.Key, out land) ? Art.Farmland[land.Tier] : Art.Soil, sunColor, torchColor);
                _soil.Add(item);
                if (kv.Value.Boost != null) AddMarks(cell, far, kv.Value.Boost);

                // Each plant is turned a little differently.
                item.World = Matrix.CreateRotationY((Noise.Hash(kv.Key.X, kv.Key.Z, kv.Key.Y) - 0.5f) * 0.9f) * item.World;
                item.Shape = Plant(kv.Value.Def, kv.Value.Stage, far);
                item.Texture = Art.PlantSkin;
                _crops.Add(item);
            }
            foreach (KeyValuePair<IntVector3, Farmland> kv in farmland)
            {
                if (kv.Value.BadChecks > 0) continue;       // as below
                Vector3 cell;
                bool far;
                if (crops.ContainsKey(kv.Key) || !InView(kv.Key, frustum, eye, out cell, out far)) continue;
                _soil.Add(SoilBed(terrain, cell, far, Art.Farmland[kv.Value.Tier], sunColor, torchColor));
            }
            foreach (KeyValuePair<IntVector3, Boost> kv in boosts)
            {
                if (kv.Value.BadChecks > 0) continue;       // the soil is gone, but the player is too far away for the drop
                Vector3 cell;
                bool far;
                if (crops.ContainsKey(kv.Key) || !InView(kv.Key, frustum, eye, out cell, out far)) continue;
                AddMarks(cell, far, kv.Value);
            }

            AddCruxes(frustum, eye);

            // The marks have exactly the same corners as the soil, so they have the same depth and the later one wins.
            Flush(_soil);
            Flush(_marks);
            Flush(_crops);
            device.SetVertexBuffer(null);
        }

        Item SoilBed(BlockTerrain terrain, Vector3 cell, bool far, Texture2D texture, Vector3 sunColor, Vector3 torchColor)
        {
            // (-1,-1) means inside an opaque block.
            Vector2 light = Vector2.Max(terrain.GetSimpleLightAtPoint(cell + new Vector3(0.5f)), Vector2.Zero);
            Item item = new Item();
            item.Light = Vector3.Clamp(sunColor * light.X + torchColor * light.Y, new Vector3(0.05f), Vector3.One);
            item.World = Matrix.CreateTranslation(cell + new Vector3(0.5f, 0, 0.5f));
            item.Shape = Bed(far);
            item.Texture = texture;
            return item;
        }

        static bool InView(IntVector3 soil, BoundingFrustum frustum, Vector3 eye, out Vector3 cell, out bool far)
        {
            cell = IntVector3.ToVector3(CropField.Above(soil));
            Vector3 middle = cell + new Vector3(0.5f);
            float distance = Vector3.DistanceSquared(middle, eye);
            far = distance > DetailDistance * DetailDistance;
            return distance <= MaxDistance * MaxDistance && frustum.Intersects(new BoundingSphere(middle, 0.9f));
        }

        /// <summary>White, because the marks glow: they do not get darker at night.</summary>
        void AddMarks(Vector3 cell, bool far, Boost boost)
        {
            Item item = new Item();
            item.World = Matrix.CreateTranslation(cell + new Vector3(0.5f, 0, 0.5f));
            item.Shape = Bed(far);
            item.Texture = Art.Marks[boost.TopTier];
            item.Light = Vector3.One;
            _marks.Add(item);
        }

        ShapeBuffer Plant(CropDef def, int stage, bool far)
        {
            int i = (def.Index * Farm.Stages + stage) * 2 + (far ? 1 : 0);
            return _plants[i] ?? (_plants[i] = Buffer(Plants.Crop(def, stage, far)));
        }

        ShapeBuffer Bed(bool far)
        {
            int i = far ? 1 : 0;
            return _beds[i] ?? (_beds[i] = Buffer(Plants.Bed(far)));
        }

        ShapeBuffer Buffer(VertexPositionColorTexture[] v) { return ShapeBuffer.Of(_device, v); }

        void Flush(List<Item> items)
        {
            ShapeBuffer shape = null;
            foreach (Item item in items)
            {
                _effect.World = item.World;
                _effect.Texture = item.Texture;
                _effect.DiffuseColor = item.Light;
                _effect.CurrentTechnique.Passes[0].Apply();
                if (item.Shape != shape) (shape = item.Shape).Use(_device);
                shape.Draw(_device);
            }
        }
    }
}

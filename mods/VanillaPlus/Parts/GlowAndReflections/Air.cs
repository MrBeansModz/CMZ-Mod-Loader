using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GlowAndReflections
{
    /// <summary>A step of the picture between the terrain and the creatures.</summary>
    class AirLayer : Entity
    {
        readonly Action<GraphicsDevice> _draw;

        public AirLayer(int priority, Action<GraphicsDevice> draw)
        {
            DrawPriority = priority;
            _draw = draw;
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection) { _draw(device); }
    }

    /// <summary>
    /// Soft shading in corners (ambient occlusion) and fog that sun and lamps light up (volumetric fog).
    /// Before the frame, Prepare draws how far away the terrain is, and works out both at half size.
    /// While the frame is drawn, they are laid over the picture.
    /// </summary>
    class Air : IDisposable
    {
        const float ShadeRadius = 2f;                   // blocks
        const float FogRange = 64f;
        const float ColumnReach = 82f;
        const int Clouds = 32;

        // In blocks: where creatures and things get another step of fog.
        static readonly float[] Steps = { 68, 56, 45, 36, 29, 23, 18, 14, 10.5f, 7.5f, 5, 3 };

        /// <summary>
        /// Direct3D 9 draws a pixel's upper left corner where newer systems draw its middle, which shifts pictures by
        /// half a pixel. The game always runs on Direct3D 9. Only a test on another system sets this to 0.
        /// </summary>
        public static float PixelShift = 1f;

        // Plain reflection: Windows' own C# compiler cannot use Harmony's faster FieldRef. It is two reads per column in view.
        static readonly FieldInfo Plain = AccessTools.Field(typeof(RenderChunk), "_vbs");
        static readonly FieldInfo Fancy = AccessTools.Field(typeof(RenderChunk), "_fancyVBs");

        static readonly BlendState Darken = MakeBlend(ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue, Blend.DestinationColor, Blend.Zero);
        static readonly BlendState Cover = MakeBlend(ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue, Blend.One, Blend.InverseSourceAlpha);
        /// <summary>Adds where the picture's alpha is 1 and sets it to 0, so that every pixel is only added to once.</summary>
        static readonly BlendState AddOnce = MakeAddOnce();
        static readonly DepthStencilState InFront = MakeInFront();

        // The game's shaders rely on what is set in the slots they use, and XNA cannot always tell what that was.
        // So these start at a slot that the game does not use. In the order of Air.fx: block pictures, distance, half-size picture, fog volume, clouds.
        const int FirstSlot = 10;
        static readonly SamplerState[] Samplers = { SamplerState.PointClamp, SamplerState.PointClamp, SamplerState.PointClamp, MakeVolumeSampler(), SamplerState.LinearWrap };

        readonly Settings _settings;
        readonly Effect _effect;
        readonly EffectPassCollection _passes;
        readonly ScreenQuad _alpha;
        readonly FogVolume _volume;
        readonly Texture3D _clouds;
        readonly BoundingFrustum _frustum = new BoundingFrustum(Matrix.Identity);
        readonly VertexPositionTexture[] _quad = new VertexPositionTexture[4];
        readonly VertexPositionTexture[] _steps = new VertexPositionTexture[Steps.Length * 6];
        RenderTarget2D _distance, _rough, _shade, _fog;
        bool _shadeReady, _fogReady;

        public Air(GraphicsDevice device, Settings settings)
        {
            _settings = settings;
            _effect = new Effect(device, Unpack(AirShader.Code));
            _passes = _effect.CurrentTechnique.Passes;
            _alpha = new ScreenQuad(device);
            if (settings.Fog)
            {
                _volume = new FogVolume(device);
                _clouds = MakeClouds(device);
            }
            for (int i = 0; i < 4; i++) _quad[i].Position = new Vector3(i % 2 * 2 - 1, 1 - i / 2 * 2, 0);
        }

        static BlendState MakeBlend(ColorWriteChannels channels, Blend source, Blend destination)
        {
            BlendState b = new BlendState();
            b.ColorWriteChannels = channels;
            b.ColorSourceBlend = source;
            b.ColorDestinationBlend = destination;
            b.AlphaSourceBlend = Blend.One;
            b.AlphaDestinationBlend = Blend.Zero;
            return b;
        }

        static BlendState MakeAddOnce() { return MakeBlend(ColorWriteChannels.All, Blend.DestinationAlpha, Blend.One); }

        static DepthStencilState MakeInFront()
        {
            DepthStencilState d = new DepthStencilState();
            d.DepthBufferWriteEnable = false;
            d.DepthBufferFunction = CompareFunction.Greater;
            return d;
        }

        static SamplerState MakeVolumeSampler()
        {
            SamplerState s = new SamplerState();
            s.Filter = TextureFilter.Linear;
            s.AddressU = s.AddressW = TextureAddressMode.Wrap;
            s.AddressV = TextureAddressMode.Clamp;
            return s;
        }

        static byte[] Unpack(string code)
        {
            using (DeflateStream packed = new DeflateStream(new MemoryStream(Convert.FromBase64String(code)), CompressionMode.Decompress))
            using (MemoryStream result = new MemoryStream())
            {
                packed.CopyTo(result);
                return result.ToArray();
            }
        }

        /// <summary>Soft noise that repeats without a seam.</summary>
        static Texture3D MakeClouds(GraphicsDevice device)
        {
            Random random = new Random(7);
            float[] coarse = new float[4 * 4 * 4], fine = new float[8 * 8 * 8];
            for (int i = 0; i < coarse.Length; i++) coarse[i] = (float)random.NextDouble();
            for (int i = 0; i < fine.Length; i++) fine[i] = (float)random.NextDouble();
            Color[] cells = new Color[Clouds * Clouds * Clouds];
            for (int z = 0; z < Clouds; z++)
                for (int y = 0; y < Clouds; y++)
                    for (int x = 0; x < Clouds; x++)
                    {
                        float v = Noise(coarse, 4, x, y, z) * 0.65f + Noise(fine, 8, x, y, z) * 0.35f;
                        cells[x + (y + z * Clouds) * Clouds] = new Color(v, v, v, v);
                    }
            Texture3D texture = new Texture3D(device, Clouds, Clouds, Clouds, false, SurfaceFormat.Color);
            texture.SetData(cells);
            return texture;
        }

        static float Noise(float[] grid, int size, int x, int y, int z)
        {
            float step = (float)size / Clouds, sum = 0;
            int gx = (int)(x * step), gy = (int)(y * step), gz = (int)(z * step);
            float fx = MathHelper.SmoothStep(0, 1, x * step - gx), fy = MathHelper.SmoothStep(0, 1, y * step - gy), fz = MathHelper.SmoothStep(0, 1, z * step - gz);
            for (int i = 0; i < 8; i++)
            {
                int ox = i & 1, oy = i >> 1 & 1, oz = i >> 2;
                sum += grid[(gx + ox) % size + ((gy + oy) % size + (gz + oz) % size * size) * size]
                    * (ox == 1 ? fx : 1 - fx) * (oy == 1 ? fy : 1 - fy) * (oz == 1 ? fz : 1 - fz);
            }
            return sum;
        }

        /// <summary>Works out this frame's shading and fog. The caller sets the render target back.</summary>
        public void Prepare(GraphicsDevice device, GameTime time, GameScreen screen, CameraView main, BlockTerrain terrain)
        {
            _shadeReady = _fogReady = false;
            PerspectiveCamera camera = main.Camera as PerspectiveCamera;
            RenderTarget2D picture = main.Target;
            if (camera == null || picture == null) return;
            if (_volume != null) _volume.Update(terrain);

            try { Work(device, time, screen, camera, picture, terrain); }
            finally { LetGo(device); }
        }

        void Work(GraphicsDevice device, GameTime time, GameScreen screen, PerspectiveCamera camera, RenderTarget2D picture, BlockTerrain terrain)
        {
            int w = picture.Width, h = picture.Height, w2 = Math.Max(1, w / 2), h2 = Math.Max(1, h / 2);
            Size(device, ref _distance, w, h, SurfaceFormat.Vector2, DepthFormat.Depth24);
            Size(device, ref _rough, w2, h2, SurfaceFormat.HalfVector4, DepthFormat.None);

            Matrix view = camera.View;
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView.Radians, (float)w / h, camera.NearPlane, camera.FarPlane);
            Matrix place = Matrix.Invert(view);
            Set("View", view);
            Set("Projection", projection);
            Set("Screen", new Vector4(w, h, 1f / w, 1f / h));
            Set("Small", new Vector4(w2, h2, 1f / w2, 1f / h2));
            Set("Slope", new Vector2(1f / projection.M11, 1f / projection.M22));
            Set("DepthTerms", new Vector2(-projection.M33, projection.M43));
            for (int i = 0; i < Steps.Length; i++) AddStep(i, -projection.M33 + projection.M43 / Steps[i]);

            DrawDistance(device, terrain, view * projection, place.Translation);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            _effect.Parameters["DistanceTexture"].SetValue(_distance);
            if (_settings.Shading)
            {
                Size(device, ref _shade, w2, h2, SurfaceFormat.HalfVector4, DepthFormat.None);
                _effect.Parameters["ShadeRadius"].SetValue(ShadeRadius);
                Fill(device, _rough, "Shade", null);
                Fill(device, _shade, "ShadeSmooth", _rough);
                _shadeReady = true;
            }
            if (_settings.Fog)
            {
                Size(device, ref _fog, w2, h2, SurfaceFormat.HalfVector4, DepthFormat.None);
                SetFog(time, screen, terrain, place);
                Fill(device, _rough, "Fog", null);
                Fill(device, _fog, "FogSmooth", _rough);
                _fogReady = true;
            }
        }

        void AddStep(int i, float depth)
        {
            for (int k = 0; k < 6; k++)
            {
                int corner = k < 3 ? k : 6 - k;                // 0 1 2, 3 2 1
                Vector3 p = _quad[corner].Position;
                _steps[i * 6 + k] = new VertexPositionTexture(new Vector3(p.X, p.Y, depth), new Vector2(Steps[i], 0));
            }
        }

        void SetFog(GameTime time, GameScreen screen, BlockTerrain terrain, Matrix place)
        {
            Vector3 sun = terrain.SunlightColor.ToVector3(), sky = terrain.AmbientSunColor.ToVector3();
            float seconds = (float)(time.TotalGameTime.TotalSeconds % 10000);
            Set("Right", place.Right);
            Set("Up", place.Up);
            Set("Forward", place.Forward);
            Set("FogEye", FogVolume.Place(place.Translation, terrain));
            Set("FogSize", FogVolume.Scale);
            Set("Drift", new Vector3(0.5f, 0.06f, 0.3f) * seconds);
            Set("SunLight", sun);
            Set("SkyLight", sky * 1.2f);
            Set("LampLight", terrain.TorchColor.ToVector3() * 0.45f);
            Set("ToSun", terrain.VectorToSun);
            _effect.Parameters["FogRange"].SetValue(FogRange);
            _effect.Parameters["Thickness"].SetValue(Thickness(screen._sky == null ? 0.5f : screen._sky.TimeOfDay) * _settings.FogStrength);
            _effect.Parameters["VolumeTexture"].SetValue(_volume.Texture);
            _effect.Parameters["CloudTexture"].SetValue(_clouds);
        }

        /// <summary>Thin at noon, thick when the sun is low, and in between at night. The day runs from 0 to 1.</summary>
        static float Thickness(float day)
        {
            float hours = Math.Abs(day - 0.5f) * 24f;
            if (hours < 3f) return 0.007f;
            if (hours < 6f) return MathHelper.SmoothStep(0.007f, 0.014f, (hours - 3f) / 3f);
            return MathHelper.SmoothStep(0.014f, 0.011f, (hours - 6f) / 3f);
        }

        void DrawDistance(GraphicsDevice device, BlockTerrain terrain, Matrix toScreen, Vector3 eye)
        {
            _effect.Parameters["DistanceTexture"].SetValue((Texture2D)null);
            device.SetRenderTarget(_distance);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Black, 1f, 0);
            SetStates(device, BlendState.Opaque, DepthStencilState.None);
            DrawQuad(device, _distance.Width, _distance.Height, "Nothing", null);
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullCounterClockwise;
            device.Indices = terrain._staticIB;
            _effect.Parameters["PictureTexture"].SetValue(terrain._diffuseAlpha);
            _frustum.Matrix = toScreen;
            for (int i = 0; i < terrain._chunks.Length; i++)
            {
                RenderChunk chunk = terrain._chunks[i].GetChunk();
                try
                {
                    Vector3 corner = chunk._basePosition;
                    float dx = Math.Max(Math.Max(corner.X - eye.X, eye.X - corner.X - 16), 0), dz = Math.Max(Math.Max(corner.Z - eye.Z, eye.Z - corner.Z - 16), 0);
                    if (dx * dx + dz * dz > ColumnReach * ColumnReach || !chunk.TouchesFrustum(_frustum)) continue;
                    Set("WorldBase", corner);
                    Apply(device, "Distance");
                    DrawBlocks(device, Plain.GetValue(chunk) as List<VertexBufferKeeper>);
                    DrawBlocks(device, Fancy.GetValue(chunk) as List<VertexBufferKeeper>);
                }
                finally
                {
                    chunk.Release();
                }
            }
            device.SetVertexBuffer(null);
            device.Indices = null;
            device.SetRenderTarget(_rough);     // XNA does not let a picture into the shader while it is still being drawn into
        }

        static void DrawBlocks(GraphicsDevice device, List<VertexBufferKeeper> buffers)
        {
            if (buffers == null) return;
            foreach (VertexBufferKeeper b in buffers)
            {
                device.SetVertexBuffer(b.Buffer);
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, b.NumVertexesUsed, 0, b.NumVertexesUsed / 2);
            }
        }

        void Fill(GraphicsDevice device, RenderTarget2D target, string pass, Texture2D rough)
        {
            LetGo(device);
            device.SetRenderTarget(target);
            DrawQuad(device, target.Width, target.Height, pass, rough);
        }

        void DrawQuad(GraphicsDevice device, int width, int height, string pass, Texture2D rough)
        {
            Begin(device, width, height, pass, rough);
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _quad, 0, 2);
        }

        void Begin(GraphicsDevice device, int width, int height, string pass, Texture2D rough)
        {
            Set("HalfPixel", new Vector2(-PixelShift / width, PixelShift / height));
            _effect.Parameters["RoughTexture"].SetValue(rough);
            Apply(device, pass);
        }

        /// <summary>XNA forgets how the slots of a shader are read when the shader is applied, so that is set last.</summary>
        void Apply(GraphicsDevice device, string pass)
        {
            _passes[pass].Apply();
            for (int i = 0; i < Samplers.Length; i++) device.SamplerStates[FirstSlot + i] = Samplers[i];
        }

        /// <summary>A picture that is still set as a texture cannot be drawn into.</summary>
        static void LetGo(GraphicsDevice device)
        {
            for (int i = 0; i < Samplers.Length; i++) device.Textures[FirstSlot + i] = null;
        }

        /// <summary>Right after the terrain: darkens its corners.</summary>
        public void DrawShade(GraphicsDevice device)
        {
            if (!_shadeReady || _shade.IsContentLost) return;
            SetStates(device, Darken, DepthStencilState.None);
            _effect.Parameters["Strength"].SetValue(_settings.ShadingStrength);
            DrawQuad(device, _distance.Width, _distance.Height, "ShadeOnPicture", _shade);
            LetGo(device);
        }

        /// <summary>After the terrain and the reflections on it: the fog in front of them and of the sky.</summary>
        public void DrawFog(GraphicsDevice device)
        {
            if (!_fogReady || _fog.IsContentLost) return;
            SetStates(device, Cover, DepthStencilState.None);
            DrawQuad(device, _distance.Width, _distance.Height, "FogOnPicture", _fog);
            LetGo(device);
        }

        /// <summary>
        /// After everything else: the fog in front of creatures and things. First marks their pixels, which are the ones
        /// closer than the terrain. Then goes from far to near, and each pixel takes the first step that is in front of it.
        /// </summary>
        public void DrawFogOnThings(GraphicsDevice device)
        {
            if (!_fogReady || _fog.IsContentLost) return;
            int w = _distance.Width, h = _distance.Height;
            _alpha.SetAlpha(device, 0f, DepthStencilState.None);
            SetStates(device, ScreenQuad.AlphaOnly, InFront);
            DrawQuad(device, w, h, "Mark", null);
            SetStates(device, AddOnce, DepthStencilState.DepthRead);
            Begin(device, w, h, "FogOnThings", _fog);
            device.DrawUserPrimitives(PrimitiveType.TriangleList, _steps, 0, _steps.Length / 3);
            LetGo(device);
            _alpha.SetAlpha(device, 1f, DepthStencilState.None);
        }

        static void SetStates(GraphicsDevice device, BlendState blend, DepthStencilState depth)
        {
            device.BlendState = blend;
            device.DepthStencilState = depth;
            device.RasterizerState = RasterizerState.CullNone;
        }

        void Set(string name, Vector2 value) { _effect.Parameters[name].SetValue(value); }
        void Set(string name, Vector3 value) { _effect.Parameters[name].SetValue(value); }
        void Set(string name, Vector4 value) { _effect.Parameters[name].SetValue(value); }
        void Set(string name, Matrix value) { _effect.Parameters[name].SetValue(value); }

        static void Size(GraphicsDevice device, ref RenderTarget2D target, int width, int height, SurfaceFormat format, DepthFormat depth)
        {
            if (target != null && !target.IsDisposed && target.Width == width && target.Height == height) return;
            if (target != null) target.Dispose();
            target = new RenderTarget2D(device, width, height, false, format, depth);
        }

        public void Dispose()
        {
            _shadeReady = _fogReady = false;
            foreach (IDisposable d in new IDisposable[] { _effect, _alpha, _volume, _clouds, _distance, _rough, _shade, _fog })
                if (d != null) d.Dispose();
        }
    }
}

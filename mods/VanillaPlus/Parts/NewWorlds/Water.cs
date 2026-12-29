using System;
using System.IO;
using System.IO.Compression;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace NewWorlds
{
    /// <summary>
    /// Draws the water. All lakes have the same height, so one mirrored picture of the world serves them all.
    /// As an entity, this comes after everything else in the world, because it is see-through.
    /// </summary>
    class Water : Entity
    {
        const float DrawDistance = 0.25f;       // of the game's own scale, for the mirrored picture: 96 blocks
        const int Layers = 28;                  // of haze under water
        const float LayerStep = 1.4f, LayerHaze = 0.065f;
        const int Across = 24, Down = 14;        // faces of one ball of haze

        static readonly System.Reflection.FieldInfo LandReach = AccessTools.Field(typeof(BlockTerrain), "_farthestDrawDistanceSQ");

        readonly Lakes _lakes;
        readonly Settings _settings;
        Effect _effect;
        Texture2D _ripples;
        IndexBuffer _squares, _balls;
        VertexBuffer _haze;
        readonly BoundingFrustum _frustum = new BoundingFrustum(Matrix.Identity);
        readonly FilterCallback<Entity> _filter;
        RenderTarget2D _target;
        bool _made, _busy, _mirrored;
        int _eyeX, _eyeZ, _reach;               // chunks; reach is squared

        /// <summary>Called instead of throwing into the game's drawing.</summary>
        public Action<Exception> Failed;

        public Water(Lakes lakes, Settings settings)
        {
            _lakes = lakes;
            _settings = settings;
            _filter = Reflects;
            DrawPriority = 1000;
            BlendState = BlendState.AlphaBlend;
            DepthStencilState = DepthStencilState.DepthRead;
            RasterizerState = RasterizerState.CullNone;
        }

        /// <summary>What stays the same for the whole world. Only while holding the graphics card: see Gate.</summary>
        void Make(GraphicsDevice device)
        {
            _effect = new Effect(device, Unpack(WaterShader.Code));
            _ripples = MakeRipples(device);

            ushort[] squares = new ushort[256 * 6];
            for (int i = 0; i < 256; i++)
                for (int k = 0; k < 6; k++) squares[i * 6 + k] = (ushort)(i * 4 + (k < 3 ? k : k == 3 ? 0 : k - 2));
            _squares = new IndexBuffer(device, IndexElementSize.SixteenBits, squares.Length, BufferUsage.WriteOnly);
            _squares.SetData(squares);

            // Balls around the eye. The farther away something is, the more of them are in front of it.
            Vector4[] points = new Vector4[Layers * (Across + 1) * (Down + 1)];
            ushort[] faces = new ushort[Layers * Across * Down * 6];
            int n = 0, f = 0;
            for (int layer = Layers - 1; layer >= 0; layer--)
                for (int j = 0; j <= Down; j++)
                    for (int i = 0; i <= Across; i++)
                    {
                        double a = Math.PI * 2 * i / Across, b = Math.PI * j / Down;
                        if (i < Across && j < Down)
                        {
                            faces[f++] = (ushort)n; faces[f++] = (ushort)(n + 1); faces[f++] = (ushort)(n + Across + 1);
                            faces[f++] = (ushort)(n + 1); faces[f++] = (ushort)(n + Across + 2); faces[f++] = (ushort)(n + Across + 1);
                        }
                        points[n++] = new Vector4((float)(Math.Sin(b) * Math.Cos(a)), (float)Math.Cos(b), (float)(Math.Sin(b) * Math.Sin(a)), (layer + 0.7f) * LayerStep);
                    }
            _haze = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0)), n, BufferUsage.WriteOnly);
            _haze.SetData(points);
            _balls = new IndexBuffer(device, IndexElementSize.SixteenBits, f, BufferUsage.WriteOnly);
            _balls.SetData(faces);
            _made = true;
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

        /// <summary>Slopes of small waves, as red and green. It repeats without a seam.</summary>
        static Texture2D MakeRipples(GraphicsDevice device)
        {
            const int size = 128;
            Random random = new Random(3);
            float[] dx = new float[size * size], dy = new float[size * size];
            for (int wave = 0; wave < 34; wave++)
            {
                int fx = random.Next(-9, 10), fy = random.Next(-9, 10);
                float length = (float)Math.Sqrt(fx * fx + fy * fy), shift = (float)random.NextDouble() * MathHelper.TwoPi;
                if (length < 1) continue;
                for (int i = 0; i < dx.Length; i++)
                {
                    float s = (float)Math.Cos(MathHelper.TwoPi * (fx * (i % size) + fy * (i / size)) / size + shift) / (float)Math.Sqrt(length);
                    dx[i] += s * fx / length;
                    dy[i] += s * fy / length;
                }
            }
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(0.5f + dx[i] * 0.13f, 0.5f + dy[i] * 0.13f, 1f);
            Texture2D texture = new Texture2D(device, size, size, true, SurfaceFormat.Color);
            for (int level = 0, s = size; ; level++, s /= 2)
            {
                texture.SetData(level, null, pixels, 0, s * s);
                if (s == 1) return texture;
                Color[] half = new Color[s * s / 4];
                for (int i = 0; i < half.Length; i++)
                {
                    int at = i / (s / 2) * 2 * s + i % (s / 2) * 2;
                    half[i] = new Color((pixels[at].ToVector3() + pixels[at + 1].ToVector3() + pixels[at + s].ToVector3() + pixels[at + s + 1].ToVector3()) / 4);
                }
                pixels = half;
            }
        }

        /// <summary>Before the game draws a frame: sends changed water to the graphics card, and draws the mirrored world if a lake is in view.</summary>
        public void Prepare(GraphicsDevice device, GameTime time, GameScreen screen, CameraView main, BlockTerrain terrain)
        {
            _mirrored = false;
            Gate.Try(delegate { Renew(device); });
            if (!_made) return;

            PerspectiveCamera camera = main.Camera as PerspectiveCamera;
            RenderTarget2D picture = main.Target;
            if (!_settings.Reflections || camera == null || picture == null) return;
            Matrix view = camera.View, projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView.Radians,
                (float)picture.Width / picture.Height, camera.NearPlane, camera.FarPlane);
            Vector3 eye = Matrix.Invert(view).Translation;
            Look(terrain, eye, view * projection);
            if (eye.Y <= _lakes.Surface || !InView()) return;

            int w = Math.Max(1, (int)(picture.Width * _settings.ReflectionDetail)), h = Math.Max(1, (int)(picture.Height * _settings.ReflectionDetail));
            if (_target == null || _target.IsDisposed || _target.Width != w || _target.Height != h)
            {
                bool done = Gate.Try(delegate
                {
                    if (_target != null) _target.Dispose();
                    _target = null;
                    _target = new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.Depth24);
                });
                if (!done) return;
            }

            Matrix mirrorView = Matrix.CreateReflection(new Plane(0, 1, 0, -_lakes.Surface)) * view;
            // Flipping left and right undoes the mirror's effect on which way triangles face,
            // so everything can be drawn with the game's normal settings.
            Matrix flip = Matrix.CreateScale(-1, 1, 1);
            GameTime still = new GameTime(time.TotalGameTime, TimeSpan.Zero);   // drawing twice must not move clouds twice
            Vector3 oldEye = terrain.EyePos;
            float oldDistance = terrain.DrawDistance;
            device.SetRenderTarget(_target);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(terrain.FogColor.ToVector3()), 1f, 0);
            _busy = true;
            try
            {
                terrain.EyePos = new Vector3(oldEye.X, 2 * _lakes.Surface - oldEye.Y, oldEye.Z);
                terrain.DrawDistance = Math.Min(oldDistance, DrawDistance);
                Entity sky = screen._sky;
                if (sky != null && sky.Visible)
                {
                    sky.SetRenderState(device);
                    sky.Draw(device, still, mirrorView, projection * flip);
                }
                screen.mainScene.Draw(device, still, mirrorView, CutBelow(mirrorView, projection, _lakes.Surface - 0.05f) * flip, _filter);
            }
            finally
            {
                _busy = false;
                terrain.EyePos = oldEye;
                terrain.DrawDistance = oldDistance;
            }
            _mirrored = true;
        }

        /// <summary>Makes what is missing and sends the water that changed. What cannot be sent now stays marked as changed.</summary>
        void Renew(GraphicsDevice device)
        {
            if (!_made) Make(device);
            foreach (Pool p in _lakes.Pools)
            {
                if (!p.Changed) continue;
                p.Changed = false;
                if (p.Buffer != null) p.Buffer.Dispose();
                p.Buffer = null;
                if (p.Surface == null) continue;
                p.Buffer = new VertexBuffer(device, WaterVertex.Declaration, p.Surface.Length, BufferUsage.WriteOnly);
                p.Buffer.SetData(p.Surface);
            }
        }

        bool InView()
        {
            foreach (Pool p in _lakes.Pools) if (p.Buffer != null && Seen(p)) return true;
            return false;
        }

        /// <summary>
        /// Water ends where the land ends. The game draws land only up to the player's draw distance, and water beyond it would
        /// show islands as holes.
        /// </summary>
        void Look(BlockTerrain terrain, Vector3 eye, Matrix toScreen)
        {
            _frustum.Matrix = toScreen;
            _eyeX = (int)Math.Floor(eye.X) >> 4;
            _eyeZ = (int)Math.Floor(eye.Z) >> 4;
            _reach = (int)LandReach.GetValue(terrain);
        }

        bool Seen(Pool p)
        {
            int dx = p.X - _eyeX, dz = p.Z - _eyeZ;
            if (dx * dx >= _reach || dz * dz >= _reach) return false;
            Vector3 corner = new Vector3(p.X * 16, _lakes.Surface - 0.1f, p.Z * 16);
            return _frustum.Contains(new BoundingBox(corner, corner + new Vector3(16, 0.2f, 16))) != ContainmentType.Disjoint;
        }

        /// <summary>
        /// Tilts the near plane of the projection onto the water, so that nothing under it is drawn.
        /// See Eric Lengyel, "Oblique View Frustum Depth Projection and Clipping".
        /// </summary>
        static Matrix CutBelow(Matrix view, Matrix projection, float height)
        {
            Plane plane = Plane.Transform(new Plane(0, 1, 0, -height), view);
            Vector4 c = new Vector4(plane.Normal, plane.D);
            Vector4 corner = Vector4.Transform(new Vector4(Math.Sign(c.X), Math.Sign(c.Y), 1, 1), Matrix.Invert(projection));
            c *= 1f / Vector4.Dot(c, corner);
            projection.M13 = c.X;
            projection.M23 = c.Y;
            projection.M33 = c.Z;
            projection.M43 = c.W;
            return projection;
        }

        static bool Reflects(Entity e)
        {
            if (e is CastleMinerSky || e is Selector || e is CrackBoxEntity || e is GPSMarkerEntity || e is Water) return false;
            // The layers of the Glow and Reflections mod belong to the real view only.
            if (e.GetType().Namespace == "GlowAndReflections") return false;
            return CameraView.FilterDistortions(e);
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            // Other mods draw the world mirrored too. Our picture does not fit there.
            if (!_made || _busy || view.Determinant() < 0) return;
            try
            {
                DrawWater(device, gameTime, view, projection);
            }
            catch (Exception ex)
            {
                Visible = false;
                if (Failed != null) Failed(ex);
            }
        }

        void DrawWater(GraphicsDevice device, GameTime time, Matrix view, Matrix projection)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            Vector3 eye = Matrix.Invert(view).Translation, sun = terrain.SunlightColor.ToVector3();
            bool above = eye.Y > _lakes.Surface, inside = _lakes.Wet(eye);
            Look(terrain, eye, view * projection);

            EffectParameterCollection set = _effect.Parameters;
            // Right above the surface the near plane would cut a hole into the water, so it is drawn a little lower there.
            float sink = above ? Math.Max(0, 0.08f - (eye.Y - _lakes.Surface)) : 0;
            set["ViewProjection"].SetValue(Matrix.CreateTranslation(0, -sink, 0) * view * projection);
            set["Eye"].SetValue(eye);
            set["ToSun"].SetValue(terrain.VectorToSun);
            set["SunColor"].SetValue(terrain.SunSpecular.ToVector3());
            set["SunLight"].SetValue(Vector3.Min(sun + terrain.AmbientSunColor.ToVector3() * 0.5f, Vector3.One));
            set["TorchLight"].SetValue(terrain.TorchColor.ToVector3());
            set["FogColor"].SetValue(terrain.FogColor.ToVector3());
            set["SkyColor"].SetValue(terrain.FogColor.ToVector3());
            // The nearest place where the game may stop drawing. Near the end of the loaded land the eye is not quite in the middle.
            // The Render Distance mod draws land behind it and moves the fog away. Then there is no edge to hide.
            object moved = AppDomain.CurrentDomain.GetData("CMZLoader.FogScale");
            float fog = moved is float ? (float)moved : 1;
            set["FogScale"].SetValue(fog);
            set["Edge"].SetValue(true.Equals(AppDomain.CurrentDomain.GetData("CMZLoader.FarLand")) ? 100000 : Math.Min(((float)Math.Sqrt(_reach) - 1) * 16, 172f));
            set["Time"].SetValue((float)(time.TotalGameTime.TotalSeconds % 1000));
            bool mirror = _mirrored && _target != null && !_target.IsContentLost;
            set["Mirror"].SetValue(mirror ? 1f : 0f);
            set["ReflectionTexture"].SetValue(mirror ? _target : _ripples);
            set["RippleTexture"].SetValue(_ripples);

            // From below the surface hides what is above it, also from the haze.
            device.DepthStencilState = above ? DepthStencilState.DepthRead : DepthStencilState.Default;
            _effect.CurrentTechnique = _effect.Techniques[above ? "Above" : "Below"];
            _effect.CurrentTechnique.Passes[0].Apply();
            device.Indices = _squares;
            foreach (Pool p in _lakes.Pools)
            {
                if (p.Buffer == null || !Seen(p)) continue;
                device.SetVertexBuffer(p.Buffer);
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, p.Buffer.VertexCount, 0, p.Buffer.VertexCount / 2);
            }

            if (inside)
            {
                set["ViewProjection"].SetValue(view * projection);
                float deep = MathHelper.Clamp((_lakes.Surface - eye.Y) / 25, 0, 0.75f);
                Vector3 light = Vector3.Max(sun * (1 - deep), new Vector3(0.05f));
                set["Haze"].SetValue(new Vector4(new Vector3(0.07f, 0.36f, 0.43f) * light * LayerHaze, LayerHaze));
                device.DepthStencilState = DepthStencilState.DepthRead;
                _effect.CurrentTechnique = _effect.Techniques["Under"];
                _effect.CurrentTechnique.Passes[0].Apply();
                device.SetVertexBuffer(_haze);
                device.Indices = _balls;
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _haze.VertexCount, 0, _balls.IndexCount / 3);
            }
            device.SetVertexBuffer(null);
            device.Textures[0] = null;          // it becomes a render target again next frame
        }

        public void Dispose()
        {
            _made = false;
            Gate.Drop(_target, _effect, _ripples, _squares, _balls, _haze);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GlowAndReflections
{
    /// <summary>
    /// Emissive bloom. The game's own bloom blurs whatever is bright, snow included. This one blurs only
    /// what gives off light: that is marked in the alpha channel of the picture, which the game does not use.
    /// </summary>
    class Glow : IDisposable
    {
        const float Pull = 0.005f;              // see Mirror
        const float FadeFrom = 56f, FadeTo = 80f;
        const float FlameSize = 0.3f;
        const float NarrowPower = 1.2f, WidePower = 2.8f;
        const float NarrowBlur = 3f, WideBlur = 4f;

        /// <summary>Another mod's entity can have this method to draw its own glow. The output alpha is the strength.</summary>
        const string DrawGlowName = "DrawGlow";
        static readonly Type[] DrawGlowArguments = { typeof(GraphicsDevice), typeof(GameTime), typeof(Matrix), typeof(Matrix) };
        delegate void DrawGlowMethod(GraphicsDevice device, GameTime time, Matrix view, Matrix projection);

        static readonly BlendState TimesAlpha = Multiply(Blend.SourceAlpha, Blend.Zero);
        static readonly BlendState Screen = Multiply(Blend.InverseDestinationColor, Blend.One);
        static readonly BlendState AlphaMax = MakeAlphaMax();
        static readonly DepthStencilState InFront = MakeInFront();

        readonly Surfaces _surfaces;
        readonly Settings _settings;
        readonly Dictionary<Type, MethodInfo> _methods = new Dictionary<Type, MethodInfo>();
        readonly HashSet<Type> _failed = new HashSet<Type>();
        readonly List<VertexPositionColorTexture> _flames = new List<VertexPositionColorTexture>();
        Vector3[] _flameOffsets;
        ScreenQuad _quad;
        BasicEffect _faces, _discs;
        Texture2D _disc;
        Effect _blur;
        float[] _weights;
        Vector2[] _offsets;
        SpriteBatch _batch;
        RenderTarget2D _half, _narrow, _narrowTemp, _wide, _wideTemp;
        bool _spread;

        public Glow(Surfaces surfaces, Settings settings)
        {
            _surfaces = surfaces;
            _settings = settings;
        }

        static BlendState Multiply(Blend source, Blend destination)
        {
            BlendState b = new BlendState();
            b.ColorSourceBlend = b.AlphaSourceBlend = source;
            b.ColorDestinationBlend = b.AlphaDestinationBlend = destination;
            return b;
        }

        static BlendState MakeAlphaMax()
        {
            BlendState b = new BlendState();
            b.ColorWriteChannels = ColorWriteChannels.Alpha;
            b.ColorSourceBlend = b.AlphaSourceBlend = Blend.One;
            b.ColorDestinationBlend = b.AlphaDestinationBlend = Blend.One;
            b.ColorBlendFunction = b.AlphaBlendFunction = BlendFunction.Max;
            return b;
        }

        static DepthStencilState MakeInFront()
        {
            DepthStencilState d = new DepthStencilState();
            d.DepthBufferWriteEnable = false;
            d.DepthBufferFunction = CompareFunction.Greater;
            return d;
        }

        void Prepare(GraphicsDevice device)
        {
            if (_batch != null) return;
            _batch = new SpriteBatch(device);
            _quad = new ScreenQuad(device);
            _faces = new BasicEffect(device);
            _faces.VertexColorEnabled = true;
            _discs = new BasicEffect(device);
            _discs.VertexColorEnabled = true;
            _discs.TextureEnabled = true;

            const int size = 32;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).Length() / (size / 2f);
                    float a = MathHelper.Clamp((1 - r) * 2.5f, 0, 1);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            _disc = new Texture2D(device, size, size);
            _disc.SetData(pixels);

            _blur = CastleMinerZGame.Instance.Content.Load<Effect>("PostProcess\\GaussianBlur");
            _weights = new float[_blur.Parameters["SampleWeights"].Elements.Count];
            _offsets = new Vector2[_weights.Length];
            _flameOffsets = FlameOffsets();
        }

        /// <summary>Where the game puts the flame for each way a torch can hang, measured from the block's middle.</summary>
        static Vector3[] FlameOffsets()
        {
            Vector3[] result = new Vector3[6];
            TorchCloud.TorchOffset[] game = AccessTools.Field(typeof(TorchCloud), "Offsets").GetValue(null) as TorchCloud.TorchOffset[];
            for (int i = 0; i < result.Length && game != null && i < game.Length; i++) result[i] = game[i].FlameOffset;
            return result;
        }

        /// <summary>
        /// Right after the world is drawn, with its depth still there: alpha 0 everywhere, then the strength of
        /// the glow on every glowing thing that is not hidden behind something.
        /// </summary>
        public void DrawMask(GraphicsDevice device, GameTime time, Scene scene, Matrix view, Matrix projection)
        {
            Prepare(device);
            _quad.SetAlpha(device, 0f, DepthStencilState.None);

            Vector3 eye = Matrix.Invert(view).Translation;
            Matrix pull = Matrix.CreateTranslation(-eye) * Matrix.CreateScale(1 - Pull) * Matrix.CreateTranslation(eye);
            BoundingFrustum frustum = new BoundingFrustum(view * projection);
            SetStates(device);

            _faces.World = _discs.World = pull;
            _faces.View = _discs.View = view;
            _faces.Projection = _discs.Projection = projection;
            foreach (Column c in _surfaces.Columns)
            {
                if (c.Glow == null || !frustum.Intersects(c.GlowBox)) continue;
                float fade = Fade(Vector2.Distance(c.Middle, new Vector2(eye.X, eye.Z)));
                if (fade <= 0) continue;
                _faces.Alpha = fade;
                _faces.CurrentTechnique.Passes[0].Apply();
                device.DrawUserPrimitives(PrimitiveType.TriangleList, c.Glow, 0, c.Glow.Length / 3);
            }
            DrawFlames(device, view, eye, frustum);
            DrawOthers(device, time, scene, view, projection);
        }

        static void SetStates(GraphicsDevice device)
        {
            device.BlendState = AlphaMax;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullNone;
            device.SamplerStates[0] = SamplerState.LinearClamp;
        }

        static float Fade(float distance)
        {
            return MathHelper.Clamp((FadeTo - distance) / (FadeTo - FadeFrom), 0, 1);
        }

        void DrawFlames(GraphicsDevice device, Matrix view, Vector3 eye, BoundingFrustum frustum)
        {
            Vector3 right = new Vector3(view.M11, view.M21, view.M31) * FlameSize;
            Vector3 up = new Vector3(view.M12, view.M22, view.M32) * FlameSize;
            _flames.Clear();
            foreach (Column c in _surfaces.Columns)
            {
                if (c.Torches == null) continue;
                foreach (TorchSpot t in c.Torches)
                {
                    int facing = t.Facing >= BlockFace.NUM_FACES ? (int)BlockFace.POSY : (int)t.Facing;
                    Vector3 p = t.Middle + _flameOffsets[facing];
                    float fade = Fade(Vector3.Distance(p, eye));
                    if (fade <= 0 || !frustum.Intersects(new BoundingSphere(p, FlameSize * 1.5f))) continue;
                    // In front of the torch itself, so the stick does not cut the flame in half.
                    p += Vector3.Normalize(eye - p) * 0.12f;
                    Color color = new Color(1f, 1f, 1f, fade);
                    VertexPositionColorTexture a = new VertexPositionColorTexture(p - right + up, color, new Vector2(0, 0));
                    VertexPositionColorTexture b = new VertexPositionColorTexture(p + right + up, color, new Vector2(1, 0));
                    VertexPositionColorTexture d = new VertexPositionColorTexture(p + right - up, color, new Vector2(1, 1));
                    VertexPositionColorTexture e = new VertexPositionColorTexture(p - right - up, color, new Vector2(0, 1));
                    _flames.Add(a); _flames.Add(b); _flames.Add(d);
                    _flames.Add(a); _flames.Add(d); _flames.Add(e);
                }
            }
            if (_flames.Count == 0) return;
            _discs.Texture = _disc;
            _discs.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, _flames.ToArray(), 0, _flames.Count / 3);
        }

        void DrawOthers(GraphicsDevice device, GameTime time, Scene scene, Matrix view, Matrix projection)
        {
            for (int i = 0; i < scene.Children.Count; i++)
            {
                Entity e = scene.Children[i];
                Type type = e.GetType();
                MethodInfo method;
                if (!_methods.TryGetValue(type, out method))
                {
                    method = type.GetMethod(DrawGlowName, BindingFlags.Public | BindingFlags.Instance, null, DrawGlowArguments, null);
                    _methods.Add(type, method);
                }
                if (method == null || !e.Visible || _failed.Contains(type)) continue;
                try
                {
                    SetStates(device);
                    ((DrawGlowMethod)Delegate.CreateDelegate(typeof(DrawGlowMethod), e, method))(device, time, view, projection);
                }
                catch (Exception ex)
                {
                    _failed.Add(type);
                    Log.Error("The glow of " + type.FullName + " failed and is off", ex);
                }
            }
        }

        /// <summary>
        /// The hands and the item in them are drawn last, on an emptied depth buffer. So everything that is
        /// closer than the far end now is part of them, and must not glow.
        /// </summary>
        public void HideBehindHands(GraphicsDevice device)
        {
            if (_quad != null) _quad.SetAlpha(device, 0f, InFront);
        }

        /// <summary>
        /// Before the game puts the finished world picture on the screen: cuts out the marked parts and blurs them.
        /// This cannot wait until later, because the screen loses its picture when something else is drawn into.
        /// </summary>
        public void Spread(GraphicsDevice device, RenderTarget2D picture)
        {
            _spread = false;
            if (_batch == null) return;
            Size(device, ref _half, picture.Width / 2, picture.Height / 2);
            Size(device, ref _narrow, picture.Width / 4, picture.Height / 4);
            Size(device, ref _narrowTemp, picture.Width / 4, picture.Height / 4);
            Size(device, ref _wide, picture.Width / 8, picture.Height / 8);
            Size(device, ref _wideTemp, picture.Width / 8, picture.Height / 8);
            // Color x strength: the dark crust on lava stays dark, the hot cracks glow.
            Copy(device, picture, _half, TimesAlpha, null);
            Copy(device, _half, _narrow, BlendState.Opaque, null);
            Copy(device, _narrow, _wide, BlendState.Opaque, null);
            Blur(device, _narrow, _narrowTemp, NarrowBlur);
            Blur(device, _wide, _wideTemp, WideBlur);
            device.Textures[0] = null;
            _spread = true;
        }

        /// <summary>After the game has put the picture on the screen: lays the glow over whatever is being drawn into now.</summary>
        public void Composite(GraphicsDevice device, float fade)
        {
            float strength = _settings.GlowStrength * fade;
            if (!_spread || strength <= 0.01f) return;
            Add(device, _narrow, NarrowPower * strength);
            Add(device, _wide, WidePower * strength);
            device.Textures[0] = null;
        }

        void Add(GraphicsDevice device, Texture2D glow, float power)
        {
            for (; power > 0.01f; power -= 1f)
                Fill(glow, device.Viewport.Width, device.Viewport.Height, Screen, null, new Color(new Vector3(Math.Min(power, 1f))));
        }

        void Copy(GraphicsDevice device, Texture2D from, RenderTarget2D to, BlendState blend, Effect effect)
        {
            device.SetRenderTarget(to);
            device.Clear(Color.Transparent);
            Fill(from, to.Width, to.Height, blend, effect, Color.White);
        }

        void Fill(Texture2D from, int width, int height, BlendState blend, Effect effect, Color color)
        {
            _batch.Begin(SpriteSortMode.Immediate, blend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, effect);
            _batch.Draw(from, new Rectangle(0, 0, width, height), color);
            _batch.End();
        }

        void Blur(GraphicsDevice device, RenderTarget2D target, RenderTarget2D temp, float amount)
        {
            SetBlur(1f / target.Width, 0, amount);
            Copy(device, target, temp, BlendState.Opaque, _blur);
            SetBlur(0, 1f / target.Height, amount);
            Copy(device, temp, target, BlendState.Opaque, _blur);
        }

        /// <summary>The game sets the same values anew for its own bloom, so sharing the shader is safe.</summary>
        void SetBlur(float dx, float dy, float amount)
        {
            float total = 0;
            for (int i = 0; i < _weights.Length; i++)
            {
                // 0, +1, -1, +2, -2 ... each sample sits between two pixels and so averages them.
                int step = (i + 1) / 2;
                float at = step == 0 ? 0 : step * 2 - 0.5f;
                _weights[i] = (float)Math.Exp(-at * at / (2 * amount * amount)) * (step == 0 ? 1f : 2f);
                _offsets[i] = new Vector2(dx, dy) * (i % 2 == 1 ? at : -at);
                total += _weights[i];
            }
            for (int i = 0; i < _weights.Length; i++) _weights[i] /= total;
            _blur.Parameters["SampleWeights"].SetValue(_weights);
            _blur.Parameters["SampleOffsets"].SetValue(_offsets);
        }

        static void Size(GraphicsDevice device, ref RenderTarget2D target, int width, int height)
        {
            width = Math.Max(1, width);
            height = Math.Max(1, height);
            if (target != null && !target.IsDisposed && target.Width == width && target.Height == height) return;
            if (target != null) target.Dispose();
            target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None);
        }

        public void Dispose()
        {
            // Not _blur: the game owns it.
            foreach (IDisposable d in new IDisposable[] { _batch, _quad, _faces, _discs, _disc, _half, _narrow, _narrowTemp, _wide, _wideTemp })
                if (d != null) d.Dispose();
        }
    }
}

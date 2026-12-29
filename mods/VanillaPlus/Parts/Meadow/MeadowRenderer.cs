using System;
using System.IO;
using System.IO.Compression;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Meadow
{
    /// <summary>Draws the plants of all chunks in view, one call for each chunk.</summary>
    class MeadowRenderer : Entity
    {
        public const int MostQuads = 16000;             // in one part of a chunk: the corners need 16-bit numbers
        const int Slot = 9;                             // see Meadow.fx
        const float MirrorReach = 28, CaveReachOutside = 24, CaveReachInside = 64, CaveSpeed = 50;
        const float Lean = 1.3f;                        // how far plants may stick out of their chunk
        const double LookForFogEvery = 2;

        readonly Gardener _gardener;
        readonly GameScreen _screen;
        readonly float _distance, _wind;
        readonly Texture2D _sheet;
        readonly Effect _effect;
        readonly IndexBuffer _squares;
        readonly EffectTechnique _plants, _glow;
        readonly EffectParameter _pView, _pProjection, _pCorner, _pEye, _pFeet, _pSun, _pAmbient, _pTorch, _pFog, _pToSun, _pWaves, _pWind, _pReach, _pPull;
        readonly BoundingFrustum _frustum = new BoundingFrustum(Matrix.Identity);
        float _caveReach = CaveReachOutside, _surfaceNow, _cavesNow;
        double _nextLook;
        bool _fog;
        Vector3 _eye, _feet;

        /// <summary>Called instead of throwing into the game's drawing.</summary>
        public Action<Exception> Failed;

        /// <summary>In the last picture that was not a reflection.</summary>
        public int DrawnChunks, DrawnQuads;

        public MeadowRenderer(GraphicsDevice device, Gardener gardener, GameScreen screen, Settings settings, Texture2D sheet)
        {
            _gardener = gardener;
            _screen = screen;
            _distance = settings.Distance;
            _wind = settings.Wind * 0.095f;
            _sheet = sheet;
            DrawPriority = 150;                         // after the terrain and its corner shading and fog, before the water
            BlendState = BlendState.Opaque;
            DepthStencilState = DepthStencilState.Default;
            RasterizerState = RasterizerState.CullNone;

            _effect = new Effect(device, Unpack(MeadowShader.Code));
            _plants = _effect.Techniques["Plants"];
            _glow = _effect.Techniques["Glow"];
            _pView = Parameter("View"); _pProjection = Parameter("Projection"); _pCorner = Parameter("Corner");
            _pEye = Parameter("Eye"); _pFeet = Parameter("Feet"); _pToSun = Parameter("ToSun");
            _pSun = Parameter("SunLight"); _pAmbient = Parameter("AmbientSun"); _pTorch = Parameter("TorchLight"); _pFog = Parameter("FogColor");
            _pWaves = Parameter("Waves"); _pWind = Parameter("Wind"); _pReach = Parameter("Reach"); _pPull = Parameter("Pull");
            Parameter("Sheet").SetValue(sheet);

            ushort[] squares = new ushort[MostQuads * 6];
            for (int i = 0; i < MostQuads; i++)
                for (int k = 0; k < 6; k++) squares[i * 6 + k] = (ushort)(i * 4 + (k < 3 ? k : k == 3 ? 0 : k - 2));
            _squares = new IndexBuffer(device, IndexElementSize.SixteenBits, squares.Length, BufferUsage.WriteOnly);
            _squares.SetData(squares);
        }

        EffectParameter Parameter(string name)
        {
            EffectParameter p = _effect.Parameters[name];
            if (p == null) throw new InvalidDataException("The shader has no " + name + ".");
            return p;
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

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (CastleMinerZGame.Instance.DrawingReflection) return;
            try
            {
                BlockTerrain terrain = BlockTerrain.Instance;
                if (terrain == null || !terrain.IsReady) { _surfaceNow = _cavesNow = 0; return; }

                // Other mods draw the world mirrored, too. There only what stands close to the shore shows.
                bool mirrored = view.Determinant() < 0;
                _eye = Matrix.Invert(view).Translation;
                // The game draws land only up to the player's draw distance.
                float land = ((int)Math.Floor(8 * MathHelper.Clamp(terrain.DrawDistance, 0, 1)) + 3) * 16;
                _surfaceNow = Math.Min(Math.Min(_distance, land), mirrored ? MirrorReach : float.MaxValue);
                if (!mirrored)
                {
                    _feet = _eye - new Vector3(0, 1.2f, 0);
                    LookAround(terrain, gameTime);
                }
                _cavesNow = Math.Min(_caveReach, _surfaceNow);

                SetLight(terrain);
                _pFeet.SetValue(_feet);
                double t = gameTime.TotalGameTime.TotalSeconds;
                _pWaves.SetValue(new Vector3(Turn(t * 1.35), Turn(t * 1.9), Turn(t * 5.3)));
                _pWind.SetValue(_wind);
                _pPull.SetValue(_fog && !mirrored ? 1f : 0f);
                DrawAll(device, view, projection, _plants, !mirrored);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>
        /// Draws the glowing mushrooms once more, with alpha saying how strongly they glow. Only the GlowAndReflections mod calls
        /// this: it finds the method by name and sets the blend and depth states itself, right after the picture they are in.
        /// </summary>
        public void DrawGlow(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (_cavesNow <= 0) return;
            try
            {
                _surfaceNow = 0;                        // all of them count as caves
                DrawAll(device, view, projection, _glow, false);
            }
            catch (Exception ex) { Fail(ex); }
        }

        void Fail(Exception ex)
        {
            Visible = false;                            // the scene is in the middle of drawing it, so it stays there
            if (Failed != null) Failed(ex);
        }

        static float Turn(double angle) { return (float)(angle % (Math.PI * 2)); }

        /// <summary>Under ground the plants of caves are drawn farther. Their reach grows slowly, so that none of them pops up.</summary>
        void LookAround(BlockTerrain terrain, GameTime time)
        {
            int at = terrain.MakeIndexFromWorldIndexVector(IntVector3.FromVector3(_eye));
            int block = at < 0 ? Block.SKY_MASK : terrain._blocks[at];
            bool inside = !Block.IsSky(block) && Block.GetSunLightLevel(block) < 11;
            float step = CaveSpeed * (float)time.ElapsedGameTime.TotalSeconds, goal = inside ? CaveReachInside : CaveReachOutside;
            _caveReach += MathHelper.Clamp(goal - _caveReach, -step, step);

            // The fog of GlowAndReflections covers things that are clearly in front of the land behind them. Vines on a wall and
            // short grass are not, and would have no fog at all. So they are drawn a little closer to the eye while it is on.
            double now = time.TotalGameTime.TotalSeconds;
            if (now < _nextLook && now > _nextLook - LookForFogEvery * 2) return;
            _nextLook = now + LookForFogEvery;
            _fog = false;
            Entity parent = Parent;
            for (int i = 0; parent != null && i < parent.Children.Count; i++)
            {
                Entity e = parent.Children[i];
                if (e.Visible && e.DrawPriority == 55 && e.GetType().FullName == "GlowAndReflections.AirLayer") _fog = true;
            }
        }

        /// <summary>The same as BlockTerrain gives to its own effect.</summary>
        void SetLight(BlockTerrain terrain)
        {
            Vector3 sun = terrain.SunlightColor.ToVector3(), ambient = terrain.AmbientSunColor.ToVector3();
            if (_screen._sky != null && _screen._sky.drawLightning)
            {
                float part = terrain.AmbientSunColor.G / 255f;
                Vector3 flash = new Vector3(0.9f, 0.95f, 1f);
                sun = Vector3.Lerp(flash, sun, part);
                ambient = Vector3.Lerp(flash, ambient, part);
            }
            _pSun.SetValue(sun);
            _pAmbient.SetValue(ambient);
            _pTorch.SetValue(terrain.TorchColor.ToVector3());
            _pFog.SetValue(terrain.FogColor.ToVector3());
            _pToSun.SetValue(terrain.VectorToSun);
        }

        void DrawAll(GraphicsDevice device, Matrix view, Matrix projection, EffectTechnique way, bool count)
        {
            _effect.CurrentTechnique = way;
            EffectPass pass = way.Passes[0];
            _frustum.Matrix = view * projection;
            _pView.SetValue(view);
            _pProjection.SetValue(projection);
            _pEye.SetValue(_eye);
            device.Indices = _squares;
            int chunks = 0, quads = 0;
            for (int part = 0; part < 2; part++)
            {
                float reach = part == 0 ? _surfaceNow : _cavesNow;
                if (reach <= 0) continue;
                _pReach.SetValue(new Vector2(reach * 0.45f, reach));
                for (int i = 0; i < _gardener.Count; i++)
                {
                    Patch p = _gardener.Nearest(i);
                    VertexBuffer corners = p == null ? null : part == 0 ? p.Surface : p.Caves;
                    if (corners == null) continue;
                    Vector3 corner = new Vector3(p.X * 16, p.BottomY, p.Z * 16);
                    float dx = Math.Max(Math.Max(corner.X - _eye.X, _eye.X - corner.X - 16), 0), dz = Math.Max(Math.Max(corner.Z - _eye.Z, _eye.Z - corner.Z - 16), 0);
                    if (dx * dx + dz * dz >= reach * reach) continue;
                    BoundingBox box = new BoundingBox(
                        corner + new Vector3(-Lean, (part == 0 ? p.SurfaceLow : p.CavesLow) - Lean, -Lean),
                        corner + new Vector3(16 + Lean, (part == 0 ? p.SurfaceHigh : p.CavesHigh) + Lean, 16 + Lean));
                    ContainmentType seen;
                    _frustum.Contains(ref box, out seen);
                    if (seen == ContainmentType.Disjoint) continue;

                    _pCorner.SetValue(corner);
                    pass.Apply();
                    device.SamplerStates[Slot] = SamplerState.LinearClamp;      // XNA forgets this when a shader is applied
                    device.SetVertexBuffer(corners);
                    device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, corners.VertexCount, 0, corners.VertexCount / 2);
                    chunks++;
                    quads += corners.VertexCount / 4;
                }
            }
            device.SetVertexBuffer(null);
            if (!count) return;
            DrawnChunks = chunks;
            DrawnQuads = quads;
        }

        public void Dispose()
        {
            Card.Drop(_effect);
            Card.Drop(_squares);
        }
    }
}

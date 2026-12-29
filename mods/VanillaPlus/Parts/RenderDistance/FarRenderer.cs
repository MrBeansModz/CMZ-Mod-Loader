using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RenderDistance
{
    /// <summary>Draws the far land everywhere the game does not draw its own, and moves the fog back to where the land ends.</summary>
    class FarRenderer : Entity
    {
        class Region
        {
            public int X, Z, Low, High;
            public bool Coarse;
            public int[] Starts;
            public VertexBuffer Corners, Water;
            public int[] WaterStarts;

            public void Dispose()
            {
                if (Corners != null) Corners.Dispose();
                if (Water != null) Water.Dispose();
            }
        }

        /// <summary>The game's fog hides everything from here on.</summary>
        public const float GameFog = 196f;
        /// <summary>Other mods find the fog here, as a float. New Worlds needs it for its water. Missing: 1.</summary>
        public const string FogKey = "CMZLoader.FogScale";
        /// <summary>A bool next to it: land goes on behind the blocks that the game draws.</summary>
        public const string LandKey = "CMZLoader.FarLand";
        const int MostQuads = 16383;
        const float FogSpeed = 60;              // blocks a second, so that the view opens smoothly
        const float DeepFrom = -10, DeepTo = -26;       // under ground the game's own distances are back

        static FarRenderer _shown;
        static float _fogScale = 1;
        static bool _landShown;

        readonly BlockTerrain _terrain;
        readonly FarLand _land;
        readonly Settings _settings;
        readonly Effect _effect;
        readonly IndexBuffer _squares;
        readonly Dictionary<long, Region> _regions = new Dictionary<long, Region>();
        readonly List<Region> _gone = new List<Region>();
        readonly bool[] _far = new bool[FarLand.RegionChunks * FarLand.RegionChunks];
        readonly BoundingFrustum _frustum = new BoundingFrustum(Matrix.Identity);
        readonly EffectParameter _pView, _pCorner, _pEye, _pSun, _pAmbient, _pFog, _pToSun, _pScale;
        float _reach = GameFog;                 // blocks to the end of the fog
        float _open;                            // 0 deep under ground, where far land is not drawn
        int _drawn, _parts;

        public Action<Exception> Failed;

        public int Count { get { return _regions.Count; } }
        public int DrawnCorners { get { return _drawn; } }
        public int DrawCalls { get { return _parts; } }
        public float Reach { get { return _reach; } }

        public FarRenderer(GraphicsDevice device, BlockTerrain terrain, FarLand land, Settings settings)
        {
            _terrain = terrain;
            _land = land;
            _settings = settings;
            DrawPriority = 10;                  // after the blocks, before the corner shading, fog, plants and water of other mods
            BlendState = BlendState.Opaque;
            DepthStencilState = DepthStencilState.Default;
            RasterizerState = RasterizerState.CullCounterClockwise;
            _effect = new Effect(device, Unpack(FarLandShader.Code));
            _pView = _effect.Parameters["ViewProjection"]; _pCorner = _effect.Parameters["Corner"]; _pEye = _effect.Parameters["Eye"];
            _pSun = _effect.Parameters["SunLight"]; _pAmbient = _effect.Parameters["AmbientSun"]; _pFog = _effect.Parameters["FogColor"];
            _pToSun = _effect.Parameters["ToSun"]; _pScale = _effect.Parameters["FogScale"];

            ushort[] squares = new ushort[MostQuads * 6];
            for (int i = 0; i < MostQuads; i++)
                for (int k = 0; k < 6; k++) squares[i * 6 + k] = (ushort)(i * 4 + (k < 3 ? k : k == 3 ? 0 : k - 2));
            _squares = new IndexBuffer(device, IndexElementSize.SixteenBits, squares.Length, BufferUsage.WriteOnly);
            _squares.SetData(squares);
            _shown = this;

            // The game starts with a distance that does not fit its own number for it, and corrects that only after a change.
            float draw = terrain.DrawDistance;
            terrain.DrawDistance = draw > 0.5f ? 0 : 1;
            terrain.DrawDistance = draw;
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

        /// <summary>How many chunks the game draws in each direction, not counting the one with the player.</summary>
        static int NearChunks(BlockTerrain terrain) { return (int)Math.Floor(8 * MathHelper.Clamp(terrain.DrawDistance, 0, 1)) + 3; }

        /// <summary>Once a frame, outside of drawing.</summary>
        public void Update(GraphicsDevice device, float seconds)
        {
            Vector3 eye = _terrain.EyePos;
            int distance = _settings.Distance, near = NearChunks(_terrain) * 16;
            _land.Look(eye, distance, near);

            // The game's own threads make their buffers one at a time under this lock. If one is at it, there is the next frame.
            GraphicsDeviceLocker gate = GraphicsDeviceLocker.Instance;
            if (gate == null || gate.TryLockDevice())
            {
                try { Exchange(device, eye, distance); }
                finally { if (gate != null) gate.UnlockDevice(); }
            }

            // The fog ends where the finished land ends. Without far land it never gets thinner, or the edge would show.
            float goal = GameFog;
            if (distance > 0 && _terrain.IsReady) goal = Math.Max(GameFog, Math.Min(distance, Finished(eye, distance, near)));
            _reach = goal < _reach ? Math.Max(goal, _reach - FogSpeed * 2 * seconds) : Math.Min(goal, _reach + FogSpeed * seconds);
            if (!_terrain.IsReady) _reach = GameFog;        // a teleport: nobody sees the change
            _open = MathHelper.Clamp((eye.Y - DeepTo) / (DeepFrom - DeepTo), 0, 1);
            SetFog(MathHelper.Lerp(1, GameFog / _reach, _open) * (distance > 0 ? _settings.Haze : Math.Max(_settings.Haze, 1)));
            SetLand(_reach > GameFog && _open > 0);
        }

        /// <summary>New regions in, those far behind the player out.</summary>
        void Exchange(GraphicsDevice device, Vector3 eye, int distance)
        {
            for (int n = 0; n < 3; n++)
            {
                RegionMesh mesh = _land.Take();
                if (mesh == null) break;
                Add(device, mesh);
            }
            _gone.Clear();
            foreach (Region r in _regions.Values) if (FarLand.Away(r.X, r.Z, eye.X, eye.Z) > distance + 160) _gone.Add(r);
            foreach (Region r in _gone)
            {
                r.Dispose();
                _regions.Remove(FarLand.Key(r.X, r.Z));
                _land.Lost(r.X, r.Z);
            }
        }

        float Finished(Vector3 eye, int distance, int near)
        {
            int cx = (int)Math.Floor(eye.X / FarLand.RegionSize), cz = (int)Math.Floor(eye.Z / FarLand.RegionSize), around = distance / FarLand.RegionSize + 1;
            float nearest = distance;
            for (int rz = cz - around; rz <= cz + around; rz++)
                for (int rx = cx - around; rx <= cx + around; rx++)
                {
                    float away = FarLand.Away(rx, rz, eye.X, eye.Z);
                    if (away < nearest && !FarLand.Hidden(rx, rz, (int)Math.Floor(eye.X), (int)Math.Floor(eye.Z), near) && !_regions.ContainsKey(FarLand.Key(rx, rz))) nearest = away;
                }
            return nearest;
        }

        static void SetFog(float scale)
        {
            if (scale == _fogScale) return;
            _fogScale = scale;
            AppDomain.CurrentDomain.SetData(FogKey, scale);
        }

        static void SetLand(bool shown)
        {
            if (shown == _landShown) return;
            _landShown = shown;
            AppDomain.CurrentDomain.SetData(LandKey, shown);
        }

        void Add(GraphicsDevice device, RegionMesh mesh)
        {
            long key = FarLand.Key(mesh.X, mesh.Z);
            Region old;
            if (_regions.TryGetValue(key, out old)) old.Dispose();
            Region r = new Region { X = mesh.X, Z = mesh.Z, Low = mesh.Low, High = mesh.High, Coarse = mesh.Coarse, Starts = mesh.Starts };
            if (mesh.Corners.Length > 0)
            {
                r.Corners = new VertexBuffer(device, FarVertex.Declaration, mesh.Corners.Length, BufferUsage.WriteOnly);
                r.Corners.SetData(mesh.Corners);
            }
            if (mesh.Water != null && mesh.Water.Length > 0)
            {
                r.Water = new VertexBuffer(device, FarWaterVertex.Declaration, mesh.Water.Length, BufferUsage.WriteOnly);
                r.Water.SetData(mesh.Water);
                r.WaterStarts = mesh.WaterStarts;
            }
            _regions[key] = r;
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (_settings.Distance == 0 || !_terrain.IsReady || CastleMinerZGame.Instance.DrawingReflection) return;
            try
            {
                Vector3 eye = Matrix.Invert(view).Translation;
                if (_open <= 0) return;         // of the player. The eye of a mirror is under ground even on a mountain
                DrawLand(device, eye, view * projection);
            }
            catch (Exception ex)
            {
                Visible = false;                // the scene is in the middle of drawing it, so it stays there
                if (Failed != null) Failed(ex);
            }
        }

        void DrawLand(GraphicsDevice device, Vector3 eye, Matrix toScreen)
        {
            Vector3 sun = _terrain.SunlightColor.ToVector3(), ambient = _terrain.AmbientSunColor.ToVector3();
            GameScreen screen = CastleMinerZGame.Instance.GameScreen;
            if (screen != null && screen._sky != null && screen._sky.drawLightning)
            {
                float part = _terrain.AmbientSunColor.G / 255f;
                Vector3 flash = new Vector3(0.9f, 0.95f, 1f);
                sun = Vector3.Lerp(flash, sun, part);
                ambient = Vector3.Lerp(flash, ambient, part);
            }
            _pView.SetValue(toScreen);
            _pEye.SetValue(eye);
            _pSun.SetValue(sun);
            _pAmbient.SetValue(ambient);
            _pFog.SetValue(_terrain.FogColor.ToVector3());
            _pToSun.SetValue(_terrain.VectorToSun);
            _pScale.SetValue(_fogScale);
            DrawRegions(device, eye, toScreen, false);
        }

        /// <summary>
        /// Everything that the game does not draw itself. Water uses the effect of New Worlds, which is ready for it, so far
        /// lakes look exactly like the near ones.
        /// </summary>
        void DrawRegions(GraphicsDevice device, Vector3 eye, Matrix toScreen, bool water)
        {
            _frustum.Matrix = toScreen;
            device.Indices = _squares;

            const int side = FarLand.RegionChunks;
            // The game measures from the chunk its own camera is in, also in mirrors.
            int near = NearChunks(_terrain), chunkX = (int)Math.Floor(_terrain.EyePos.X) >> 4, chunkZ = (int)Math.Floor(_terrain.EyePos.Z) >> 4;
            int minX = _terrain._worldMin.X >> 4, minZ = _terrain._worldMin.Z >> 4;
            float reach = Math.Max(_reach, GameFog);
            int drawn = 0, parts = 0;
            foreach (Region r in _regions.Values)
            {
                VertexBuffer corners = water ? r.Water : r.Corners;
                int[] starts = water ? r.WaterStarts : r.Starts;
                if (corners == null || FarLand.Away(r.X, r.Z, eye.X, eye.Z) >= reach) continue;
                Vector3 corner = new Vector3(r.X * FarLand.RegionSize, -64, r.Z * FarLand.RegionSize);
                BoundingBox box = new BoundingBox(corner + new Vector3(0, r.Low - 1, 0), corner + new Vector3(FarLand.RegionSize, r.High, FarLand.RegionSize));
                ContainmentType seen;
                _frustum.Contains(ref box, out seen);
                if (seen == ContainmentType.Disjoint) continue;

                for (int i = 0; i < side * side; i++)
                {
                    int cx = r.X * side + i % side, cz = r.Z * side + i / side;
                    _far[i] = Math.Abs(cx - chunkX) > near || Math.Abs(cz - chunkZ) > near || !Built(cx - minX, cz - minZ, cx * 16, cz * 16);
                }
                bool ready = false;
                for (int i = 0; i < side * side; )
                {
                    if (!_far[i]) { i++; continue; }
                    int first = i;
                    while (i < side * side && _far[i]) i++;
                    int start = starts[first], count = starts[i] - start;
                    if (count == 0) continue;
                    if (!ready)
                    {
                        ready = true;
                        if (!water)
                        {
                            _pCorner.SetValue(corner);
                            _effect.CurrentTechnique.Passes[0].Apply();
                        }
                        device.SetVertexBuffer(corners);
                    }
                    // Up to 16 chunks fit into the 16-bit numbers of the corners by far, see the test.
                    device.DrawIndexedPrimitives(PrimitiveType.TriangleList, start, 0, count, 0, count / 2);
                    drawn += count;
                    parts++;
                }
            }
            device.SetVertexBuffer(null);
            if (water) return;
            _drawn = drawn;
            _parts = parts;
        }

        /// <summary>Has the game something to draw there? If not yet, the far land fills the hole.</summary>
        bool Built(int x, int z, int worldX, int worldZ)
        {
            if (x < 0 || z < 0 || x >= 24 || z >= 24) return false;
            RenderChunk chunk = _terrain._chunks[x + z * 24].GetChunk();
            bool built = chunk.HasGeometry() && (int)chunk._basePosition.X == worldX && (int)chunk._basePosition.Z == worldZ;
            chunk.Release();
            return built;
        }

        public void Dispose()
        {
            if (_shown == this) _shown = null;
            SetFog(1);
            SetLand(false);
            foreach (Region r in _regions.Values) r.Dispose();
            _regions.Clear();
            _effect.Dispose();
            _squares.Dispose();
        }

        /// <summary>After a failure the game's own fog is back.</summary>
        public static void ResetFog() { _shown = null; SetFog(1); SetLand(false); }

        /// <summary>
        /// The shaders for blocks take the fog from the distance between a corner and the eye in view space. So everything is
        /// made smaller there, and bigger again on the way to the screen. The picture stays the same, only the fog moves away.
        /// </summary>
        static void MoveFog(ref Matrix view, ref Matrix projection)
        {
            if (_shown == null || _fogScale == 1) return;
            view = view * Matrix.CreateScale(_fogScale);
            projection = Matrix.CreateScale(1 / _fogScale) * projection;
        }

        [HarmonyPatch(typeof(BlockTerrain), "Draw")]
        static class BlocksPatch
        {
            [HarmonyPriority(Priority.First)]
            static void Prefix(ref Matrix view, ref Matrix projection) { MoveFog(ref view, ref projection); }
        }

        static System.Reflection.FieldInfo _waterEffect;

        /// <summary>The water of the New Worlds mod. Patched by hand as well.</summary>
        public static void PatchWater(Harmony harmony)
        {
            Type water = AccessTools.TypeByName("NewWorlds.Water");
            System.Reflection.MethodInfo draw = water == null ? null : AccessTools.DeclaredMethod(water, "DrawWater");
            _waterEffect = water == null ? null : AccessTools.Field(water, "_effect");
            if (draw == null || _waterEffect == null) return;
            System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            harmony.Patch(draw, new HarmonyMethod(typeof(FarRenderer).GetMethod("WaterPrefix", hidden)), new HarmonyMethod(typeof(FarRenderer).GetMethod("WaterPostfix", hidden)));
        }

        // From below the far surface comes first, because New Worlds ends with the haze, which has to be in front of it.
        static void WaterPrefix(object __instance, GraphicsDevice device, Matrix view, Matrix projection)
        {
            if (Below(view)) DrawFarWater(__instance, device, view, projection, true);
        }

        static void WaterPostfix(object __instance, GraphicsDevice device, Matrix view, Matrix projection)
        {
            if (!Below(view)) DrawFarWater(__instance, device, view, projection, false);
        }

        static bool Below(Matrix view) { return Matrix.Invert(view).Translation.Y <= BlockTerrain.Instance.WaterLevel; }

        static void DrawFarWater(object water, GraphicsDevice device, Matrix view, Matrix projection, bool below)
        {
            FarRenderer me = _shown;
            if (me == null || !me.Visible || me._settings.Distance == 0 || me._open <= 0) return;
            try
            {
                Effect effect = (Effect)_waterEffect.GetValue(water);
                Vector3 eye = Matrix.Invert(view).Translation;
                // Above, the near water has just set everything. Below, the light is still that of the last picture.
                if (below)
                {
                    effect.Parameters["ViewProjection"].SetValue(view * projection);
                    effect.Parameters["Eye"].SetValue(eye);
                    device.DepthStencilState = DepthStencilState.Default;
                }
                effect.CurrentTechnique = effect.Techniques[below ? "Below" : "Above"];
                effect.CurrentTechnique.Passes[0].Apply();
                me.DrawRegions(device, eye, view * projection, true);
                device.Textures[0] = null;      // it becomes a render target again next frame
            }
            catch (Exception ex)
            {
                me.Visible = false;
                if (me.Failed != null) me.Failed(ex);
            }
        }

        /// <summary>The plants of the Meadow mod have the same fog as blocks. Patched by hand, because the mod can be missing.</summary>
        public static void PatchPlants(Harmony harmony)
        {
            Type plants = AccessTools.TypeByName("Meadow.MeadowRenderer");
            if (plants == null) return;
            // DrawGlow draws the shining plants once more, exactly over the first picture.
            foreach (string name in new[] { "Draw", "DrawGlow" })
            {
                System.Reflection.MethodInfo draw = AccessTools.DeclaredMethod(plants, name);
                if (draw != null) harmony.Patch(draw, new HarmonyMethod(typeof(FarRenderer).GetMethod("PlantsPrefix", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            }
        }

        static void PlantsPrefix(ref Matrix view, ref Matrix projection) { MoveFog(ref view, ref projection); }
    }
}

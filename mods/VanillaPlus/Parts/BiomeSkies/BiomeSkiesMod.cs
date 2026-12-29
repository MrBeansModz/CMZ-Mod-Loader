using System;
using System.Diagnostics;
using System.Threading.Tasks;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.GraphicsProfileSupport;
using DNA.CastleMinerZ.Terrain;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BiomeSkies
{
    /// <summary>
    /// Puts a new sky in place of the game's own, one for every biome. If anything in it fails, the game's sky is back.
    /// </summary>
    public class BiomeSkiesMod : Mod
    {
        const float HellLevel = -32f;       // the game's sky is fully black from here down
        const float Jump = 40f;             // blocks in one frame: a teleport, not a walk
        const float HourJump = 0.25f;

        static BiomeSkiesMod _me;

        Settings _settings;
        Task<Color[]> _noise;
        SkyPainter _painter;
        readonly SkyLight _light = new SkyLight();
        Vector3 _lastPlace;
        float _lastHour, _under;
        TimeSpan _lastTime;
        bool _fresh, _lit;

        public override void Load()
        {
            _settings = Settings.Load(Info.Folder);
            if (!GraphicsProfileManager.Instance.IsHiDef)
            {
                LogInfo("This graphics card runs the game in its low-detail mode, so the game's own sky stays.");
                return;
            }
            // Takes a second or two, so it runs beside the menu.
            _noise = Task.Factory.StartNew<Color[]>(delegate
            {
                Stopwatch watch = Stopwatch.StartNew();
                Color[] noise = CloudNoise.Make();
                LogInfo("clouds worked out in " + watch.ElapsedMilliseconds + " ms");
                return noise;
            });
            _me = this;
        }

        public override void OnWorldEnter()
        {
            _fresh = true;
            _lit = false;
            _light.Wind = new Vector4(0, 0, 0, 0);
        }

        public override void OnWorldExit() { _lit = false; }

        static void Fail(Exception ex)
        {
            BiomeSkiesMod me = _me;
            _me = null;
            Log.Error("Biome Skies failed, so the game's own sky is back", ex);
            if (me != null && me._painter != null)
                try { me._painter.Dispose(); } catch (Exception) { }
        }

        /// <summary>
        /// New Worlds stores in each world which land it was built with. From 7002 on the areas are wider; every other world, also an
        /// older one of that mod, has the game's distances.
        /// </summary>
        bool NewLand { get { return Game.CurrentWorld != null && (int)Game.CurrentWorld._terrainVersion >= 7002; } }

        /// <summary>After the game worked out its light for this moment. Sets the sun and the fog to match the new sky.</summary>
        void LightChanged(float day)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            if (terrain == null || Game.LocalPlayer == null) return;
            Vector3 at = Game.LocalPlayer.LocalPosition;
            _light.Set(Places.At(at.X, at.Z, NewLand), day - (float)Math.Floor(day), at.Y < HellLevel);
            terrain.VectorToSun = _light.GroundLight;
            _lit = true;
        }

        /// <summary>1 in the open, 0 where the game's sky is black, and 1 again deeper down, where the smoke glows.</summary>
        static float Brightness(float y)
        {
            return y < HellLevel ? MathHelper.Clamp((HellLevel - y) / 8f, 0, 1) : MathHelper.Clamp((y - HellLevel) / 8f, 0, 1);
        }

        /// <summary>Before the game draws anything of this frame: paints a part of the next sky picture.</summary>
        void BeforeFrame(GraphicsDevice device, GameTime time)
        {
            if (!_lit || BlockTerrain.Instance == null || !BlockTerrain.Instance.IsReady) return;
            if (_painter == null)
            {
                // Until the clouds are worked out, the game's own sky is shown. Waiting here would freeze the game.
                if (!_noise.IsCompleted) return;
                LogInfo("starting the sky");
                _painter = new SkyPainter(device, SkyPainter.Unpack(BiomeSkiesShader.Code), _noise.Result, _settings.Size);
                _noise = null;
                LogInfo("painting the first sky");
            }
            float seconds = MathHelper.Clamp((float)(time.TotalGameTime - _lastTime).TotalSeconds, 0, 0.1f);
            _lastTime = time.TotalGameTime;
            Vector3 at = Game.LocalPlayer.LocalPosition;
            _light.Seconds += seconds;
            float wind = _light.Place.Wind * seconds;
            _light.Wind += new Vector4(wind, wind * 0.35f, wind * 1.6f, wind * 0.9f);

            // Fog from the bright sky would glow in caves, so it fades out under ground.
            float under = MathHelper.Clamp((BlockTerrain.Instance.DepthUnderGround(at) - 3) / 8f, 0, 1);
            _under = _fresh ? under : _under + MathHelper.Clamp(under - _under, -seconds, seconds);

            float hours = Math.Abs(_light.Hour - _lastHour);
            bool jump = _fresh || Vector3.Distance(at, _lastPlace) > Jump || Math.Min(hours, 24 - hours) > HourJump
                || at.Y < HellLevel != _lastPlace.Y < HellLevel;
            _fresh = false;
            _lastPlace = at;
            _lastHour = _light.Hour;
            try
            {
                bool was = _painter.Ready;
                _painter.Paint(_light, jump);
                if (!was && _painter.Ready) LogInfo("sky ready");
            }
            finally
            {
                device.SetRenderTarget(Game.OffScreenBuffer);   // keeps its contents
            }
        }

        bool Draw(CastleMinerSky sky, GraphicsDevice device, Matrix view, Matrix projection)
        {
            if (_painter == null || !_painter.Ready || !_lit) return false;
            float y = Game.LocalPlayer.LocalPosition.Y, light = Brightness(y);
            _painter.Show(_light, view, projection, light, sky.drawLightning);
            if (_settings.Fog)
            {
                Vector3 look = Matrix.Invert(view).Forward;
                Vector3 fog = _light.Horizon(look).ToVector3() * light;
                BlockTerrain terrain = BlockTerrain.Instance;
                // The game works its own fog out again before every frame, so this never adds up.
                if (y >= HellLevel) fog = Vector3.Lerp(fog, Vector3.Min(fog, GameFog), _under);
                terrain.FogColor = new Color(fog);
            }
            return true;
        }

        static readonly Vector3 GameFog = new Vector3(0.03f, 0.045f, 0.05f);

        [HarmonyPatch(typeof(GameScreen), "Day", MethodType.Setter)]
        static class LightPatch
        {
            static void Postfix(float value)
            {
                if (_me == null) return;
                try { _me.LightChanged(value); }
                catch (Exception ex) { Fail(ex); }
            }
        }

        [HarmonyPatch(typeof(GameScreen), "OnDraw")]
        static class FramePatch
        {
            static void Prefix(GraphicsDevice device, GameTime gameTime)
            {
                if (_me == null) return;
                try { _me.BeforeFrame(device, gameTime); }
                catch (Exception ex) { Fail(ex); }
            }
        }

        /// <summary>Mirrors draw the sky through this method too, with a camera of their own.</summary>
        [HarmonyPatch(typeof(CastleMinerSky), "Draw")]
        static class SkyPatch
        {
            static bool Prefix(CastleMinerSky __instance, GraphicsDevice device, Matrix view, Matrix projection)
            {
                if (_me == null) return true;
                try { return !_me.Draw(__instance, device, view, projection); }
                catch (Exception ex) { Fail(ex); return true; }
            }
        }
    }
}

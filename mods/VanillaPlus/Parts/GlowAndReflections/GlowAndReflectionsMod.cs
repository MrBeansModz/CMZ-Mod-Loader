using System;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.GraphicsProfileSupport;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GlowAndReflections
{
    /// <summary>Connects the effects to the places where the game draws a frame.</summary>
    public class GlowAndReflectionsMod : Mod
    {
        static GlowAndReflectionsMod _me;

        Settings _settings;
        Surfaces _surfaces;
        Mirror _mirror;
        Glow _glow;
        Air _air;
        AirLayer _shadeLayer, _fogLayer;
        CameraView _main, _hands;
        PostProcessView _post;
        GameScreen _screen;

        public override void Load()
        {
            _settings = Settings.Load(Info.Folder);
            if (!GraphicsProfileManager.Instance.IsHiDef)
            {
                LogInfo("This graphics card runs the game in its low-detail mode, so its effects are off.");
                _settings.Glow = _settings.Reflections = _settings.Shading = _settings.Fog = false;
            }
            _me = this;
        }

        public override void OnWorldEnter()
        {
            _screen = Game.GameScreen;
            _main = Field<CameraView>("mainView");
            _hands = Field<CameraView>("_fpsView");
            _post = Field<PostProcessView>("_postProcessView");
            _surfaces = new Surfaces();
            if (_settings.Reflections)
            {
                _mirror = new Mirror(_surfaces, _settings);
                _screen.mainScene.Children.Add(_mirror);
            }
            _main.AfterDraw += MainDrawn;
            if (_settings.Shading || _settings.Fog) StartAir();
            if (_settings.Glow)
            {
                _glow = new Glow(_surfaces, _settings);
                _hands.AfterDraw += HandsDrawn;
                _post.BeforeDraw += BeforePost;
                _post.AfterDraw += PostDrawn;
            }
        }

        public override void OnWorldExit()
        {
            StopMirror();
            StopGlow();
            StopAir();
            if (_shadeLayer != null) _shadeLayer.RemoveFromParent();
            if (_fogLayer != null) _fogLayer.RemoveFromParent();
            _shadeLayer = _fogLayer = null;
            if (_main != null) _main.AfterDraw -= MainDrawn;
            _main = null;
            _surfaces = null;
            _screen = null;
        }

        T Field<T>(string name) where T : class
        {
            T value = AccessTools.Field(typeof(GameScreen), name).GetValue(_screen) as T;
            if (value == null) throw new InvalidOperationException("The game screen has no " + name + ".");
            return value;
        }

        /// <summary>A graphics card or driver that refuses the shader only costs these two effects.</summary>
        void StartAir()
        {
            try
            {
                _air = new Air(Game.GraphicsDevice, _settings);
                _shadeLayer = new AirLayer(40, delegate(GraphicsDevice d) { GuardAir(delegate { _air.DrawShade(d); }); });
                _fogLayer = new AirLayer(55, delegate(GraphicsDevice d) { GuardAir(delegate { _air.DrawFog(d); }); });
                _screen.mainScene.Children.Add(_shadeLayer);
                _screen.mainScene.Children.Add(_fogLayer);
            }
            catch (Exception ex)
            {
                Log.Error("Corner shading and fog could not start and are off until the next world", ex);
                StopAir();
            }
        }

        void StopAir()
        {
            // Only hides the layers, because this can run while the scene that holds them is being drawn.
            if (_shadeLayer != null) _shadeLayer.Visible = false;
            if (_fogLayer != null) _fogLayer.Visible = false;
            if (_air != null) _air.Dispose();
            _air = null;
        }

        void GuardAir(Action draw)
        {
            if (_air == null) return;
            try
            {
                draw();
            }
            catch (Exception ex)
            {
                Log.Error("Corner shading and fog failed and are off until the next world", ex);
                StopAir();
            }
        }

        void StopMirror()
        {
            if (_mirror == null) return;
            _mirror.RemoveFromParent();
            _mirror.Dispose();
            _mirror = null;
        }

        void StopGlow()
        {
            if (_glow == null) return;
            _hands.AfterDraw -= HandsDrawn;
            _post.BeforeDraw -= BeforePost;
            _post.AfterDraw -= PostDrawn;
            _glow.Dispose();
            _glow = null;
        }

        /// <summary>Before the game draws anything of this frame.</summary>
        void BeforeFrame(GameScreen screen, GraphicsDevice device, GameTime time)
        {
            if (screen != _screen || (_mirror == null && _glow == null && _air == null)) return;
            BlockTerrain terrain = BlockTerrain.Instance;
            if (terrain == null || !terrain.IsReady) return;
            try
            {
                if (_mirror != null || _glow != null) DrawMirror(device, time, terrain);
                GuardAir(delegate { _air.Prepare(device, time, _screen, _main, terrain); });
            }
            finally
            {
                device.SetRenderTarget(Game.OffScreenBuffer);   // usually null, which is the screen; nothing of this frame is on it yet
            }
        }

        void DrawMirror(GraphicsDevice device, GameTime time, BlockTerrain terrain)
        {
            try
            {
                _surfaces.Update(terrain);
            }
            catch (Exception ex)
            {
                Log.Error("Glow and reflections could not read the world and are off until the next world", ex);
                StopMirror();
                StopGlow();
                return;
            }
            if (_mirror == null) return;
            try
            {
                _mirror.Render(device, time, _screen, _main, terrain);
            }
            catch (Exception ex)
            {
                Log.Error("Reflections failed and are off until the next world", ex);
                StopMirror();
            }
        }

        void MainDrawn(object sender, DrawEventArgs e)
        {
            GuardAir(delegate { _air.DrawFogOnThings(e.Device); });     // before the glow, which marks its own pixels
            GuardGlow(delegate
            {
                PerspectiveCamera camera = _main.Camera as PerspectiveCamera;
                if (camera != null) _glow.DrawMask(e.Device, e.GameTime, _screen.mainScene, camera.View, camera.GetProjection(e.Device));
            });
        }

        void HandsDrawn(object sender, DrawEventArgs e)
        {
            GuardGlow(delegate { _glow.HideBehindHands(e.Device); });
        }

        void BeforePost(object sender, DrawEventArgs e)
        {
            GuardGlow(delegate { _glow.Spread(e.Device, _post.OffScreenTarget); });
        }

        void PostDrawn(object sender, DrawEventArgs e)
        {
            // The game fades the sharp picture out behind menus and on death. The glow fades with it.
            float fade = MathHelper.Clamp(_post.BloomSettings.BaseIntensity, 0f, 1f);
            GuardGlow(delegate { _glow.Composite(e.Device, fade); });
        }

        void GuardGlow(Action draw)
        {
            if (_glow == null) return;
            try
            {
                draw();
            }
            catch (Exception ex)
            {
                Log.Error("Glow failed and is off until the next world", ex);
                StopGlow();
            }
        }

        [HarmonyPatch(typeof(GameScreen), "OnDraw")]
        static class FramePatch
        {
            static void Prefix(GameScreen __instance, GraphicsDevice device, GameTime gameTime)
            {
                if (_me != null) _me.BeforeFrame(__instance, device, gameTime);
            }
        }
    }
}

using System;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.GraphicsProfileSupport;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace NewWorlds
{
    /// <summary>Connects the land and the water to the game.</summary>
    public class NewWorldsMod : Mod
    {
        static NewWorldsMod _me;

        Settings _settings;
        Lakes _lakes;
        Water _water;
        CameraView _main;
        GameScreen _screen;

        public override void Load()
        {
            _settings = Settings.Load(Info.Folder);
            Worlds.ForNewWorlds = _settings.NewLand && Info.Enabled;      // switched off, it still runs for the worlds that have the new land
            _me = this;
        }

        internal static void Say(string text) { if (_me != null) _me.ShowMessage(text); }

        public override void OnWorldEnter()
        {
            StopWater();
            _screen = Game.GameScreen;
            int land = (int)Game.CurrentWorld._terrainVersion;
            if (land != 1 && !Recipe.Knows(land)) ShowMessage("This world was made with a newer version of New Worlds, so its land is wrong here. Please don't build in it.");
            if (!Worlds.Has(Game.CurrentWorld)) return;
            _lakes = new Lakes(Recipe.SeaOf((int)Game.CurrentWorld._terrainVersion));
            if (!GraphicsProfileManager.Instance.IsHiDef)
            {
                LogInfo("This graphics card runs the game in its low-detail mode, so water cannot be shown.");
                return;
            }
            try
            {
                _main = AccessTools.Field(typeof(GameScreen), "mainView").GetValue(_screen) as CameraView;
                _water = new Water(_lakes, _settings);
                _water.Failed = WaterFailed;
                _screen.mainScene.Children.Add(_water);
            }
            catch (Exception ex) { WaterFailed(ex); }
        }

        public override void OnWorldExit()
        {
            StopWater();
            _screen = null;
        }

        void WaterFailed(Exception ex)
        {
            Log.Error("Water cannot be drawn until the next world. It is still there to swim in", ex);
            if (_water != null) _water.Visible = false;     // the scene may be in the middle of drawing it
        }

        void StopWater()
        {
            if (_water != null) { _water.RemoveFromParent(); _water.Dispose(); }
            if (_lakes != null) _lakes.Dispose();
            _water = null;
            _lakes = null;
            _main = null;
        }

        /// <summary>Before the game draws anything of this frame.</summary>
        void BeforeFrame(GameScreen screen, GraphicsDevice device, GameTime time)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            if (screen != _screen || _lakes == null || terrain == null || !terrain.IsReady) return;
            Recipe land = Worlds.Current(terrain);
            if (land == null) return;
            _lakes.Update(terrain, land);
            if (_water == null || !_water.Visible) return;
            try
            {
                _water.Prepare(device, time, _screen, _main, terrain);
            }
            catch (Exception ex) { WaterFailed(ex); }
            finally { device.SetRenderTarget(Game.OffScreenBuffer); }       // keeps its contents
        }

        [HarmonyPatch(typeof(GameScreen), "OnDraw")]
        static class FramePatch
        {
            static void Prefix(GameScreen __instance, GraphicsDevice device, GameTime gameTime)
            {
                NewWorldsMod me = _me;
                if (me == null || me._lakes == null) return;
                try { me.BeforeFrame(__instance, device, gameTime); }
                catch (Exception ex)
                {
                    Log.Error("Water failed and is off until the next world", ex);
                    me.StopWater();
                }
            }
        }

        /// <summary>The game asks this for swimming, breath and drowning. It would treat every cave below the lakes as flooded.</summary>
        [HarmonyPatch(typeof(BlockTerrain), "DepthUnderWater")]
        static class DepthPatch
        {
            static bool Prefix(BlockTerrain __instance, Vector3 location, ref float __result)
            {
                Lakes lakes = _me == null ? null : _me._lakes;
                // Feet rest a hair above or below the block that they stand on.
                __result = lakes != null && lakes.Wet(location + new Vector3(0, 0.1f, 0)) ? Math.Max(__instance.WaterLevel - location.Y, 0) : 0;
                return false;
            }
        }

        /// <summary>
        /// Without air the game only counts health down, below zero and without end, because it has hardly any deep water.
        /// Drowning now ends like any other death, in Creative too, where players keep their items.
        /// </summary>
        [HarmonyPatch(typeof(InGameHUD), "OnUpdate")]
        static class DrownPatch
        {
            static bool _failed;

            static void Postfix(InGameHUD __instance)
            {
                if (_failed || _me == null || _me._lakes == null || __instance.PlayerHealth > 0) return;
                try
                {
                    if (!__instance.LocalPlayer.Underwater) return;
                    __instance.PlayerHealth = 0;
                    if (!__instance.LocalPlayer.Dead) __instance.KillPlayer();
                }
                catch (Exception ex)
                {
                    _failed = true;
                    Log.Error("Drowning does not work until the next start", ex);
                }
            }
        }

        [HarmonyPatch(typeof(InGameHUD), "RefreshPlayer")]
        static class BreathPatch
        {
            static void Postfix(InGameHUD __instance) { __instance.PlayerOxygen = InGameHUD.MaxOxygen; }
        }

        /// <summary>The sky's color under water, only for eyes that are really in water.</summary>
        [HarmonyPatch(typeof(BlockTerrain), "GetUnderwaterSkyTint")]
        static class SkyPatch
        {
            static bool Prefix(BlockTerrain __instance, ref Vector3 color, ref float __result)
            {
                Lakes lakes = _me == null ? null : _me._lakes;
                if (lakes != null && lakes.Wet(__instance.EyePos)) return true;
                color = Vector3.Zero;
                __result = 0;
                return false;
            }
        }

        /// <summary>In a world with water the game draws held and dropped blocks with an unfinished effect.</summary>
        [HarmonyPatch(typeof(BlockEntity), "Draw")]
        static class BlockPatch
        {
            static void Prefix(out bool __state)
            {
                __state = BlockTerrain.Instance != null && BlockTerrain.Instance.IsWaterWorld;
                if (__state) BlockTerrain.Instance.IsWaterWorld = false;
            }

            static void Finalizer(bool __state) { if (__state) BlockTerrain.Instance.IsWaterWorld = true; }
        }
    }
}

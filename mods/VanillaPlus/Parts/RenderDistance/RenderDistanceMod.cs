using System;
using System.Collections.Generic;
using System.Reflection;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.GraphicsProfileSupport;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Drawing.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace RenderDistance
{
    /// <summary>Shows land far beyond the loaded blocks, and has a screen for the graphics settings of all mods.</summary>
    public class RenderDistanceMod : Mod
    {
        // The game casts every tag to its own enum and ignores values it does not know. Mods of the loader is 1000.
        const MainMenuItems MainTag = (MainMenuItems)1010;
        const InGameMenuItems GameTag = (InGameMenuItems)1010;

        Settings _settings;
        Options _options;
        FarLand _land;
        FarRenderer _renderer;
        bool _menuDone, _inWorld, _sync = true, _syncBroken, _depthBroken;
        object _depthEffect;

        public override void Load()
        {
            _settings = Settings.Load(Info.Folder);
            FarRenderer.PatchPlants(Harmony);
            FarRenderer.PatchWater(Harmony);
        }

        public override void OnWorldEnter() { Guard(Enter); }

        public override void OnWorldExit()
        {
            _inWorld = false;
            Guard(Stop);
        }

        public override void Update(GameTime time) { Guard(delegate { Step(time); }); }

        /// <summary>After an error the loader takes this mod's patches away. The thread has to end before that.</summary>
        void Guard(Action action)
        {
            try { action(); }
            catch (Exception)
            {
                FarLand land = _land;
                try { Stop(); } catch (Exception) { }
                if (land != null) land.Join();
                FarRenderer.ResetFog();
                throw;
            }
        }

        void Enter()
        {
            Stop();
            _inWorld = true;
            try { AddToGameMenu(Game.GameScreen); }
            catch (Exception ex) { Log.Error("Could not add Graphics to the menu in the world. It is still in the main menu", ex); }
            if (!GraphicsProfileManager.Instance.IsHiDef)
            {
                LogInfo("This graphics card runs the game in its low-detail mode, so there is no far land.");
                return;
            }
            try
            {
                BlockTerrain terrain = BlockTerrain.Instance;
                _land = new FarLand(terrain, Colors(terrain));
                _renderer = new FarRenderer(Game.GraphicsDevice, terrain, _land, _settings);
                _renderer.Failed = Fail;
                Game.GameScreen.mainScene.Children.Add(_renderer);
                _land.Start();
            }
            catch (Exception ex) { Fail(ex); }
        }

        static Color[] Colors(BlockTerrain terrain)
        {
            Color[] colors = FarMesh.Average(terrain._mipMapDiffuse);
            for (int i = 0; i < (int)BlockTypeEnum.NumberOfBlocks; i++)
            {
                BlockType type = BlockType.GetType((BlockTypeEnum)i);
                int picture = type == null || type.SelfIllumination < 8 ? -1 : type[BlockFace.POSY];
                if (picture >= 0) colors[picture & 63].A = 128;         // shines by itself
            }
            return colors;
        }

        /// <summary>A failure costs the far land of this world only.</summary>
        void Fail(Exception ex)
        {
            Log.Error("There is no far land until the next world", ex);
            if (_land != null) _land.Stop();
            _land = null;
            if (_renderer != null) _renderer.Visible = false;       // the scene may be drawing it now
            FarRenderer.ResetFog();
        }

        void Stop()
        {
            if (_land != null) _land.Stop();
            _land = null;
            if (_renderer == null) return;
            _renderer.RemoveFromParent();
            _renderer.Dispose();
            _renderer = null;
        }

        void Step(GameTime time)
        {
            float seconds = MathHelper.Clamp((float)time.ElapsedGameTime.TotalSeconds, 0, 0.1f);
            if (!_menuDone)
            {
                _menuDone = true;
                try { AddToMainMenu(); }
                catch (Exception ex) { Log.Error("Could not add Graphics to the main menu", ex); }
            }
            if (_options != null) _options.Update(seconds);
            SetSync();
            SetDepth();
            if (_inWorld && Game.LocalPlayer != null)
            {
                Angle view = Angle.FromDegrees(_settings.View);
                Player p = Game.LocalPlayer;
                if (p.DefaultFOV != view)
                {
                    p.DefaultFOV = view;
                    // While a gun is reloading, the game leaves the camera alone, so it is set here. Aiming has a view of its own.
                    if (p.FPSMode && (p.currentAnimState == Player.AnimationState.Unshouldered || p.currentAnimState == Player.AnimationState.Reloading)) p.FPSCamera.FieldOfView = view;
                }
            }
            if (_land == null || _renderer == null) return;
            if (_land.Failure != null) { Fail(_land.Failure); return; }
            try { _renderer.Update(Game.GraphicsDevice, seconds); }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>The game starts with vertical sync on, and never changes it by itself.</summary>
        void SetSync()
        {
            if (_syncBroken || _settings.VSync == _sync) return;
            try
            {
                GraphicsDeviceManager graphics = (GraphicsDeviceManager)AccessTools.Field(typeof(DNAGame), "Graphics").GetValue(Game);
                graphics.SynchronizeWithVerticalRetrace = _settings.VSync;
                graphics.ApplyChanges();
                _sync = _settings.VSync;
            }
            catch (Exception ex)
            {
                _syncBroken = true;
                Log.Error("V-Sync cannot be changed", ex);
            }
        }

        /// <summary>Realistic Blocks draws with the game's own shader when it has none.</summary>
        void SetDepth()
        {
            if (_depthBroken || _settings.Depth && _depthEffect == null) return;
            try
            {
                Type blocks = AccessTools.TypeByName("RealisticBlocks.DeepBlocks");
                FieldInfo field = blocks == null ? null : AccessTools.Field(blocks, "_effect");
                if (field == null) { _depthBroken = true; return; }
                if (_settings.Depth)
                {
                    if (field.GetValue(null) == null) field.SetValue(null, _depthEffect);
                    _depthEffect = null;
                }
                else
                {
                    object now = field.GetValue(null);
                    if (now == null) return;
                    _depthEffect = now;
                    field.SetValue(null, null);
                }
            }
            catch (Exception ex)
            {
                _depthBroken = true;
                Log.Error("Block depth cannot be changed", ex);
            }
        }

        // ---- menus ----

        void AddToMainMenu()
        {
            MainMenu menu = AccessTools.Field(typeof(FrontEndScreen), "_mainMenu").GetValue(Game.FrontEnd) as MainMenu;
            if (menu == null) throw new MissingFieldException("This game version builds its main menu differently.");
            Insert(menu.MenuItems, MainMenuItems.Options, MainTag);
            menu.MenuItemSelected += delegate(object sender, SelectedMenuItemArgs e)
            {
                if (MainTag.Equals(e.MenuItem.Tag)) Open(Game.FrontEnd._uiGroup);
            };
        }

        void AddToGameMenu(GameScreen screen)
        {
            InGameMenu menu = AccessTools.Field(typeof(GameScreen), "_inGameMenu").GetValue(screen) as InGameMenu;
            if (menu == null) throw new MissingFieldException("This game version builds its menu differently.");
            if (!Insert(menu.MenuItems, InGameMenuItems.Options, GameTag)) return;
            menu.MenuItemSelected += delegate(object sender, SelectedMenuItemArgs e)
            {
                if (GameTag.Equals(e.MenuItem.Tag)) Open(screen._uiGroup);
            };
        }

        static bool Insert(List<MenuItemElement> items, object before, object tag)
        {
            if (items.Exists(delegate(MenuItemElement i) { return tag.Equals(i.Tag); })) return false;
            int at = items.FindIndex(delegate(MenuItemElement i) { return before.Equals(i.Tag); });
            items.Insert(at < 0 ? items.Count : at, new MenuItemElement("Graphics", tag));
            return true;
        }

        void Open(ScreenGroup group)
        {
            try
            {
                if (_options != null) _options.Close();
                _options = new Options(this, _settings);
                group.PushScreen(new SettingsScreen(Game, _options));
            }
            catch (Exception ex) { Log.Error("The Graphics screen could not open", ex); }
        }
    }
}

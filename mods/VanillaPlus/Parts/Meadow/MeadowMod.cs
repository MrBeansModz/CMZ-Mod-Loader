using System;
using System.Diagnostics;
using System.Threading;
using CMZLoader;
using DNA.CastleMinerZ.GraphicsProfileSupport;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Meadow
{
    /// <summary>Connects the plants to the game. They are only drawn: no block is changed and nothing is saved.</summary>
    public class MeadowMod : Mod
    {
        readonly Stopwatch _clock = Stopwatch.StartNew();
        Settings _settings;
        volatile Color[][] _painted;            // from the painting thread, until it is on the graphics card
        volatile Exception _paintFailure;
        Texture2D _sheet;                       // kept from world to world
        GameScreen _screen;                     // null outside of a world, and after a failure
        Gardener _gardener;
        MeadowRenderer _renderer;
        double _started;
        bool _told;

        public override void Load()
        {
            _settings = Settings.Load(Info.Folder);
            if (!GraphicsProfileManager.Instance.IsHiDef)
            {
                LogInfo("This graphics card runs the game in its low-detail mode, so there are no plants.");
                return;
            }
            Thread painter = new Thread(Paint);
            painter.Name = "Meadow pictures";
            painter.IsBackground = true;
            painter.Priority = ThreadPriority.BelowNormal;
            painter.Start();
        }

        void Paint()
        {
            try
            {
                Stopwatch time = Stopwatch.StartNew();
                Color[][] sheet = PlantArt.Paint();
                if (sheet == null || sheet.Length == 0) throw new InvalidOperationException("There are no pictures.");
                _painted = sheet;
                Log.Info("[Meadow] painted the plants in " + time.ElapsedMilliseconds + " ms");
            }
            catch (Exception ex) { _paintFailure = ex; }
        }

        public override void OnWorldEnter()
        {
            Stop();
            if (!GraphicsProfileManager.Instance.IsHiDef) return;
            _screen = Game.GameScreen;
            Begin();
        }

        public override void OnWorldExit() { Stop(); }

        /// <summary>Does nothing until the pictures are there and no other thread is using the graphics card. That can be a moment
        /// after the world was entered. Update tries again.</summary>
        void Begin()
        {
            if (_screen == null || _renderer != null || !Card.TryLock()) return;
            try
            {
                if (_paintFailure != null) throw new InvalidOperationException("The plants could not be painted.", _paintFailure);
                if (_sheet == null || _sheet.IsDisposed)
                {
                    if (_painted == null) return;
                    _sheet = MakeSheet(Game.GraphicsDevice, _painted);
                    _painted = null;                    // 11 MB
                }
                Neighbors neighbors = new Neighbors();
                _gardener = new Gardener(Game.GraphicsDevice, _settings, new Planter(_settings), neighbors);
                _renderer = new MeadowRenderer(Game.GraphicsDevice, _gardener, _screen, _settings, _sheet);
                _renderer.Failed = Fail;
                _screen.mainScene.Children.Add(_renderer);
                _started = _clock.Elapsed.TotalSeconds;
                _told = false;
                LogInfo("plants up to " + _settings.Distance + " blocks away" + (neighbors.HasFarm ? ", keeps farmland free" : "") + (neighbors.HasWater ? ", knows the lakes" : ""));
            }
            catch (Exception ex) { Fail(ex); }
            finally { Card.Unlock(); }
        }

        static Texture2D MakeSheet(GraphicsDevice device, Color[][] levels)
        {
            Texture2D sheet = new Texture2D(device, PlantArt.Tile * PlantArt.Columns, PlantArt.Tile * PlantArt.Rows, true, SurfaceFormat.Color);
            if (levels.Length != sheet.LevelCount) throw new InvalidOperationException("The pictures have " + levels.Length + " sizes instead of " + sheet.LevelCount + ".");
            for (int i = 0; i < levels.Length; i++) sheet.SetData(i, null, levels[i], 0, levels[i].Length);
            return sheet;
        }

        public override void Update(GameTime time)
        {
            Card.Clean();
            if (_screen == null) return;
            if (_renderer == null) Begin();
            if (_renderer == null) return;
            try
            {
                double now = _clock.Elapsed.TotalSeconds;
                BlockTerrain terrain = BlockTerrain.Instance;
                _gardener.Update(terrain, terrain == null ? Vector3.Zero : terrain.EyePos, now);
                if (_told || !_gardener.Settled || _renderer.DrawnQuads == 0) return;
                _told = true;
                LogInfo("all plants stand after " + (now - _started).ToString("0.0") + " s; in view: " + _renderer.DrawnChunks + " chunks, " + _renderer.DrawnQuads + " pictures");
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>A failure costs the plants of this world only.</summary>
        void Fail(Exception ex)
        {
            Log.Error("Meadow has no plants until the next world", ex);
            if (_renderer != null) _renderer.Visible = false;   // it is taken out later, because the scene may be drawing it now
            if (_gardener != null) _gardener.Dispose();
            _gardener = null;
            _screen = null;
        }

        void Stop()
        {
            _screen = null;
            if (_gardener != null) _gardener.Dispose();
            _gardener = null;
            if (_renderer != null)
            {
                _renderer.RemoveFromParent();
                _renderer.Dispose();
                _renderer = null;
            }
            Card.Clean();
        }
    }
}

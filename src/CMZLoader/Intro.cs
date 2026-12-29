using System;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.UI;
using DNA.Drawing.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;

namespace CMZLoader
{
    /// <summary>
    /// Skips the studio screen the game holds for 14 seconds, and its music. The game still loads as
    /// before: a plain loading text shows until it is done. The main menu credits the studio instead.
    /// </summary>
    static class Intro
    {
        static bool _skipping;

        internal static void Install()
        {
            Harmony harmony = new Harmony("cmzloader.intro");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(LoadScreen), "OnUpdate"), new HarmonyMethod(typeof(Intro), "BeforeUpdate"));
                harmony.Patch(AccessTools.Method(typeof(LoadScreen), "OnDraw"), new HarmonyMethod(typeof(Intro), "BeforeDraw"));
                _skipping = true;
            }
            catch (Exception ex)
            {
                Log.Error("Could not skip the intro, so it plays as usual", ex);
                try { harmony.UnpatchAll(harmony.Id); }
                catch (Exception ex2) { Log.Error("Could not remove the intro patches", ex2); }
            }
        }

        /// <summary>Called every frame while the game loads. The loading thread starts the music at some point.</summary>
        internal static void KeepQuiet(CastleMinerZGame game)
        {
            if (!_skipping) return;
            Cue music = game.MusicCue;
            if (music != null && music.IsPlaying) music.Stop(AudioStopOptions.Immediate);
        }

        /// <summary>Called once, when loading is done. The menu keeps its own music.</summary>
        internal static void StartMenuMusic(CastleMinerZGame game)
        {
            if (_skipping) game.PlayMusic("Theme");
        }

        // The loading thread waits for Finished after its last step, so setting it early cuts only the wait.
        static bool BeforeUpdate(LoadScreen __instance)
        {
            __instance.Finished = true;
            return false;
        }

        static bool BeforeDraw(GraphicsDevice __0, SpriteBatch __1, GameTime __2)
        {
            __0.Clear(Color.Black);
            SpriteFont font = CastleMinerZGame.Instance.DebugFont;   // the only font that is loaded this early
            if (font == null) return false;
            const string text = "Loading";
            float scale = Screen.Adjuster.ScaleFactor.Y * 1.5f;
            Rectangle screen = Screen.Adjuster.ScreenRect;
            Vector2 size = font.MeasureString(text) * scale;
            string dots = new string('.', (int)(__2.TotalGameTime.TotalSeconds * 2) % 4);
            __1.Begin();
            __1.DrawString(font, text + dots, new Vector2((int)((screen.Width - size.X) / 2), (int)((screen.Height - size.Y) / 2)),
                Color.LightGray, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            __1.End();
            return false;
        }
    }
}

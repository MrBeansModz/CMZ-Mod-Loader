using System;
using System.Reflection;
using CMZLoader;
using DNA.CastleMinerZ.Terrain;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MoreBlocks
{
    /// <summary>
    /// Glow and Reflections works out its corner shading and fog from a picture of how far away the land is. That mod only
    /// knows the game's own faces, so without this it paints the shading of whatever is behind a slab onto the slab,
    /// and the slab looks see-through. This adds the slabs and stairs to that picture.
    /// </summary>
    static class AirDistance
    {
        const float Reach = 80;     // blocks; that mod does not look farther

        static BlockTerrain _terrain;       // only set while that picture is being drawn
        static Matrix _toScreen;
        static Vector3 _eye;
        static bool _failed;

        /// <summary>Call this when all mods are there. Does nothing without Glow and Reflections.</summary>
        public static void Join(Harmony harmony)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type air = a.GetType("GlowAndReflections.Air", false);
                if (air == null) continue;
                try
                {
                    MethodInfo distance = AccessTools.DeclaredMethod(air, "DrawDistance", new Type[] { typeof(GraphicsDevice), typeof(BlockTerrain), typeof(Matrix), typeof(Vector3) });
                    MethodInfo quad = AccessTools.DeclaredMethod(air, "DrawQuad", new Type[] { typeof(GraphicsDevice), typeof(int), typeof(int), typeof(string), typeof(Texture2D) });
                    if (distance == null || quad == null) throw new MissingMethodException("GlowAndReflections.Air has changed.");
                    harmony.Patch(quad, null, new HarmonyMethod(typeof(AirDistance), "Emptied"));
                    harmony.Patch(distance, new HarmonyMethod(typeof(AirDistance), "Begin"), null, null, new HarmonyMethod(typeof(AirDistance), "End"));
                    Log.Info("Slabs and stairs take part in the shading and fog of Glow and Reflections");
                }
                catch (Exception ex)
                {
                    Log.Error("Slabs and stairs may look see-through, because they could not be added to the shading and fog of Glow and Reflections", ex);
                }
            }
        }

        static void Begin(BlockTerrain __1, Matrix __2, Vector3 __3)
        {
            _terrain = __1;
            _toScreen = __2;
            _eye = __3;
        }

        /// <summary>First that mod empties the picture with its pass "Nothing". After that it sets all it needs for the land.</summary>
        static void Emptied(GraphicsDevice __0, string __3)
        {
            if (_terrain == null || _failed || __3 != "Nothing") return;
            try
            {
                ShapeRenderer.DrawDistance(__0, _terrain, _toScreen, _eye, Reach);
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error("Slabs and stairs no longer take part in the shading and fog of Glow and Reflections", ex);
            }
        }

        static void End() { _terrain = null; }
    }
}

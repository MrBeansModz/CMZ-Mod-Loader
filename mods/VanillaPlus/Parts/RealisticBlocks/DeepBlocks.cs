using System;
using System.IO;
using System.IO.Compression;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.Utils.Threading;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RealisticBlocks
{
    /// <summary>
    /// Draws the world's blocks with a shader that looks down into their relief (DeepBlocks.fx), in place of the game's own.
    /// The game sets and draws everything as before; only its effect is exchanged while it draws the blocks. Blocks in the hand
    /// and icons keep the game's effect.
    /// </summary>
    static class DeepBlocks
    {
        static Effect _effect;
        static Texture2D _heights;

        /// <param name="relief">One height for each spot of the game's block picture sheet, 255 = the face of the block.</param>
        public static void Start(GraphicsDevice device, BlockTerrain terrain, byte[] relief, int width)
        {
            if (device.GraphicsProfile != GraphicsProfile.HiDef) throw new NotSupportedException("The game runs in a low graphics profile.");
            Effect effect = new Effect(device, Unpack(DeepBlocksShader.Code));
            _heights = MakeHeights(device, relief, width);

            // What stays the same while the game runs.
            effect.Parameters["DiffuseAlphaTexture"].SetValue(terrain._diffuseAlpha);
            effect.Parameters["NormalSpecTexture"].SetValue(terrain._normalSpec);
            effect.Parameters["MetalLightTexture"].SetValue(terrain._metalLight);
            effect.Parameters["MipMapSpecularTexture"].SetValue(terrain._mipMapNormals);
            effect.Parameters["MipMapDiffuseTexture"].SetValue(terrain._mipMapDiffuse);
            effect.Parameters["HeightTexture"].SetValue(_heights);
            effect.Parameters["Relief"].SetValue(BlockArt.ReliefDepth);
            _effect = effect;
        }

        /// <summary>From now on the game draws with its own effect again.</summary>
        public static void Stop() { _effect = null; }

        static byte[] Unpack(string packed)
        {
            using (DeflateStream from = new DeflateStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress))
            using (MemoryStream to = new MemoryStream())
            {
                from.CopyTo(to);
                return to.ToArray();
            }
        }

        static Texture2D MakeHeights(GraphicsDevice device, byte[] px, int width)
        {
            Texture2D t = new Texture2D(device, width, width, true, SurfaceFormat.Alpha8);
            for (int level = 0; level < t.LevelCount; level++)
            {
                t.SetData(level, null, px, 0, px.Length);
                if (width == 1) break;
                int half = width / 2;
                byte[] smaller = new byte[half * half];
                for (int y = 0; y < half; y++)
                    for (int x = 0; x < half; x++)
                    {
                        int i = 2 * y * width + 2 * x;
                        smaller[y * half + x] = (byte)((px[i] + px[i + 1] + px[i + width] + px[i + width + 1] + 2) / 4);
                    }
                px = smaller;
                width = half;
            }
            return t;
        }

        [HarmonyPatch(typeof(BlockTerrain), "Draw")]
        static class DrawPatch
        {
            static void Prefix(BlockTerrain __instance, out Effect __state)
            {
                __state = null;
                // The game's reflection and simple drawing have techniques of their own, which DeepBlocks.fx does not.
                if (_effect == null || __instance.UseSimpleShader || CastleMinerZGame.Instance.DrawingReflection) return;
                __state = __instance._effect;
                __instance._effect = _effect;
            }

            static Exception Finalizer(BlockTerrain __instance, ref CountdownLatch ____updateTasksRemaining, Effect __state, Exception __exception)
            {
                if (__state == null) return __exception;
                __instance._effect = __state;
                if (__exception == null) return null;
                Stop();
                ____updateTasksRemaining.Decrement();       // Draw counts itself in and did not get to counting itself out
                Log.Error("Blocks are drawn without real depth from now on", __exception);
                return null;
            }
        }
    }
}

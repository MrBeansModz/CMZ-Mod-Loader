using DNA;
using DNA.CastleMinerZ.Terrain;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MoreBlocks
{
    /// <summary>
    /// The game treats a slab or stairs as solid stone, which holds no light of its own. Whatever is drawn inside such a block, or
    /// stands in it, takes the light of the brightest block beside it. Light does not come in through a side that is all solid.
    /// </summary>
    static class Light
    {
        public static bool Around(BlockTerrain terrain, IntVector3 local, out float sun, out float torch)
        {
            sun = torch = 0;
            if (!Marks.AnyShapes) return false;
            IntVector3 at = IntVector3.Add(local, terrain._worldMin);
            int shape = Marks.Shape(Marks.Get(at));
            if (shape == Marks.Full) return false;
            int solid = Shapes.SolidAt(at, shape);
            for (int i = 0; i < 6; i++)
            {
                if (Shapes.Closed(solid, i)) continue;
                IntVector3 next = IntVector3.Add(local, BlockTerrain._faceNeighbors[i]);
                if (!terrain.IsIndexValid(next)) continue;
                int block = terrain._blocks[terrain.MakeIndex(next)];
                if (Block.GetType(block).Opaque || Block.IsInList(block)) continue;
                sun = MathHelper.Max(sun, Block.GetSunLightLevel(block));
                torch = MathHelper.Max(torch, Block.GetTorchLightLevel(block));
            }
            return true;
        }

        [HarmonyPatch(typeof(BlockTerrain), "FillFaceLightTable")]
        static class FacePatch
        {
            static void Postfix(BlockTerrain __instance, IntVector3 local, BlockFace face, float[] sun, float[] torch, IntVector3[][] ____lightNeighbors)
            {
                if (!Marks.AnyShapes) return;
                IntVector3[] spots = ____lightNeighbors[(int)face];
                float s, t;
                if (sun[4] < 0 && Around(__instance, IntVector3.Add(local, spots[4]), out s, out t)) { sun[4] = s; torch[4] = t; }
                for (int i = 0; i < 9; i++)
                {
                    if (sun[i] >= 0 || !Around(__instance, IntVector3.Add(local, spots[i]), out s, out t)) continue;
                    // Light loses one step per block, so more than that comes from the far side of a slab.
                    sun[i] = sun[4] < 0 ? s : MathHelper.Min(s, sun[4] + 1);
                    torch[i] = sun[4] < 0 ? t : MathHelper.Min(t, torch[4] + 1);
                }
            }
        }

        [HarmonyPatch(typeof(BlockTerrain), "FillCubeLightTable")]
        static class CubePatch
        {
            static void Postfix(BlockTerrain __instance, IntVector3 center, float[] sun, float[] torch)
            {
                if (!Marks.AnyShapes) return;
                IntVector3 local = IntVector3.Subtract(center, __instance._worldMin);
                float s, t;
                // Only the block that the thing stands in. The game leaves the others out when they are solid.
                if (sun[13] < 0 && Around(__instance, local, out s, out t)) { sun[13] = s / 15; torch[13] = t / 15; }
            }
        }

        /// <summary>
        /// The game draws the chunks again that are up to one block away from a change of light. Beside slabs and stairs the light
        /// reaches one block farther.
        /// </summary>
        [HarmonyPatch(typeof(BlockTerrain), "FillLighting")]
        static class SpreadPatch
        {
            static void Postfix(BlockTerrain.LightingPool lightPool, BlockTerrain.LightingPool ____updateLightingPool)
            {
                if (!Marks.AnyShapes || lightPool != ____updateLightingPool) return;
                IntVector3 one = new IntVector3(1, 1, 1);
                lightPool._min = IntVector3.Subtract(lightPool._min, one);
                lightPool._max = IntVector3.Add(lightPool._max, one);
            }
        }

        [HarmonyPatch(typeof(BlockTerrain), "GetSimpleLightAtPoint")]
        static class PointPatch
        {
            static void Postfix(BlockTerrain __instance, Vector3 position, ref Vector2 __result)
            {
                float s, t;
                if (__result.X < 0 && Around(__instance, IntVector3.Subtract(IntVector3.FromVector3(position), __instance._worldMin), out s, out t)) __result = new Vector2(s, t) / 15;
            }
        }

        [HarmonyPatch(typeof(BlockTerrain), "GetSimpleSunlightAtPoint")]
        static class SunPatch
        {
            static void Postfix(BlockTerrain __instance, Vector3 position, ref float __result)
            {
                float s, t;
                if (__result < 0 && Around(__instance, IntVector3.Subtract(IntVector3.FromVector3(position), __instance._worldMin), out s, out t)) __result = s / 15;
            }
        }

        [HarmonyPatch(typeof(BlockTerrain), "GetSimpleTorchlightAtPoint")]
        static class TorchPatch
        {
            static void Postfix(BlockTerrain __instance, Vector3 position, ref float __result)
            {
                float s, t;
                if (__result < 0 && Around(__instance, IntVector3.Subtract(IntVector3.FromVector3(position), __instance._worldMin), out s, out t)) __result = t / 15;
            }
        }
    }
}

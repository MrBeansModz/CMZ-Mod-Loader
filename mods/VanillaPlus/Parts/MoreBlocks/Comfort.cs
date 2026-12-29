using System;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MoreBlocks
{
    /// <summary>Two places where the game takes every solid block for a whole one: the frame around the aimed block, and coming back into a world.</summary>
    static class Comfort
    {
        /// <summary>Puts the frame on the surface the player aims at, and the cracks around the half that is there.</summary>
        [HarmonyPatch(typeof(InGameHUD), "DoConstructionModeUpdate")]
        static class FramePatch
        {
            static bool _changed;

            static void Postfix(InGameHUD __instance)
            {
                GameScreen screen = CastleMinerZGame.Instance.GameScreen;
                if (screen == null || screen.SelectorEntity == null || screen.CrackBox == null) return;
                if (_changed) { screen.CrackBox.LocalScale = Vector3.One; _changed = false; }
                ConstructionProbeClass probe = __instance.ConstructionProbe;
                if (!Marks.AnyShapes || !screen.SelectorEntity.Visible || !probe.AbleToBuild) return;
                IntVector3 at = probe._worldIndex;
                int shape = Marks.Shape(Marks.Newest(at));
                if (shape == Marks.Full || !Marks.CanCarry(InGameHUD.GetBlock(at))) return;

                Vector3 corner = IntVector3.ToVector3(at);
                int solid = Shapes.SolidAt(at, shape), x0, y0, z0, x1, y1, z1;
                if (Shapes.TakeBox(solid, out x0, out y0, out z0, out x1, out y1, out z1) != solid)
                {
                    // Stairs: only move the frame to the step that the player aims at. The cracks fit as they are.
                    Vector3 normal = IntVector3.ToVector3(BlockTerrain._faceNeighbors[(int)probe._inFace]);
                    float inward = Vector3.Dot(probe.GetIntersection() - corner - new Vector3(0.5f), normal) - 0.5f;     // 0 on the outside, -0.5 in the middle
                    screen.SelectorEntity.LocalToParent = screen.SelectorEntity.LocalToParent * Matrix.CreateTranslation(normal * inward);
                    return;
                }
                // Slabs: squeeze both from the whole block to the half that is there.
                Vector3 low = new Vector3(x0, y0, z0) * 0.5f, size = new Vector3(x1 - x0, y1 - y0, z1 - z0) * 0.5f;
                screen.SelectorEntity.LocalToParent = screen.SelectorEntity.LocalToParent * Matrix.CreateTranslation(-corner) * Matrix.CreateScale(size) * Matrix.CreateTranslation(corner + low);
                screen.CrackBox.LocalPosition = corner + low + new Vector3(size.X * 0.5f, -0.002f, size.Z * 0.5f);
                screen.CrackBox.LocalScale = size;
                _changed = true;
            }
        }

        /// <summary>
        /// Loading a world and teleporting put the player on the next free spot above, counting slabs and stairs as whole blocks. In a
        /// low room that is the roof. A player who fits where they are stays there.
        /// </summary>
        [HarmonyPatch(typeof(CastleMinerZGame), "MakeAboveGround")]
        static class StayPatch
        {
            static bool Prefix(CastleMinerZGame __instance, bool spawnontop)
            {
                BlockTerrain terrain = BlockTerrain.Instance;
                if (spawnontop || !Marks.AnyShapes || terrain == null || __instance.LocalPlayer == null) return true;
                return !Fits(terrain, __instance.LocalPlayer.LocalPosition, __instance.LocalPlayer.PlayerAABB);
            }
        }

        /// <summary>Is there a slab or stairs at this body, room for it, and ground right below?</summary>
        public static bool Fits(BlockTerrain terrain, Vector3 feet, BoundingBox body)
        {
            const float Slack = 0.02f;
            Vector3 low = feet + body.Min + new Vector3(Slack), high = feet + body.Max - new Vector3(Slack);
            bool shapes = false;
            if (Touches(terrain, low, high, ref shapes)) return false;
            return Touches(terrain, low - new Vector3(0, 0.6f, 0), new Vector3(high.X, low.Y, high.Z), ref shapes) && shapes;
        }

        static bool Touches(BlockTerrain terrain, Vector3 low, Vector3 high, ref bool shapes)
        {
            bool touches = false;
            for (int x = (int)Math.Floor(low.X * 2); x <= (int)Math.Floor(high.X * 2); x++)
                for (int y = (int)Math.Floor(low.Y * 2); y <= (int)Math.Floor(high.Y * 2); y++)
                    for (int z = (int)Math.Floor(low.Z * 2); z <= (int)Math.Floor(high.Z * 2); z++)
                    {
                        IntVector3 at = new IntVector3(x >> 1, y >> 1, z >> 1), local = IntVector3.Subtract(at, terrain._worldMin);
                        if (!terrain.IsIndexValid(local)) return true;
                        int block = terrain._blocks[terrain.MakeIndex(local)];
                        if (!Block.GetType(block).BlockPlayer) continue;
                        int shape = Marks.CanCarry(Block.GetTypeIndex(block)) ? Marks.Shape(Marks.Get(at)) : Marks.Full;
                        if (shape != Marks.Full) shapes = true;
                        if (ShapeMesh.Has(Shapes.SolidAt(at, shape), x & 1, y & 1, z & 1)) touches = true;
                    }
            return touches;
        }
    }
}

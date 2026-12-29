using System;
using DNA;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.Utils.Trace;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MoreBlocks
{
    /// <summary>
    /// Slabs and stairs as eighths of a block: bit x + 2y + 4z is set where the block is solid. Corners of stairs are not saved, they
    /// follow from the stairs next to them. Collision, aiming and drawing all use this one description.
    /// </summary>
    static class Shapes
    {
        const int PlusX = 0xAA, MinusX = 0x55, Top = 0xCC, Bottom = 0x33, PlusZ = 0xF0, MinusZ = 0x0F;
        static readonly int[] Side = { PlusX, MinusZ, MinusX, PlusZ };      // in the order of BlockFace

        public static bool IsStairs(int shape) { return shape >= Marks.Stairs && shape < Marks.ShapeCount; }

        /// <summary>The solid eighths, without looking at the neighbours.</summary>
        public static int Solid(int shape)
        {
            if (shape == Marks.Full) return 0xFF;
            if (shape == Marks.SlabBottom) return Bottom;
            if (shape == Marks.SlabTop) return Top;
            if (shape < Marks.Stairs) return Side[shape - Marks.SlabUpright];
            return shape < Marks.StairsUpsideDown ? Bottom | Side[shape - Marks.Stairs] : Top | Side[shape - Marks.StairsUpsideDown];
        }

        /// <summary>Is this side of the block solid all over? The side is a BlockFace: +X -Z -X +Z +Y -Y.</summary>
        public static bool Closed(int solid, int side)
        {
            int all = side == 4 ? Top : side == 5 ? Bottom : Side[side];
            return (solid & all) == all;
        }

        static int ShapeAt(IntVector3 at, int side)
        {
            IntVector3 next = BlockTerrain._faceNeighbors[side];
            return Marks.Shape(Marks.Get(at.X + next.X, at.Y + next.Y, at.Z + next.Z));
        }

        static bool SameKind(int shape, int other) { return IsStairs(other) && (shape < Marks.StairsUpsideDown) == (other < Marks.StairsUpsideDown); }

        static int Facing(int shape) { return (shape - Marks.Stairs) & 3; }

        /// <summary>The solid eighths of the block at this place in the world.</summary>
        public static int SolidAt(IntVector3 at, int shape)
        {
            if (!IsStairs(shape)) return Solid(shape);
            int side = Facing(shape), half = shape < Marks.StairsUpsideDown ? Bottom : Top;
            // Stairs that turn the corner behind these ones leave a quarter, those in front fill one more. Stairs that simply go on
            // sideways keep their line.
            int behind = ShapeAt(at, side);
            if (SameKind(shape, behind) && ((Facing(behind) ^ side) & 1) != 0 && ShapeAt(at, (Facing(behind) + 2) & 3) != shape)
                return half | Side[side] & Side[Facing(behind)];
            int front = ShapeAt(at, (side + 2) & 3);
            if (SameKind(shape, front) && ((Facing(front) ^ side) & 1) != 0 && ShapeAt(at, Facing(front)) != shape)
                return half | Side[side] | Side[Facing(front)];
            return half | Side[side];
        }

        [ThreadStatic] static Plane[] _planes;

        /// <summary>
        /// The game tests a path against whole blocks. A shaped block becomes up to three boxes, tested one after the other. This covers
        /// walking, zombies, shots, dropped items, aiming and shadows.
        /// </summary>
        [HarmonyPatch(typeof(TraceProbe), "TestShape", new Type[] { typeof(Plane[]), typeof(IntVector3), typeof(BlockTypeEnum) })]
        static class HitPatch
        {
            static bool Prefix(TraceProbe __instance, Plane[] planes, IntVector3 worldIndex, BlockTypeEnum blockType, ref BlockTypeEnum ____currentTestingBlockType, ref bool __result)
            {
                if (!Marks.AnyShapes || !Marks.CanCarry(blockType)) return true;
                int shape = Marks.Shape(Marks.Get(worldIndex));
                if (shape == Marks.Full) return true;
                ____currentTestingBlockType = blockType;
                if (_planes == null) _planes = new Plane[6];
                int solid = SolidAt(worldIndex, shape);
                while (solid != 0)
                {
                    int x0, y0, z0, x1, y1, z1;
                    solid &= ~TakeBox(solid, out x0, out y0, out z0, out x1, out y1, out z1);
                    // The planes stand on the block's faces and point outward.
                    for (int i = 0; i < 6; i++) _planes[i] = planes[i];
                    _planes[0].D += 1 - x1 * 0.5f;
                    _planes[1].D += z0 * 0.5f;
                    _planes[2].D += x0 * 0.5f;
                    _planes[3].D += 1 - z1 * 0.5f;
                    _planes[4].D += 1 - y1 * 0.5f;
                    _planes[5].D += y0 * 0.5f;
                    __instance.TestShape(_planes, worldIndex);
                }
                // A path that passes through the empty part goes on to the next block.
                __result = __instance.TraceCompletePath || !__instance._collides;
                return false;
            }
        }

        /// <summary>Finds a big box inside the solid eighths and returns the eighths it covers. Corners are in halves of a block.</summary>
        public static int TakeBox(int solid, out int x0, out int y0, out int z0, out int x1, out int y1, out int z1)
        {
            int best = 0, most = 0;
            x0 = y0 = z0 = x1 = y1 = z1 = 0;
            for (int n = 0; n < 27; n++)
            {
                // Each direction: 0 = both halves, 1 = the low one, 2 = the high one.
                int x = n % 3, z = n / 3 % 3, y = n / 9;
                int box = (x == 0 ? 0xFF : x == 1 ? MinusX : PlusX) & (y == 0 ? 0xFF : y == 1 ? Bottom : Top) & (z == 0 ? 0xFF : z == 1 ? MinusZ : PlusZ);
                if ((box & solid) != box) continue;
                int size = (x == 0 ? 2 : 1) * (y == 0 ? 2 : 1) * (z == 0 ? 2 : 1);
                if (size <= most) continue;
                most = size;
                best = box;
                x0 = x == 2 ? 1 : 0; x1 = x == 1 ? 1 : 2;
                y0 = y == 2 ? 1 : 0; y1 = y == 1 ? 1 : 2;
                z0 = z == 2 ? 1 : 0; z1 = z == 1 ? 1 : 2;
            }
            return best;
        }
    }
}

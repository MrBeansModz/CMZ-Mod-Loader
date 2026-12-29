using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ.Terrain;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MoreBlocks
{
    /// <summary>One corner of a face. The game's own corners can only stand on whole blocks.</summary>
    struct ShapeVertex : IVertexType
    {
        public Vector3 Position;
        public uint Picture;        // across and down in halves of a block, picture number, face
        public uint Shade;          // corner shading: picture number, sun, lamp, across + 3 x down in halves

        public static readonly VertexDeclaration Declaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(12, VertexElementFormat.Byte4, VertexElementUsage.TextureCoordinate, 1),
            new VertexElement(16, VertexElementFormat.Byte4, VertexElementUsage.TextureCoordinate, 2));

        VertexDeclaration IVertexType.VertexDeclaration { get { return Declaration; } }
    }

    /// <summary>Builds the faces of slabs and stairs while the game builds a chunk, on its worker threads.</summary>
    static class ShapeMesh
    {
        /// <summary>The faces of one chunk. They go to the graphics card when they are first drawn.</summary>
        public sealed class Faces
        {
            public ShapeVertex[] Fresh;
            public VertexBuffer Buffer;
            public int Count;
        }

        static readonly ConditionalWeakTable<RenderChunk, Faces> ByChunk = new ConditionalWeakTable<RenderChunk, Faces>();
        static readonly IntVector3[][] LightSpots = (IntVector3[][])AccessTools.Field(typeof(BlockTerrain), "_lightNeighbors").GetValue(null);
        static readonly BlockType[] LookTypes = new BlockType[Marks.LookCount];

        [ThreadStatic] static List<ShapeVertex> _list;

        /// <summary>Until this is called nothing is drawn differently.</summary>
        public static void Start()
        {
            MethodInfo copy = AccessTools.Method(typeof(object), "MemberwiseClone");
            for (int look = 1; look < Marks.LookCount; look++)
            {
                BlockType type = (BlockType)copy.Invoke(BlockType.GetType(Marks.BaseOf(look)), null);
                int slot = Sheet.SlotOf(look);
                type.TileIndices = new int[] { slot, slot, slot, slot, slot, slot };
                LookTypes[look] = type;
            }
        }

        public static Faces Of(RenderChunk chunk)
        {
            Faces faces;
            return ByChunk.TryGetValue(chunk, out faces) ? faces : null;
        }

        [HarmonyPatch(typeof(RenderChunk), "BuildFaces")]
        static class BuildPatch
        {
            static void Prefix(RenderChunk __instance)
            {
                if (_list != null) _list.Clear();
            }

            static void Postfix(RenderChunk __instance)
            {
                // The game reuses its chunk objects, so an old one may still hold the faces of another place.
                bool any = _list != null && _list.Count > 0;
                Faces old = Of(__instance);
                if (old != null) { ByChunk.Remove(__instance); ShapeRenderer.Discard(old); }
                ShapeVertex[] corners = any ? _list.ToArray() : null;
                if (_list != null && _list.Capacity > 100000) _list = null;      // a huge building; do not hold on to that much
                if (any) ByChunk.Add(__instance, new Faces { Fresh = corners, Count = corners.Length });
            }
        }

        [HarmonyPatch(typeof(RenderChunk), "AddBlock")]
        static class AddPatch
        {
            static bool Prefix(RenderChunk __instance, IntVector3 iv, BlockBuildData bd)
            {
                if (!Marks.AnyShapes) return true;
                int mark = Marks.Get(iv), shape = Marks.Shape(mark);
                if (shape == Marks.Full) return true;
                BlockTerrain terrain = BlockTerrain.Instance;
                BlockTypeEnum type = Block.GetTypeIndex(terrain.GetSafeBlockAtABS(iv));
                if (!Marks.CanCarry(type)) return true;
                bd._min.SetToMin(iv);
                bd._max.SetToMax(iv);
                if (_list == null) _list = new List<ShapeVertex>();
                AddShape(_list, terrain, iv, IntVector3.Subtract(iv, __instance._worldMin), Sheet.TileOf(type, Marks.Look(mark)), Shapes.SolidAt(iv, shape), bd, __instance);
                return false;
            }
        }

        [HarmonyPatch(typeof(RenderChunk), "MakeFace")]
        static class LookPatch
        {
            static void Prefix(IntVector3 iv, ref BlockType t)
            {
                if (!Marks.Any || !Marks.CanCarry(t._type)) return;
                int look = Marks.Look(Marks.Get(iv));
                if (look != 0 && LookTypes[look] != null) t = LookTypes[look];
            }
        }

        /// <summary>Is this eighth of the world solid? The place is in halves of a block, counted from a block's low corner.</summary>
        static bool Filled(BlockTerrain terrain, IntVector3 block, int solid, int x, int y, int z)
        {
            int bx = x >> 1, by = y >> 1, bz = z >> 1, bit = 1 << ((x & 1) + 2 * (y & 1) + 4 * (z & 1));
            if (bx == 0 && by == 0 && bz == 0) return (solid & bit) != 0;
            IntVector3 at = new IntVector3(block.X + bx, block.Y + by, block.Z + bz), local = IntVector3.Subtract(at, terrain._worldMin);
            if (!terrain.IsIndexValid(local)) return false;
            int data = terrain._blocks[terrain.MakeIndex(local)];
            int shape = Marks.Shape(Marks.Get(at));
            if (shape != Marks.Full && Marks.CanCarry(Block.GetTypeIndex(data))) return (Shapes.SolidAt(at, shape) & bit) != 0;
            return !Block.HasAlpha(data);
        }

        static uint Pack(int a, int b, int c, int d) { return (uint)(a | b << 8 | c << 16 | d << 24); }

        static void AddShape(List<ShapeVertex> list, BlockTerrain terrain, IntVector3 block, IntVector3 inChunk, int tile, int solid, BlockBuildData data, RenderChunk chunk)
        {
            IntVector3 local = IntVector3.Subtract(block, terrain._worldMin);
            for (int f = 0; f < 6; f++)
            {
                BlockFace face = (BlockFace)f;
                IntVector3 o = BlockVertex._faceVertices[f * 4], u = IntVector3.Subtract(BlockVertex._faceVertices[f * 4 + 1], o),
                    v = IntVector3.Subtract(BlockVertex._faceVertices[f * 4 + 2], o), n = BlockTerrain._faceNeighbors[f];
                bool lit = false;
                int corners = 0;        // the game's corner shading for a whole face
                for (int layer = 0; layer < 2; layer++)     // 0 = on the outside of the block, 1 = in its middle
                {
                    int shown = 0;
                    for (int q = 0; q < 4; q++)
                    {
                        IntVector3 half = Half(o, u, v, n, q & 1, q >> 1, layer);
                        if (Filled(terrain, block, solid, half.X, half.Y, half.Z) && !Filled(terrain, block, solid, half.X + n.X, half.Y + n.Y, half.Z + n.Z)) shown |= 1 << q;
                    }
                    if (shown == 0) continue;
                    if (!lit)
                    {
                        lit = true;
                        terrain.FillFaceLightTable(local, face, ref data._sun, ref data._torch);
                        for (int i = 0; i < 9; i++)
                            if (data._sun[i] < 0) corners |= i < 4 ? 1 << i : i > 4 ? 1 << i - 1 : 0;
                        // A face in the middle of the block can be seen even if something solid stands right in front of the block.
                        if (data._sun[4] < 0)
                        {
                            float sunInside, torchInside;
                            Light.Around(terrain, local, out sunInside, out torchInside);
                            data._sun[4] = sunInside;
                            data._torch[4] = torchInside;
                        }
                        chunk.FillFaceColors(ref data._vxsun, ref data._vxtorch, ref data._sun, ref data._torch);
                    }
                    if (layer == 0 && shown == 15) AddQuad(list, inChunk, o, u, v, n, 0, 0, 2, layer, tile, f, corners, 0, 0, 2, data);
                    else
                        for (int q = 0; q < 4; q++)
                        {
                            if ((shown & 1 << q) == 0) continue;
                            int a = q & 1, b = q >> 1;
                            if (layer == 0) { AddQuad(list, inChunk, o, u, v, n, a, b, 1, 0, tile, f, corners, a, b, 1, data); continue; }
                            // Inside the block, the step above throws the shading: ask the eighths around this one.
                            IntVector3 half = Half(o, u, v, n, a, b, layer);
                            int around = 0;
                            for (int i = 0; i < 9; i++)
                            {
                                if (i == 4) continue;
                                IntVector3 spot = LightSpots[f][i];     // one step out of the face, and to the sides
                                if (Filled(terrain, block, solid, half.X + spot.X, half.Y + spot.Y, half.Z + spot.Z)) around |= 1 << (i < 4 ? i : i - 1);
                            }
                            AddQuad(list, inChunk, o, u, v, n, a, b, 1, 1, tile, f, around, 0, 0, 2, data);
                        }
                }
            }
        }

        /// <summary>Which eighth of the block lies behind a quarter of a face.</summary>
        static IntVector3 Half(IntVector3 o, IntVector3 u, IntVector3 v, IntVector3 n, int a, int b, int layer)
        {
            return new IntVector3(HalfOf(o.X, u.X, v.X, n.X, a, b, layer), HalfOf(o.Y, u.Y, v.Y, n.Y, a, b, layer), HalfOf(o.Z, u.Z, v.Z, n.Z, a, b, layer));
        }

        static int HalfOf(int o, int u, int v, int n, int a, int b, int layer)
        {
            if (n != 0) return n > 0 ? 1 - layer : layer;
            int step = u != 0 ? a : b;
            return o == 0 ? step : 1 - step;
        }

        static void AddQuad(List<ShapeVertex> list, IntVector3 at, IntVector3 o, IntVector3 u, IntVector3 v, IntVector3 n, int a, int b, int size, int layer,
            int tile, int face, int corners, int shadeA, int shadeB, int shadeSize, BlockBuildData data)
        {
            for (int c = 0; c < 4; c++)
            {
                int s = a + (c & 1) * size, t = b + (c >> 1) * size;      // 0 to 2 across and down the whole face
                ShapeVertex x = new ShapeVertex();
                x.Position = new Vector3(at.X + o.X + u.X * s * 0.5f + v.X * t * 0.5f - n.X * layer * 0.5f,
                    at.Y + o.Y + u.Y * s * 0.5f + v.Y * t * 0.5f - n.Y * layer * 0.5f, at.Z + o.Z + u.Z * s * 0.5f + v.Z * t * 0.5f - n.Z * layer * 0.5f);
                x.Picture = Pack(s, t, tile, face);
                x.Shade = Pack(corners, Mix(data._vxsun, s, t), Mix(data._vxtorch, s, t), shadeA + (c & 1) * shadeSize + 3 * (shadeB + (c >> 1) * shadeSize));
                list.Add(x);
            }
        }

        static int Mix(int[] corner, int s, int t) { return (corner[0] * (2 - s) * (2 - t) + corner[1] * s * (2 - t) + corner[2] * (2 - s) * t + corner[3] * s * t) / 4; }

        /// <summary>A single block in full light, for the hand, for dropped items and for tests. Its middle is at the origin.</summary>
        public static ShapeVertex[] Single(int solid, int[] tiles)
        {
            List<ShapeVertex> list = new List<ShapeVertex>();
            for (int f = 0; f < 6; f++)
            {
                IntVector3 o = BlockVertex._faceVertices[f * 4], u = IntVector3.Subtract(BlockVertex._faceVertices[f * 4 + 1], o),
                    v = IntVector3.Subtract(BlockVertex._faceVertices[f * 4 + 2], o), n = BlockTerrain._faceNeighbors[f];
                for (int layer = 0; layer < 2; layer++)
                    for (int q = 0; q < 4; q++)
                    {
                        IntVector3 half = Half(o, u, v, n, q & 1, q >> 1, layer);
                        if (!Has(solid, half.X, half.Y, half.Z) || Has(solid, half.X + n.X, half.Y + n.Y, half.Z + n.Z)) continue;
                        for (int c = 0; c < 4; c++)
                        {
                            int s = (q & 1) + (c & 1), t = (q >> 1) + (c >> 1);
                            ShapeVertex x = new ShapeVertex();
                            x.Position = new Vector3(o.X + u.X * s * 0.5f + v.X * t * 0.5f - n.X * layer * 0.5f - 0.5f,
                                o.Y + u.Y * s * 0.5f + v.Y * t * 0.5f - n.Y * layer * 0.5f - 0.5f, o.Z + u.Z * s * 0.5f + v.Z * t * 0.5f - n.Z * layer * 0.5f - 0.5f);
                            x.Picture = Pack(s, t, tiles[f], f);
                            x.Shade = Pack(0, 255, 255, 0);
                            list.Add(x);
                        }
                    }
            }
            return list.ToArray();
        }

        public static bool Has(int solid, int x, int y, int z)
        {
            return x >= 0 && y >= 0 && z >= 0 && x < 2 && y < 2 && z < 2 && (solid >> (x + 2 * y + 4 * z) & 1) != 0;
        }
    }
}

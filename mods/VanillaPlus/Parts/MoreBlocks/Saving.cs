using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ.Terrain;
using HarmonyLib;

namespace MoreBlocks
{
    /// <summary>
    /// Carries marks along with the blocks: from the save into the land, and from a placed block into the land and the save.
    /// Block.SetType and Block.GetTypeIndex are too small to patch safely (the runtime copies them into their callers), so this
    /// works around the bigger methods.
    /// </summary>
    static class Saving
    {
        const int HasAlpha = 2048;      // "neighbours must draw the faces behind this block"

        struct Request { public BlockTypeEnum Type; public int Mark; }

        /// <summary>Blocks this player is placing, until the game's message about them comes back.</summary>
        static readonly ConcurrentDictionary<IntVector3, Request> Requests = new ConcurrentDictionary<IntVector3, Request>();

        public static void Place(IntVector3 at, BlockTypeEnum type, int mark) { Requests[at] = new Request { Type = type, Mark = mark }; }

        static int CellOf(BlockTerrain terrain, IntVector3 at)
        {
            IntVector3 local = IntVector3.Subtract(at, terrain._worldMin);
            return terrain.IsIndexValid(local) ? terrain.MakeIndex(local) : -1;
        }

        static void Apply(BlockTerrain terrain, IntVector3 at, int mark)
        {
            Marks.Set(at.X, at.Y, at.Z, mark);
            if (Marks.Shape(mark) == Marks.Full) return;
            int cell = CellOf(terrain, at);
            if (cell >= 0) terrain._blocks[cell] |= HasAlpha;
        }

        /// <summary>For land that another mod makes. The block's own type is written first.</summary>
        public static void FromBuilder(int x, int y, int z, int look, int shape)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            if (terrain == null || look < 0 || shape < 0 || look >= Marks.LookCount || shape >= Marks.ShapeCount) return;
            Apply(terrain, new IntVector3(x, y, z), Marks.Make(look, shape));
        }

        [HarmonyPatch(typeof(BlockTerrain), "DoThreadedComputeBlocks")]
        static class BuildPatch
        {
            static void Prefix(BlockTerrain __instance, object context)
            {
                BlockTerrain.BuildTaskData data = (BlockTerrain.BuildTaskData)context;
                if (data._skipProcessing || !Marks.Any) return;
                if (!__instance.IsIndexValid(IntVector3.Subtract(data._intVec0, __instance._worldMin))) return;     // a chunk already left behind
                Marks.Clear(data._intVec0.X >> 4, data._intVec0.Z >> 4);
            }
        }

        [HarmonyPatch(typeof(BlockTerrain), "ApplyDelta")]
        static class LoadPatch
        {
            static void Prefix(BlockTerrain __instance, BlockTerrain.BuildTaskData data, out int[] __state)
            {
                __state = __instance.IsIndexValid(IntVector3.Subtract(data._intVec0, __instance._worldMin)) ? __instance._chunks[data._intData0]._delta : null;
            }

            static void Postfix(BlockTerrain __instance, BlockTerrain.BuildTaskData data, int[] __state)
            {
                if (__state == null) return;
                for (int i = 0; i < __state.Length; i++)
                {
                    int mark = Marks.FromDelta(__state[i]);
                    if (mark == 0 && !Marks.Any) continue;
                    // A saved change also wipes a mark that the land itself has there.
                    Apply(__instance, IntVector3.Add(DeltaEntry.GetVector(__state[i]), data._intVec0), mark);
                }
            }
        }

        /// <summary>
        /// Gives a block another type that can carry a mark, for the moment until the land takes over the change. It stays solid and
        /// keeps its shape, so that nobody who stands on it falls.
        /// </summary>
        static void Disguise(BlockTerrain terrain, int cell)
        {
            int block = terrain._blocks[cell];
            if (!Marks.CanCarry(Block.GetTypeIndex(block))) return;
            terrain._blocks[cell] = Block.SetType(block, Block.GetTypeIndex(block) == BlockTypeEnum.Wood ? BlockTypeEnum.Rock : BlockTypeEnum.Wood) | block & HasAlpha;
        }

        [HarmonyPatch(typeof(BlockTerrain), "SetBlock")]
        static class ChangePatch
        {
            static void Prefix(BlockTerrain __instance, IntVector3 worldIndex, BlockTypeEnum type)
            {
                int mark = 0;
                Request request;
                if (Requests.TryRemove(worldIndex, out request) && request.Type == type) mark = request.Mark;
                int before = Marks.Newest(worldIndex);
                if (!Marks.Change(Marks.World, worldIndex, mark) || mark == before) return;
                // The game skips a change to the type that is already there. Two slabs that become one block are such a change,
                // so make the old block look different to it.
                int cell = __instance.IsReady ? CellOf(__instance, worldIndex) : -1;
                if (cell >= 0 && Block.GetTypeIndex(__instance._blocks[cell]) == type) Disguise(__instance, cell);
            }
        }

        /// <summary>The land takes over the waiting changes.</summary>
        static List<IntVector3> Waiting(BlockTerrain terrain, int index)
        {
            if (!Marks.Any && !Marks.AnyChanges) return null;
            List<IntVector3> spots = null;
            for (BlockTerrain.PendingMod mod = terrain._chunks[index]._mods.Front; mod != null; mod = (BlockTerrain.PendingMod)mod.NextNode)
            {
                if (spots == null) spots = new List<IntVector3>();
                spots.Add(mod._worldPosition);
            }
            return spots;
        }

        static void Finish(BlockTerrain terrain, List<IntVector3> spots)
        {
            if (spots == null) return;
            foreach (IntVector3 at in spots)
            {
                int mark, cell = CellOf(terrain, at);
                if (cell < 0) continue;
                if (!Marks.Changed(at, out mark)) mark = 0;     // changed before the land here had its marks
                Apply(terrain, at, Marks.CanCarry(Block.GetTypeIndex(terrain._blocks[cell])) ? mark : 0);
            }
        }

        [HarmonyPatch(typeof(BlockTerrain), "ApplyModList")]
        static class ApplyPatch
        {
            static void Prefix(BlockTerrain __instance, int index, out List<IntVector3> __state)
            {
                __state = Waiting(__instance, index);
                if (__state == null) return;
                // The disguise of SetBlock is lost if the land was being moved at that moment.
                for (BlockTerrain.PendingMod mod = __instance._chunks[index]._mods.Front; mod != null; mod = (BlockTerrain.PendingMod)mod.NextNode)
                {
                    int mark, cell = CellOf(__instance, mod._worldPosition);
                    if (cell < 0 || Block.GetTypeIndex(__instance._blocks[cell]) != mod._blockType) continue;
                    if (!Marks.Changed(mod._worldPosition, out mark)) mark = 0;
                    if (Marks.Get(mod._worldPosition) != mark) Disguise(__instance, cell);
                }
            }

            static void Postfix(BlockTerrain __instance, List<IntVector3> __state) { Finish(__instance, __state); }
        }

        [HarmonyPatch(typeof(BlockTerrain), "ApplyModListDuringCreate")]
        static class ApplyDuringCreatePatch
        {
            static void Prefix(BlockTerrain __instance, int index, out List<IntVector3> __state) { __state = Waiting(__instance, index); }
            static void Postfix(BlockTerrain __instance, List<IntVector3> __state) { Finish(__instance, __state); }
        }

        /// <summary>The save's own list of changes gets the mark too.</summary>
        [HarmonyPatch(typeof(CachedChunk), "Add")]
        static class SavePatch
        {
            static void Postfix(CachedChunk __instance, IntVector3 entry, BlockTypeEnum type)
            {
                int mark;
                if (!Marks.CanCarry(type) || !Marks.Changed(IntVector3.Add(entry, __instance._worldMin), out mark) || mark == 0) return;
                int plain = DeltaEntry.Create(entry, type);
                int[] delta = __instance._delta;
                for (int i = __instance._numEntries - 1; i >= 0; i--)
                {
                    if (!DeltaEntry.SameLocation(delta[i], plain)) continue;
                    delta[i] = Marks.ToDelta(plain, mark);
                    __instance._copy = null;
                    __instance.SameAsDisk = false;
                    return;
                }
            }
        }
    }
}

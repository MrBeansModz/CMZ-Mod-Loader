using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;

namespace MoreBlocks
{
    /// <summary>
    /// What a block looks like and which shape it has, on top of its normal type. The game keeps a normal block (rock, sand or wood)
    /// everywhere, so a world with these blocks also opens without the mod. These numbers are saved: never change them.
    /// </summary>
    public static class Marks
    {
        // Looks. 0 is the block's own look.
        public const int Andesite = 1, Granite = 2, Diorite = 3, Slate = 4, Limestone = 5, Basalt = 6, Sandstone = 7, Gravel = 8,
            Cobblestone = 9, MossyCobblestone = 10, StoneBricks = 11, MossyBricks = 12, CrackedBricks = 13, Bone = 14, LookCount = 15;

        // Shapes. The side follows the game's BlockFace: 0 = +X, 1 = -Z, 2 = -X, 3 = +Z.
        public const int Full = 0, SlabBottom = 1, SlabTop = 2, SlabUpright = 3 /* + side */, Stairs = 7 /* + side of the high half */,
            StairsUpsideDown = 11 /* + side of the full-height half */, ShapeCount = 15;

        public static int Make(int look, int shape) { return look | shape << 5; }
        public static int Look(int mark) { return mark & 31; }
        public static int Shape(int mark) { return mark >> 5; }

        public static BlockTypeEnum BaseOf(int look) { return look == Gravel ? BlockTypeEnum.Sand : BlockTypeEnum.Rock; }

        public static bool CanCarry(BlockTypeEnum type) { return type == BlockTypeEnum.Rock || type == BlockTypeEnum.Sand || type == BlockTypeEnum.Wood; }

        // ---- in the save ----
        // A changed block is saved as one number: type in bits 24-31, X in 16-19, Y in 8-14, Z in 0-3. The game never reads the
        // other nine, and leaves them alone while the block stays.

        public const int SpareBits = 0x00F080F0;

        public static int ToDelta(int delta, int mark) { return delta & ~SpareBits | (mark & 15) << 4 | (mark >> 4 & 1) << 15 | (mark >> 5 & 15) << 20; }

        /// <summary>0 for a mark this version does not know. Such a mark stays in the save untouched.</summary>
        public static int FromDelta(int delta)
        {
            if ((delta & SpareBits) == 0 || !CanCarry(DeltaEntry.GetBlockType(delta))) return 0;
            int mark = delta >> 4 & 15 | (delta >> 15 & 1) << 4 | (delta >> 20 & 15) << 5;
            return Known(mark) ? mark : 0;
        }

        static bool Known(int mark) { return Look(mark) < LookCount && Shape(mark) < ShapeCount; }

        // ---- loaded land ----
        // The game keeps 24 x 24 chunks around the player. Each has its own place in this table, whichever way the player walks.

        sealed class Chunk
        {
            public int X, Z;
            public readonly ushort[][] Parts = new ushort[8][];     // 16 blocks of height each, made when needed
        }

        const int Across = 24;
        static readonly Chunk[] Table = new Chunk[Across * Across];
        static volatile bool _any, _shapes;

        /// <summary>False until the first new block shows up, so that worlds without them cost nothing.</summary>
        public static bool Any { get { return _any; } }
        public static bool AnyShapes { get { return _shapes; } }

        static int Place(int cx, int cz) { return ((cx % Across) + Across) % Across + ((cz % Across) + Across) % Across * Across; }

        public static int Get(int x, int y, int z)
        {
            if (!_any) return 0;
            y += 64;
            if (y < 0 || y > 127) return 0;
            int cx = x >> 4, cz = z >> 4;
            Chunk c = Table[Place(cx, cz)];
            if (c == null || c.X != cx || c.Z != cz) return 0;
            ushort[] part = c.Parts[y >> 4];
            return part == null ? 0 : part[(y & 15) << 8 | (x & 15) << 4 | z & 15];
        }

        public static int Get(IntVector3 at) { return Get(at.X, at.Y, at.Z); }

        public static void Set(int x, int y, int z, int mark)
        {
            y += 64;
            if (y < 0 || y > 127 || !Known(mark)) return;
            int cx = x >> 4, cz = z >> 4, place = Place(cx, cz), at = (y & 15) << 8 | (x & 15) << 4 | z & 15;
            Chunk c = Table[place];
            bool here = c != null && c.X == cx && c.Z == cz;
            if (mark == 0 && (!here || c.Parts[y >> 4] == null)) return;
            lock (Table)
            {
                c = Table[place];
                if (c == null || c.X != cx || c.Z != cz) Table[place] = c = new Chunk { X = cx, Z = cz };
                ushort[] part = c.Parts[y >> 4];
                if (part == null)
                {
                    part = new ushort[4096];
                    Thread.MemoryBarrier();
                    c.Parts[y >> 4] = part;
                }
                part[at] = (ushort)mark;
            }
            if (mark == 0) return;
            _any = true;
            if (Shape(mark) != Full) _shapes = true;
        }

        /// <summary>Forgets a chunk, because the game is about to build it again.</summary>
        public static void Clear(int cx, int cz) { Table[Place(cx, cz)] = null; }

        // ---- changes by the player ----
        // The game carries a change through two queues, as a type only. This holds the newest mark of every changed spot, for both.

        sealed class ChangeList
        {
            public object World;
            public readonly ConcurrentDictionary<IntVector3, int> Marks = new ConcurrentDictionary<IntVector3, int>();
        }

        static volatile ChangeList _changes = new ChangeList();

        /// <summary>Notes which mark the block that the game is about to change will have. Returns false if there is nothing to note.</summary>
        public static bool Change(object world, IntVector3 at, int mark)
        {
            ChangeList list = _changes;
            if (!ReferenceEquals(list.World, world)) _changes = list = new ChangeList { World = world };     // nothing of another world may stay
            if (mark == 0 && Get(at) == 0 && !list.Marks.ContainsKey(at)) return false;
            list.Marks[at] = mark;
            return true;
        }

        public static bool AnyChanges { get { return !_changes.Marks.IsEmpty; } }

        public static bool Changed(IntVector3 at, out int mark) { return _changes.Marks.TryGetValue(at, out mark); }

        /// <summary>The mark of a block, including changes the game has not carried out yet.</summary>
        public static int Newest(IntVector3 at)
        {
            int mark;
            ChangeList list = _changes;
            return ReferenceEquals(list.World, World) && list.Marks.TryGetValue(at, out mark) ? mark : Get(at);
        }

        public static int Newest(int x, int y, int z) { return Newest(new IntVector3(x, y, z)); }

        public static object World { get { return CastleMinerZGame.Instance == null ? null : CastleMinerZGame.Instance.CurrentWorld; } }
    }
}

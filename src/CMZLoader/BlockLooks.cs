using System;

namespace CMZLoader
{
    /// <summary>
    /// Lets a mod that makes land use the blocks of the More Blocks mod without needing it. Without that mod, or while it is off,
    /// the calls do nothing and the plain block stays.
    /// </summary>
    public static class BlockLooks
    {
        /// <summary>Set by the mod that provides the blocks: x, y, z in the world, look, shape.</summary>
        public static Action<int, int, int, int, int> Handler;

        /// <summary>Set by the same mod: x, y, z in the world, gives look + 32 x shape.</summary>
        public static Func<int, int, int, int> Reader;

        /// <summary>
        /// Call it from WorldBuilder.BuildWorldChunk, on any thread, after writing the block itself: Sand for gravel, Rock for the
        /// other looks, Wood with look 0 for wooden stairs and slabs. The numbers are in Marks.cs of More Blocks and never change.
        /// </summary>
        public static void Set(int x, int y, int z, int look, int shape)
        {
            Action<int, int, int, int, int> handler = Handler;
            if (handler != null) handler(x, y, z, look, shape);
        }

        /// <summary>
        /// The look (0 = the block's own) and shape (0 = a full block) at a place in the world. Ask only about Rock, Sand and Wood;
        /// for any other type the answer means nothing. For mods that put things on blocks or tell built blocks from natural ones.
        /// </summary>
        public static void Get(int x, int y, int z, out int look, out int shape)
        {
            Func<int, int, int, int> reader = Reader;
            int mark = reader == null ? 0 : reader(x, y, z);
            look = mark & 31;
            shape = mark >> 5;
        }
    }
}

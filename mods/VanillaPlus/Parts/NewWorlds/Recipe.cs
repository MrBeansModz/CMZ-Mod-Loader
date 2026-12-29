using System;
using System.Collections.Concurrent;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;

namespace NewWorlds
{
    /// <summary>
    /// One way to build land. Every world keeps the recipe it was made with, because a save holds only the blocks that players
    /// changed. So no recipe may ever change once players have it: a better one gets a new number.
    /// </summary>
    abstract class Recipe
    {
        /// <summary>The numbers of the recipes, stored in the world as its terrain version. The game's own worlds have 1.</summary>
        public const int First = 7001, Deep = 7002, Mended = 7003, Sparse = 7004, Newest = Sparse;

        readonly ConcurrentDictionary<long, byte[]> _floors = new ConcurrentDictionary<long, byte[]>();

        public static bool Knows(int number) { return number == First || number >= Deep && number <= Newest; }

        public static Recipe Make(WorldInfo world)
        {
            return (int)world._terrainVersion == First ? (Recipe)new Land(world) : new DeepLand(world);
        }

        /// <summary>The top block layer of the lakes and seas. Layer 0 is the bottom of the world.</summary>
        public static int SeaOf(int number) { return number == First ? Land.Sea : DeepLand.Sea; }

        /// <summary>Fills one chunk. Runs on the game's building threads.</summary>
        public abstract void Build(BlockTerrain terrain, IntVector3 corner);

        /// <summary>
        /// The floor of the lakes and seas in one 16 x 16 chunk as block layers, x + z * 16, or null if the chunk was not built yet.
        /// </summary>
        public byte[] Floor(int chunkX, int chunkZ)
        {
            byte[] floor;
            return _floors.TryGetValue(Key(chunkX, chunkZ), out floor) ? floor : null;
        }

        protected void SetFloor(IntVector3 corner, byte[] floor) { _floors[Key(corner.X >> 4, corner.Z >> 4)] = floor; }

        static long Key(int x, int z) { return ((long)x << 32) | (uint)z; }
    }
}

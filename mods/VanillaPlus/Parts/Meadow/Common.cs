using System;
using System.Collections.Generic;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace Meadow
{
    /// <summary>Every picture on the sheet, in the order in which they lie there: 8 in a row, 4 rows.</summary>
    enum Plant : byte
    {
        Tall0, Tall1, Tall2, Short0, Short1, Short2, Poppy, Daisy,
        Cornflower, Buttercup, Pink, Lavender, Fern, Vine0, Vine1, VineEnd0,
        VineEnd1, FlowerVine, FlowerVineEnd, RedMushroom, BrownMushroom, GlowMushroom, DeadBush, Reed,
        LilyPad, Clover, FallenLeaves, Pebbles, FrostGrass, FrostFern, Roots, DryGrass,
        Count
    }

    /// <summary>One corner of a plant's flat picture. 24 bytes.</summary>
    struct PlantVertex : IVertexType
    {
        /// <summary>From the chunk's corner: x and z from 0 to 16, y is the layer in the block array (0 to 128).</summary>
        public Vector3 Place;
        /// <summary>Red, green and blue multiply the picture (128 leaves it as it is, 255 doubles it). Alpha is the plant's
        /// rank: plants with a low rank disappear first with distance.</summary>
        public Color Tint;
        /// <summary>Position on the whole sheet, 0 to 1.</summary>
        public NormalizedShort2 Uv;
        /// <summary>Red: sun, green: torches (255 is light level 15), blue: how far the wind moves it, alpha: glow of its own.</summary>
        public Color Light;

        public static readonly VertexDeclaration Declaration = new VertexDeclaration(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(16, VertexElementFormat.NormalizedShort2, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(20, VertexElementFormat.Color, VertexElementUsage.Color, 1));
        VertexDeclaration IVertexType.VertexDeclaration { get { return Declaration; } }
    }

    /// <summary>
    /// The blocks of one chunk and one column around it, copied on the game's thread so that plants can be placed on another.
    /// x and z go from -1 to 16, y is the layer in the block array from 0 to 127.
    /// </summary>
    class BlockView
    {
        public const int Side = 18, Height = 128;
        public int ChunkX, ChunkZ;                                      // world x = ChunkX * 16 + x
        /// <summary>World height = layer + BottomY.</summary>
        public int BottomY;
        public readonly int[] Blocks = new int[Side * Side * Height];   // the game's own numbers, see Block
        /// <summary>For each column the highest layer with lake water, or -1. Water reaches down to the first solid block.</summary>
        public readonly int[] Water = new int[Side * Side];
        /// <summary>Soil that has something of another mod on it, as Key(x, y, z) of the soil. Nothing may grow there.</summary>
        public readonly HashSet<int> Taken = new HashSet<int>();
        /// <summary>From the mod with slabs and stairs, or null: world x, y, z -> look + 32 x shape. May be asked on any thread,
        /// but only about rock, sand and wood.</summary>
        public Func<int, int, int, int> Reader;
        /// <summary>Blocks next to air that are slabs or stairs, as Key(x, y, z). FindShaped fills it.</summary>
        public readonly List<int> Shaped = new List<int>();

        public static int Column(int x, int z) { return (x + 1) + (z + 1) * Side; }
        public static int Key(int x, int y, int z) { return Column(x, z) * Height + y; }
        public int Raw(int x, int y, int z) { return Blocks[Key(x, y, z)]; }

        /// <summary>The game keeps slabs and stairs as full blocks. Only those beside air matter to plants, so only those are asked about.</summary>
        public void FindShaped()
        {
            Shaped.Clear();
            Func<int, int, int, int> reader = Reader;
            if (reader == null) return;
            for (int z = -1; z <= 16; z++)
                for (int x = -1; x <= 16; x++)
                {
                    int at = Key(x, 0, z);
                    for (int y = 0; y < Height; y++)
                    {
                        BlockTypeEnum type = Block.GetTypeIndex(Blocks[at + y]);
                        if (type != BlockTypeEnum.Rock && type != BlockTypeEnum.Sand && type != BlockTypeEnum.Wood) continue;
                        if (!(y < Height - 1 && Empty(at + y + 1) || y > 0 && Empty(at + y - 1)
                            || x > -1 && Empty(at + y - Height) || x < 16 && Empty(at + y + Height)
                            || z > -1 && Empty(at + y - Side * Height) || z < 16 && Empty(at + y + Side * Height))) continue;
                        if (reader(ChunkX * 16 + x, BottomY + y, ChunkZ * 16 + z) >> 5 != 0) Shaped.Add(at + y);
                    }
                }
        }

        bool Empty(int key) { return Block.GetTypeIndex(Blocks[key]) == BlockTypeEnum.Empty; }

        public BlockTypeEnum Type(int x, int y, int z) { return y < 0 || y >= Height ? BlockTypeEnum.Empty : Block.GetTypeIndex(Blocks[Key(x, y, z)]); }
    }

    /// <summary>The plants of one chunk: four corners for each flat picture (0 1 2, 0 2 3).</summary>
    class Growth
    {
        /// <summary>Seen from above ground, and in caves. Either may be empty, never null.</summary>
        public PlantVertex[] Surface, Caves;
        public float SurfaceLow, SurfaceHigh, CavesLow, CavesHigh;      // layers
    }
}

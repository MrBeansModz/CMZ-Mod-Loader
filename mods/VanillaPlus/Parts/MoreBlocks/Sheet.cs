using System;
using System.Reflection;
using CMZLoader;
using DNA.CastleMinerZ.Terrain;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MoreBlocks
{
    /// <summary>
    /// Puts the new pictures into free places of the game's block sheets, in memory only. The sheets are 8 x 8 pictures, and the game
    /// uses all but 14.
    /// </summary>
    static class Sheet
    {
        const int PerRow = 8, RockTile = 5, WoodTile = 18, SandTile = 3;

        public static int SlotOf(int look) { return look == 1 ? 47 : 49 + look; }     // 47, then 51 to 63

        public static int TileOf(BlockTypeEnum type, int look)
        {
            return look > 0 ? SlotOf(look) : type == BlockTypeEnum.Wood ? WoodTile : type == BlockTypeEnum.Sand ? SandTile : RockTile;
        }

        static FieldInfo _heights, _drawing;
        public static float Relief;

        /// <summary>The height maps of Realistic Blocks, or null if that mod is off or draws without depth.</summary>
        public static Texture2D Heights { get { return _heights == null || _drawing.GetValue(null) == null ? null : _heights.GetValue(null) as Texture2D; } }

        /// <summary>Realistic Blocks may load after this mod, so call this when all mods are there.</summary>
        static void FindHeights()
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type drawing = a.GetType("RealisticBlocks.DeepBlocks", false), art = a.GetType("RealisticBlocks.BlockArt", false);
                if (drawing == null || art == null) continue;
                FieldInfo active = AccessTools.Field(drawing, "_effect"), heights = AccessTools.Field(drawing, "_heights"), depth = AccessTools.Field(art, "ReliefDepth");
                if (active == null || heights == null || depth == null || active.GetValue(null) == null || !(heights.GetValue(null) is Texture2D)) continue;
                _drawing = active;
                _heights = heights;
                Relief = (float)depth.GetValue(null);
            }
        }

        static Rectangle Area(int tile, int size) { return new Rectangle(tile % PerRow * size, tile / PerRow * size, size, size); }

        public static int Size(BlockTerrain terrain)
        {
            foreach (Texture2D t in new[] { terrain._diffuseAlpha, terrain._normalSpec, terrain._metalLight, terrain._mipMapDiffuse, terrain._mipMapNormals })
                if (t.Format != SurfaceFormat.Color) throw new InvalidOperationException("The block textures have an unexpected format: " + t.Format);
            int width = terrain._diffuseAlpha.Width;
            if (terrain._normalSpec.Width != width || terrain._metalLight.Width != width || terrain._mipMapDiffuse.Width * 2 != width || terrain._mipMapNormals.Width * 2 != width || width / PerRow != StoneArt.Size)
                throw new InvalidOperationException("The block textures have an unexpected size.");
            return width / PerRow;
        }

        public static Color[] Read(BlockTerrain terrain, int tile)
        {
            int size = Size(terrain);
            Color[] px = new Color[size * size];
            terrain._diffuseAlpha.GetData(0, Area(tile, size), px, 0, px.Length);
            return px;
        }

        public static void Write(GraphicsDevice device, BlockTerrain terrain, StoneArt.Picture[] pictures)
        {
            FindHeights();
            int size = Size(terrain);
            // Shine like plain rock.
            Color[] rock = new Color[size * size], metal = new Color[size * size];
            terrain._normalSpec.GetData(0, Area(RockTile, size), rock, 0, rock.Length);
            terrain._metalLight.GetData(0, Area(RockTile, size), metal, 0, metal.Length);
            long b = 0, a = 0;
            foreach (Color c in rock) { b += c.B; a += c.A; }
            byte power = (byte)(b / rock.Length), strength = (byte)(a / rock.Length);

            for (int i = 0; i < 16; i++) device.Textures[i] = null;     // XNA refuses to change a texture that is still set for drawing
            Texture2D heights = Heights;
            for (int look = 1; look < Marks.LookCount; look++)
            {
                StoneArt.Picture p = pictures[look];
                int tile = SlotOf(look), s = size;
                Color[] color = p.Color, normal = p.Normals;
                byte[] height = p.Heights;
                for (int i = 0; i < normal.Length; i++) normal[i] = new Color(normal[i].R, normal[i].G, power, strength);
                terrain._diffuseAlpha.SetData(0, Area(tile, s), color, 0, color.Length);
                terrain._normalSpec.SetData(0, Area(tile, s), normal, 0, normal.Length);
                terrain._metalLight.SetData(0, Area(tile, s), metal, 0, metal.Length);
                if (heights != null) heights.SetData(0, Area(tile, s), height, 0, height.Length);
                for (int level = 0; s > 1; level++)
                {
                    color = Halve(color, s);
                    normal = Halve(normal, s);
                    height = Halve(height, s);
                    s /= 2;
                    Rectangle area = Area(tile, s);
                    if (level < terrain._mipMapNormals.LevelCount) terrain._mipMapNormals.SetData(level, area, normal, 0, normal.Length);
                    if (level < terrain._mipMapDiffuse.LevelCount)
                    {
                        // Its alpha holds the game's corner shading.
                        Color[] old = new Color[s * s];
                        terrain._mipMapDiffuse.GetData(level, area, old, 0, old.Length);
                        for (int i = 0; i < old.Length; i++) old[i] = new Color(color[i].R, color[i].G, color[i].B, old[i].A);
                        terrain._mipMapDiffuse.SetData(level, area, old, 0, old.Length);
                    }
                    if (heights != null && level + 1 < heights.LevelCount) heights.SetData(level + 1, area, height, 0, height.Length);
                }
            }
        }

        static Color[] Halve(Color[] px, int size)
        {
            int half = size / 2;
            Color[] o = new Color[half * half];
            for (int y = 0; y < half; y++)
                for (int x = 0; x < half; x++)
                {
                    int i = 2 * y * size + 2 * x;
                    Color a = px[i], b = px[i + 1], c = px[i + size], d = px[i + size + 1];
                    o[y * half + x] = new Color((a.R + b.R + c.R + d.R + 2) / 4, (a.G + b.G + c.G + d.G + 2) / 4, (a.B + b.B + c.B + d.B + 2) / 4, (a.A + b.A + c.A + d.A + 2) / 4);
                }
            return o;
        }

        static byte[] Halve(byte[] px, int size)
        {
            int half = size / 2;
            byte[] o = new byte[half * half];
            for (int y = 0; y < half; y++)
                for (int x = 0; x < half; x++)
                {
                    int i = 2 * y * size + 2 * x;
                    o[y * half + x] = (byte)((px[i] + px[i + 1] + px[i + size] + px[i + size + 1] + 2) / 4);
                }
            return o;
        }
    }
}

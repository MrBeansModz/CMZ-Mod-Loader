using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RealisticBlocks
{
    /// <summary>
    /// Repaints the game's block textures in memory: each block's own picture is read, given a sculpted
    /// surface (BlockArt), and written back. DeepBlocks then draws the hollows with real depth. No file is changed, so without this mod the old look is back.
    /// </summary>
    public class RealisticBlocksMod : Mod
    {
        const int TilesPerRow = 8;      // the game's block textures are sheets of 8 x 8 pictures

        class Job
        {
            public int Tile;
            public Color[] OldPicture, OldNormals, Metal, Picture, Normals;
            public byte[] Relief;
        }

        public override void Load()
        {
            Stopwatch watch = Stopwatch.StartNew();
            BlockTerrain terrain = BlockTerrain.Instance;
            if (terrain == null) throw new InvalidOperationException("The game's block textures are not loaded.");
            Texture2D picture = terrain._diffuseAlpha, normals = terrain._normalSpec, metal = terrain._metalLight;
            foreach (Texture2D t in new[] { picture, normals, metal, terrain._mipMapDiffuse, terrain._mipMapNormals })
                if (t.Format != SurfaceFormat.Color) throw new InvalidOperationException("The block textures have an unexpected format: " + t.Format);
            int size = picture.Width / TilesPerRow;
            if (normals.Width != picture.Width || metal.Width != picture.Width || terrain._mipMapDiffuse.Width * 2 != picture.Width
                || terrain._mipMapNormals.Width * 2 != picture.Width)
                throw new InvalidOperationException("The block textures have an unexpected size.");

            List<Job> jobs = new List<Job>();
            for (int tile = 0; tile < BlockArt.TileCount; tile++)
            {
                if (!BlockArt.Changes(tile)) continue;
                Job job = new Job();
                job.Tile = tile;
                job.OldPicture = Read(picture, tile, size);
                job.OldNormals = Read(normals, tile, size);
                job.Metal = Read(metal, tile, size);
                jobs.Add(job);
            }
            Parallel.ForEach(jobs, delegate(Job job)
            {
                BlockArt.Sculpt(job.Tile, size, job.OldPicture, job.OldNormals, job.Metal, out job.Picture, out job.Normals, out job.Relief);
            });

            // XNA refuses to change a texture that is still set for drawing.
            for (int i = 0; i < 16; i++) Game.GraphicsDevice.Textures[i] = null;
            try
            {
                foreach (Job job in jobs) Write(terrain, job.Tile, size, job.Picture, job.Normals);
            }
            catch
            {
                foreach (Job job in jobs) Write(terrain, job.Tile, size, job.OldPicture, job.OldNormals);
                throw;
            }
            RedrawIcons();
            try
            {
                byte[] relief = new byte[picture.Width * picture.Width];
                for (int i = 0; i < relief.Length; i++) relief[i] = 255;
                foreach (Job job in jobs)
                {
                    Rectangle area = Area(job.Tile, size);
                    for (int y = 0; y < size; y++) Array.Copy(job.Relief, y * size, relief, (area.Y + y) * picture.Width + area.X, size);
                }
                DeepBlocks.Start(Game.GraphicsDevice, terrain, relief, picture.Width);
            }
            catch (Exception ex)
            {
                // The painted blocks still work with the game's own shader.
                DeepBlocks.Stop();
                Log.Error("Blocks are drawn without real depth", ex);
            }
            LogInfo(jobs.Count + " block textures repainted in " + watch.ElapsedMilliseconds + " ms");
        }

        static Rectangle Area(int tile, int size) { return new Rectangle(tile % TilesPerRow * size, tile / TilesPerRow * size, size, size); }

        static Color[] Read(Texture2D t, int tile, int size)
        {
            Color[] px = new Color[size * size];
            t.GetData(0, Area(tile, size), px, 0, px.Length);
            return px;
        }

        /// <summary>The game keeps the smaller copies for far away blocks in two more textures, half the size.
        /// Their alpha and blue hold other data, which stays as it is.</summary>
        static void Write(BlockTerrain terrain, int tile, int size, Color[] picture, Color[] normals)
        {
            terrain._diffuseAlpha.SetData(0, Area(tile, size), picture, 0, picture.Length);
            terrain._normalSpec.SetData(0, Area(tile, size), normals, 0, normals.Length);
            for (int level = 0; size > 1 && level < terrain._mipMapDiffuse.LevelCount; level++)
            {
                picture = BlockArt.Halve(picture, size);
                normals = BlockArt.Halve(normals, size);
                size /= 2;
                WriteLevel(terrain._mipMapDiffuse, level, tile, size, picture, true);
                WriteLevel(terrain._mipMapNormals, level, tile, size, normals, false);
            }
        }

        static void WriteLevel(Texture2D t, int level, int tile, int size, Color[] px, bool blue)
        {
            Rectangle area = Area(tile, size);
            Color[] old = new Color[px.Length];
            t.GetData(level, area, old, 0, old.Length);
            for (int i = 0; i < old.Length; i++)
                old[i] = new Color(px[i].R, px[i].G, blue ? px[i].B : old[i].B, old[i].A);
            t.SetData(level, area, old, 0, old.Length);
        }

        /// <summary>The game draws its block icons once, right after loading, so have it draw them again.</summary>
        void RedrawIcons()
        {
            RenderTarget2D small = InventoryItem._2DImages, large = InventoryItem._2DImagesLarge;
            if (small == null) return;
            InventoryItem._2DImages = null;
            InventoryItem._2DImagesLarge = null;
            try
            {
                InventoryItem.FinishInitialization(Game.GraphicsDevice);
            }
            catch (Exception ex)
            {
                InventoryItem._2DImages = small;
                InventoryItem._2DImagesLarge = large;
                Log.Error("Could not redraw the block icons", ex);
                return;
            }
            small.Dispose();
            if (large != null) large.Dispose();
        }
    }
}

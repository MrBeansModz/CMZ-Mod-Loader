using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CMZLoader;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Makes the textures of Art.Build. Painting takes seconds, so the finished pictures are kept in a file beside the mod's DLL, and later
    /// starts of the same build only read that. The file may be deleted at any time.</summary>
    static class Pictures
    {
        internal struct Job
        {
            public Func<Color[]> Paint;
            public Action<Texture2D> Keep;
            public bool Shines;         // see Shimmer
            public bool Exact;          // see Art.PaintExact
        }

        /// <summary>A picture as the graphics card gets it: with all its smaller copies, one array for each.</summary>
        internal sealed class Ready
        {
            public int Size;
            public bool Small;          // DXT5, otherwise a Color for each spot
            public byte[][] Levels;

            public static Ready Of(Color[] px, bool exact)
            {
                Ready r = new Ready();
                r.Size = (int)Math.Sqrt(px.Length);
                r.Small = !exact && r.Size >= LeastPacked;
                List<byte[]> levels = new List<byte[]>();
                for (int size = r.Size; size > 0; size /= 2)
                {
                    if (size < r.Size) px = IconPainter.Halve(px, size * 2);
                    levels.Add(r.Small ? Dxt.Pack(px, size) : Bytes(px));
                }
                r.Levels = levels.ToArray();
                return r;
            }
        }

        // Smaller ones are parts of panels with sharp edges, and take no room anyway.
        const int LeastPacked = 64;
        // Each worker needs about 5 MB, which matters more than half a second at the first start.
        const int MostWorkers = 4;

        /// <summary>Main thread only.</summary>
        internal static void Make(GraphicsDevice device, List<Job> jobs)
        {
            string file = null;
            try { file = Path.Combine(Path.GetDirectoryName(typeof(Pictures).Assembly.Location), "pictures.cache"); }
            catch (Exception ex) { Log.Warn("[MysticalFarming] No place for the pictures: " + ex.Message); }
            Make(device, jobs, file);
        }

        internal static void Make(GraphicsDevice device, List<Job> jobs, string file)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            Ready[][] all = file == null ? null : PictureFile.Load(file, jobs);
            bool painted = all == null;
            if (painted)
            {
                int failed;
                all = PaintAll(jobs, out failed);
                if (file != null && failed == 0) PictureFile.Save(file, all);
                GC.Collect();       // the painters' buffers, before the game asks for more
            }
            for (int i = 0; i < jobs.Count; i++)
            {
                Texture2D texture = Texture(device, all[i][0]);
                if (jobs[i].Shines) Shimmer.Add(texture, Array.ConvertAll(all[i], delegate(Ready r) { return r == all[i][0] ? texture : Texture(device, r); }));
                all[i] = null;
                jobs[i].Keep(texture);
            }
            Log.Info("[MysticalFarming] " + jobs.Count + " pictures " + (painted ? "painted" : "read") + " in " + watch.ElapsedMilliseconds + " ms");
        }

        /// <summary>A picture that fails becomes a plain one, with a line in the log, so that the mod still loads.</summary>
        internal static Ready[][] PaintAll(List<Job> jobs, out int failed)
        {
            int bad = 0;
            Ready[][] all = new Ready[jobs.Count][];
            int last = -1;
            try
            {
                Parallel.For(0, Math.Min(MostWorkers, Environment.ProcessorCount), delegate(int worker)
                {
                    // One by one: Parallel.For itself hands out more and more at a time, and one core would still paint when the others are done.
                    for (int i = Interlocked.Increment(ref last); i < jobs.Count; i = Interlocked.Increment(ref last))
                    {
                        try { all[i] = Paint(jobs[i]); }
                        catch (Exception ex)
                        {
                            Log.Error("[MysticalFarming] Picture " + i + " failed (" + jobs[i].Paint.Method.DeclaringType.Name + "." + jobs[i].Paint.Method.Name + "), a plain one is used", ex);
                            all[i] = Plain(jobs[i]);
                            Interlocked.Increment(ref bad);
                        }
                    }
                });
            }
            finally { IconPainter.Forget(); }
            failed = bad;
            return all;
        }

        static Ready[] Paint(Job job)
        {
            Color[] picture = job.Paint();
            if (!job.Shines) return new[] { Ready.Of(picture, job.Exact) };
            // The glow and the band of light are made for full icons.
            while (picture.Length < IconPainter.Size * IconPainter.Size) picture = Twice(picture);
            Color[][] frames = IconPainter.Shimmering(picture);
            Ready[] all = new Ready[frames.Length];
            // The moving ones are half as large.
            for (int k = 0; k < frames.Length; k++) all[k] = Ready.Of(k == 0 ? frames[0] : IconPainter.Halve(frames[k], IconPainter.Size), false);
            return all;
        }

        static Color[] Twice(Color[] px)
        {
            int size = (int)Math.Sqrt(px.Length);
            Color[] o = new Color[px.Length * 4];
            for (int i = 0; i < o.Length; i++) o[i] = px[i / (size * 2) / 2 * size + i % (size * 2) / 2];
            return o;
        }

        /// <summary>A grey tile. As many frames as a shining picture has, because the rest of the mod counts on that.</summary>
        static Ready[] Plain(Job job)
        {
            Color[] px = new Color[64 * 64];
            for (int i = 0; i < px.Length; i++) { int x = i % 64, y = i / 64; if (x > 7 && x < 56 && y > 7 && y < 56) px[i] = new Color(140, 140, 150); }
            Ready[] all = new Ready[job.Shines ? IconPainter.ShimmerFrames : 1];
            for (int k = 0; k < all.Length; k++) all[k] = Ready.Of(px, false);
            return all;
        }

        static bool _noDxt;

        static Texture2D Texture(GraphicsDevice device, Ready r)
        {
            if (r.Small && !_noDxt)
                try
                {
                    Texture2D t = new Texture2D(device, r.Size, r.Size, true, SurfaceFormat.Dxt5);
                    for (int level = 0; level < r.Levels.Length; level++) t.SetData(level, null, r.Levels[level], 0, r.Levels[level].Length);
                    return t;
                }
                catch (Exception ex)
                {
                    _noDxt = true;
                    Log.Error("[MysticalFarming] Small textures do not work here, so the large ones are used", ex);
                }
            Texture2D plain = new Texture2D(device, r.Size, r.Size, true, SurfaceFormat.Color);
            for (int level = 0; level < r.Levels.Length; level++)
            {
                Color[] px = r.Small ? Dxt.Unpack(r.Levels[level], Math.Max(1, r.Size >> level)) : Colors(r.Levels[level]);
                plain.SetData(level, null, px, 0, px.Length);
            }
            return plain;
        }

        static byte[] Bytes(Color[] px)
        {
            byte[] b = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++) { b[4 * i] = px[i].R; b[4 * i + 1] = px[i].G; b[4 * i + 2] = px[i].B; b[4 * i + 3] = px[i].A; }
            return b;
        }

        static Color[] Colors(byte[] b)
        {
            Color[] px = new Color[b.Length / 4];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(b[4 * i], b[4 * i + 1], b[4 * i + 2], b[4 * i + 3]);
            return px;
        }

        internal static int BytesOf(int size, bool small) { return small ? Dxt.BytesOf(size) : size * size * 4; }
    }

    /// <summary>The file with the finished pictures. It belongs to exactly one build of the mod, and anything odd in it means painting again.</summary>
    static class PictureFile
    {
        const int Magic = 0x3150464D;       // MFP1

        internal static void Save(string path, Pictures.Ready[][] all)
        {
            string made = path + ".new";
            try
            {
                using (FileStream f = File.Create(made))
                {
                    BinaryWriter w = new BinaryWriter(f);
                    w.Write(Magic);
                    w.Write(typeof(PictureFile).Module.ModuleVersionId.ToByteArray());
                    w.Write(all.Length);
                    uint sum = 1;
                    foreach (Pictures.Ready[] frames in all)
                    {
                        w.Write((byte)frames.Length);
                        foreach (Pictures.Ready r in frames)
                        {
                            int kind = r.Size * 2 + (r.Small ? 1 : 0);
                            w.Write(kind);
                            sum = (sum ^ (uint)kind) * 16777619;
                            foreach (byte[] level in r.Levels) { w.Write(level); sum = Sum(sum, level); }
                        }
                    }
                    w.Write(sum);
                    w.Flush();
                }
                File.Delete(path);
                File.Move(made, path);
            }
            catch (Exception ex)
            {
                // Then every start paints, as it did before there was a file.
                Log.Warn("[MysticalFarming] Could not keep the pictures: " + ex.Message);
                try { File.Delete(made); } catch (Exception) { }
            }
        }

        /// <summary>Null if there is no file that fits.</summary>
        internal static Pictures.Ready[][] Load(string path, List<Pictures.Job> jobs)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (BinaryReader r = new BinaryReader(File.OpenRead(path)))
                {
                    if (r.ReadInt32() != Magic || new Guid(r.ReadBytes(16)) != typeof(PictureFile).Module.ModuleVersionId || r.ReadInt32() != jobs.Count) return null;
                    Pictures.Ready[][] all = new Pictures.Ready[jobs.Count][];
                    uint sum = 1;
                    for (int i = 0; i < all.Length; i++)
                    {
                        all[i] = new Pictures.Ready[r.ReadByte()];
                        if (all[i].Length == 0 || all[i].Length > 1 != jobs[i].Shines) return null;
                        for (int k = 0; k < all[i].Length; k++)
                        {
                            Pictures.Ready p = all[i][k] = new Pictures.Ready();
                            int kind = r.ReadInt32();
                            sum = (sum ^ (uint)kind) * 16777619;
                            p.Size = kind >> 1;
                            p.Small = (kind & 1) != 0;
                            if (p.Size <= 0 || p.Size > 2048 || (p.Size & p.Size - 1) != 0) return null;
                            List<byte[]> levels = new List<byte[]>();
                            for (int size = p.Size; size > 0; size /= 2)
                            {
                                byte[] level = r.ReadBytes(Pictures.BytesOf(size, p.Small));
                                if (level.Length != Pictures.BytesOf(size, p.Small)) return null;
                                sum = Sum(sum, level);
                                levels.Add(level);
                            }
                            p.Levels = levels.ToArray();
                        }
                    }
                    return r.ReadUInt32() == sum && r.BaseStream.Position == r.BaseStream.Length ? all : null;
                }
            }
            catch (Exception ex)
            {
                Log.Warn("[MysticalFarming] Could not read the pictures: " + ex.Message);
                return null;
            }
        }

        /// <summary>FNV over whole numbers: it only has to notice damage, and to be quick for about 10 MB.</summary>
        static uint Sum(uint sum, byte[] data)
        {
            for (int i = 0; i + 3 < data.Length; i += 4) sum = (sum ^ (uint)(data[i] | data[i + 1] << 8 | data[i + 2] << 16 | data[i + 3] << 24)) * 16777619;
            return sum;
        }
    }
}

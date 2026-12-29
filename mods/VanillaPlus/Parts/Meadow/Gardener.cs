using System;
using System.Collections.Generic;
using System.Threading;
using DNA;
using DNA.CastleMinerZ.Terrain;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Meadow
{
    /// <summary>The plants of one chunk on the graphics card.</summary>
    class Patch
    {
        public int X = int.MinValue, Z;                 // chunk
        public VertexBuffer Surface, Caves;
        public float SurfaceLow, SurfaceHigh, CavesLow, CavesHigh, BottomY;

        // What the plants were made for.
        public bool Planted;
        public uint Blocks, Light;

        public bool Busy;                               // a job is out for it
        public double Due;                              // when to look at the chunk again
        public double Hurry, Pause;                     // something was changed here: until Hurry, look every Pause seconds
        public double LightDue;                         // not before this for new light alone

        public void Clear()
        {
            Card.Drop(Surface);
            Card.Drop(Caves);
            Surface = Caves = null;
            Planted = false;
            Due = Hurry = LightDue = 0;
        }
    }

    /// <summary>
    /// Keeps the plants around the player up to date. Chunks are copied on the game's thread, which is quick. Another thread
    /// compares each copy with what its plants were made for and, only if something changed, places new ones.
    /// All public methods belong to the game's thread.
    /// </summary>
    class Gardener : IDisposable
    {
        const int Size = 16, World = 384, Chunks = World / Size;
        const int Views = 4;                            // copies on their way at the same time, 170 KB each
        const int CopiesPerFrame = 2, CornersPerFrame = 6000;
        const double HurrySeconds = 1.5, HurryPause = 0.04, NextToHurryPause = 0.15;
        const double LightPause = 3, HurryLightPause = 0.4, NotReadyPause = 0.25;

        enum Outcome { Same, OnlyLight, NotReady, Grown }

        class Job
        {
            public readonly BlockView View = new BlockView();
            public Patch Patch;
            public bool Planted, MayLight;
            public uint Blocks, Light;
            public Outcome Outcome;
            public Growth Growth;
        }

        /// <summary>The one of the current world, for the patch below.</summary>
        static Gardener _current;

        readonly GraphicsDevice _device;
        readonly Neighbors _neighbors;
        readonly Action<int, int> _farmed;
        readonly float _distance;
        readonly int _side;                             // of the square of chunks around the player
        readonly Patch[] _patches;                      // each chunk's place repeats every _side chunks
        readonly Point[] _order;                        // steps from the player's chunk, nearest first
        int _x = int.MinValue, _z;
        double _now;

        readonly object _gate = new object();
        readonly Job[] _free = new Job[Views], _todo = new Job[Views], _done = new Job[Views];     // stacks and queues, under _gate
        int _freeCount, _todoCount, _doneCount;
        Exception _failure;
        bool _stop;

        public Gardener(GraphicsDevice device, Settings settings, Planter planter, Neighbors neighbors)
        {
            _device = device;
            _neighbors = neighbors;
            _farmed = Changed;
            _distance = settings.Distance;
            int reach = (int)(_distance / Size) + 1;
            _side = reach * 2 + 1;
            _patches = new Patch[_side * _side];
            _order = new Point[_patches.Length];
            for (int i = 0; i < _patches.Length; i++)
            {
                _patches[i] = new Patch();
                _order[i] = new Point(i % _side - reach, i / _side - reach);
            }
            Array.Sort(_order, delegate(Point a, Point b)
            {
                int d = (a.X * a.X + a.Y * a.Y).CompareTo(b.X * b.X + b.Y * b.Y);
                return d != 0 ? d : a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y);
            });
            for (int i = 0; i < Views; i++) _free[_freeCount++] = new Job();

            Thread thread = new Thread(Work);
            thread.Name = "Meadow";
            thread.IsBackground = true;                 // never keeps the game from closing
            thread.Priority = ThreadPriority.BelowNormal;
            thread.Start(planter);
            _current = this;
        }

        public int Count { get { return _order.Length; } }

        /// <summary>The nearest chunks come first. Null if this one has no plants.</summary>
        public Patch Nearest(int i)
        {
            Patch p = _patches[Slot(_x + _order[i].X, _z + _order[i].Y)];
            return p.Surface == null && p.Caves == null ? null : p;
        }

        /// <summary>True as soon as every chunk in reach was looked at once.</summary>
        public bool Settled { get; private set; }

        int Slot(int x, int z)
        {
            x %= _side; z %= _side;
            return (x < 0 ? x + _side : x) + (z < 0 ? z + _side : z) * _side;
        }

        static float Beside(float eye, int chunk) { return Math.Max(Math.Max(chunk * Size - eye, eye - chunk * Size - Size), 0); }

        /// <summary>Once a frame. Throws what went wrong on the other thread.</summary>
        public void Update(BlockTerrain terrain, Vector3 eye, double now)
        {
            _now = now;
            TakeBack();
            if (terrain == null || !terrain.IsReady)
            {
                // Another place or world is being loaded. Plants must not stand there before the land does.
                if (_x != int.MinValue) ForgetAll();
                return;
            }
            _x = (int)Math.Floor(eye.X) >> 4;
            _z = (int)Math.Floor(eye.Z) >> 4;
            _neighbors.Follow(now, _farmed);

            int copies = 0;
            bool settled = true;
            for (int i = 0; i < _order.Length; i++)
            {
                int x = _x + _order[i].X, z = _z + _order[i].Y;
                Patch p = _patches[Slot(x, z)];
                if (p.X != x || p.Z != z)
                {
                    p.Clear();
                    p.X = x;
                    p.Z = z;
                }
                float dx = Beside(eye.X, x), dz = Beside(eye.Z, z), away = dx * dx + dz * dz;
                if (away > _distance * _distance) continue;
                if (!p.Planted) settled = false;
                if (p.Busy || p.Due > now || copies == CopiesPerFrame) continue;

                Job job = TakeFree();
                if (job == null) { copies = CopiesPerFrame; continue; }
                if (!Copy(terrain, p, job.View))
                {
                    p.Due = now + NotReadyPause;
                    lock (_gate) _free[_freeCount++] = job;
                    continue;
                }
                copies++;
                p.Busy = true;
                p.Due = now < p.Hurry ? now + p.Pause : now + 1.5 + Math.Sqrt(away) * 0.06;
                job.Patch = p;
                job.Planted = p.Planted;
                job.Blocks = p.Blocks;
                job.Light = p.Light;
                job.MayLight = now >= p.LightDue;
                lock (_gate)
                {
                    _todo[_todoCount++] = job;
                    Monitor.Pulse(_gate);
                }
            }
            Settled = settled;
        }

        Job TakeFree()
        {
            lock (_gate) return _freeCount == 0 ? null : _free[--_freeCount];
        }

        /// <summary>Copies a chunk and one column around it. False if the land is not finished there, or is moving.</summary>
        bool Copy(BlockTerrain terrain, Patch p, BlockView view)
        {
            IntVector3 min = terrain._worldMin;
            int[] blocks = terrain._blocks;
            int x0 = p.X * Size - min.X, z0 = p.Z * Size - min.Z;
            if (x0 < Size || z0 < Size || x0 + 2 * Size > World || z0 + 2 * Size > World) return false;
            BlockTerrain.TerrainChunk[] chunks = terrain._chunks;
            int middle = x0 / Size + z0 / Size * Chunks;
            // The first time also wait for the land to be seen, so that grass does not float in the air.
            if (chunks[middle]._action < (p.Planted ? BlockTerrain.NextChunkAction.NEEDS_GEOMETRY : BlockTerrain.NextChunkAction.NONE)) return false;
            for (int i = 0; i < 9; i++)
                if (chunks[middle + i % 3 - 1 + (i / 3 - 1) * Chunks]._action <= BlockTerrain.NextChunkAction.COMPUTING_BLOCKS) return false;

            // The view has the same order of blocks as the game, so whole rows of columns can be copied.
            for (int z = 0; z < BlockView.Side; z++)
                Buffer.BlockCopy(blocks, (x0 - 1 + (z0 - 1 + z) * World) * BlockView.Height * 4,
                    view.Blocks, z * BlockView.Side * BlockView.Height * 4, BlockView.Side * BlockView.Height * 4);
            view.ChunkX = p.X;
            view.ChunkZ = p.Z;
            view.BottomY = min.Y;
            _neighbors.FillWater(view);
            _neighbors.FillTaken(view);
            view.Reader = _neighbors.ShapeReader();

            IntVector3 after = terrain._worldMin;
            return after.X == min.X && after.Z == min.Z && terrain._blocks == blocks && terrain.IsReady;
        }

        /// <summary>If another thread is using the graphics card, finished plants wait for the next frame.</summary>
        void TakeBack()
        {
            lock (_gate) if (_doneCount == 0 && _failure == null) return;
            if (!Card.TryLock()) return;
            try { TakeFinished(); }
            finally { Card.Unlock(); }
        }

        /// <summary>Puts finished plants on the graphics card, not too many in one frame.</summary>
        void TakeFinished()
        {
            int corners = 0;
            while (corners < CornersPerFrame)
            {
                Job job;
                lock (_gate)
                {
                    if (_failure != null)
                    {
                        Exception ex = _failure;
                        _failure = null;
                        throw new InvalidOperationException("Placing plants failed.", ex);
                    }
                    if (_doneCount == 0) return;
                    job = _done[0];
                    Array.Copy(_done, 1, _done, 0, --_doneCount);
                }
                Patch p = job.Patch;
                Growth growth = job.Growth;
                p.Busy = false;
                job.Patch = null;
                job.Growth = null;
                // The player may have gone elsewhere, or the world was left and entered at once.
                if (p.X == job.View.ChunkX && p.Z == job.View.ChunkZ)
                {
                    if (job.Outcome == Outcome.NotReady) p.Due = _now + NotReadyPause;
                    else if (job.Outcome == Outcome.OnlyLight) p.Due = Math.Min(p.Due, p.LightDue);
                    else if (job.Outcome == Outcome.Grown)
                    {
                        corners += Show(p, growth);
                        p.BottomY = job.View.BottomY;
                        p.Planted = true;
                        p.Blocks = job.Blocks;
                        p.Light = job.Light;
                        p.LightDue = _now + (_now < p.Hurry ? HurryLightPause : LightPause);
                    }
                }
                else p.Due = 0;
                lock (_gate) _free[_freeCount++] = job;
            }
        }

        int Show(Patch p, Growth g)
        {
            VertexBuffer surface = p.Surface, caves = p.Caves;
            p.Surface = p.Caves = null;
            Card.Drop(surface);
            Card.Drop(caves);
            if (g == null) return 0;
            p.Surface = Fill(g.Surface);
            p.Caves = Fill(g.Caves);
            p.SurfaceLow = g.SurfaceLow; p.SurfaceHigh = g.SurfaceHigh;
            p.CavesLow = g.CavesLow; p.CavesHigh = g.CavesHigh;
            return g.Surface.Length + g.Caves.Length;
        }

        VertexBuffer Fill(PlantVertex[] corners)
        {
            int n = Math.Min(corners.Length / 4, MeadowRenderer.MostQuads) * 4;
            if (n == 0) return null;
            VertexBuffer b = new VertexBuffer(_device, PlantVertex.Declaration, n, BufferUsage.WriteOnly);
            b.SetData(corners, 0, n);
            return b;
        }

        // ---- changes ----

        /// <summary>A soil was planted or cleared.</summary>
        void Changed(int chunkX, int chunkZ) { Rush(chunkX, chunkZ, HurryPause); }

        /// <summary>A block is about to change. The game does that a few frames later, so the chunk is looked at several times.
        /// The chunks around it get new light, and their vines may hang on this block.</summary>
        void Edited(IntVector3 block)
        {
            if (_x == int.MinValue) return;
            int x = block.X >> 4, z = block.Z >> 4;
            if (Math.Abs(x - _x) > _side || Math.Abs(z - _z) > _side) return;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    Rush(x + dx, z + dz, block.X + dx >> 4 == x + dx && block.Z + dz >> 4 == z + dz ? HurryPause : NextToHurryPause);
        }

        void Rush(int x, int z, double pause)
        {
            Patch p = _patches[Slot(x, z)];
            if (p.X != x || p.Z != z || !p.Planted && !p.Busy) return;
            // Two changes at once: the shorter pause counts.
            p.Pause = _now < p.Hurry ? Math.Min(p.Pause, pause) : pause;
            p.Hurry = _now + HurrySeconds;
            p.Due = Math.Min(p.Due, _now + p.Pause / 2);
            p.LightDue = Math.Min(p.LightDue, _now + HurryLightPause);
        }

        [HarmonyPatch(typeof(BlockTerrain), "SetBlock")]
        static class SetBlockPatch
        {
            static void Postfix(IntVector3 worldIndex)
            {
                Gardener g = _current;
                if (g != null) g.Edited(worldIndex);
            }
        }

        // ---- the other thread ----

        void Work(object planter)
        {
            for (;;)
            {
                Job job;
                lock (_gate)
                {
                    while (_todoCount == 0 && !_stop) Monitor.Wait(_gate);
                    if (_stop) return;
                    job = _todo[0];
                    Array.Copy(_todo, 1, _todo, 0, --_todoCount);
                }
                try
                {
                    Grow((Planter)planter, job);
                }
                catch (Exception ex)
                {
                    lock (_gate) _failure = ex;         // the game's thread logs it and switches the plants off
                    return;
                }
                lock (_gate) _done[_doneCount++] = job;
            }
        }

        static void Grow(Planter planter, Job job)
        {
            uint blocks, light;
            job.View.FindShaped();
            if (!Marks(job.View, out blocks, out light)) { job.Outcome = Outcome.NotReady; return; }
            if (job.Planted && blocks == job.Blocks && (light == job.Light || !job.MayLight))
            {
                job.Outcome = light == job.Light ? Outcome.Same : Outcome.OnlyLight;
                return;
            }
            job.Blocks = blocks;
            job.Light = light;
            job.Growth = planter.Grow(job.View);
            job.Outcome = Outcome.Grown;
        }

        /// <summary>Two numbers that tell one state of the chunk from another. False if some of it is not built yet.</summary>
        static bool Marks(BlockView view, out uint blocks, out uint light)
        {
            const int NotBuilt = (int)BlockTypeEnum.NumberOfBlocks;
            uint b = 17, l = 17;
            int unset = 0;
            int[] all = view.Blocks;
            for (int i = 0; i < all.Length; i++)
            {
                int block = all[i], type = block >> Block.BLOCKTYPE_SHIFT;
                if (type == NotBuilt) unset = -1;
                unset |= block;
                b = b * 16777619 ^ (uint)type;
                l = l * 16777619 ^ (uint)(block & (Block.SUNLIGHT_MASK | Block.TORCHLIGHT_MASK | Block.SKY_MASK));
            }
            for (int i = 0; i < view.Water.Length; i++) b = b * 16777619 ^ (uint)view.Water[i];
            foreach (int key in view.Shaped) b = b * 16777619 ^ (uint)key;
            uint taken = 0;                             // in any order
            foreach (int key in view.Taken) taken += (uint)(key + 1) * 2654435761u;
            blocks = b ^ taken;
            light = l;
            return unset >= 0;
        }

        // ---- the end ----

        void ForgetAll()
        {
            foreach (Patch p in _patches)
            {
                p.Clear();
                p.X = int.MinValue;                     // also makes jobs that are still out worthless
            }
            _x = int.MinValue;
            Settled = false;
        }

        /// <summary>Does not wait for the other thread. It ends after the chunk it is working on.</summary>
        public void Dispose()
        {
            if (_current == this) _current = null;
            lock (_gate)
            {
                _stop = true;
                Monitor.PulseAll(_gate);
            }
            ForgetAll();
        }
    }
}

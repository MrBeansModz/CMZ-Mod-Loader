using System;
using System.Collections.Generic;
using DNA.Drawing;

namespace Meadow
{
    /// <summary>
    /// The right to make, fill and throw away things on the graphics card. The game's own threads do that one at a time under
    /// this lock. It is only ever tried: if a thread has it, the next frame tries again, so the game never waits here.
    /// Belongs to the game's thread.
    /// </summary>
    static class Card
    {
        static readonly List<IDisposable> Old = new List<IDisposable>();

        /// <summary>After true, call Unlock in a finally block.</summary>
        public static bool TryLock()
        {
            GraphicsDeviceLocker gate = GraphicsDeviceLocker.Instance;
            return gate == null || gate.TryLockDevice();
        }

        public static void Unlock()
        {
            GraphicsDeviceLocker gate = GraphicsDeviceLocker.Instance;
            if (gate != null) gate.UnlockDevice();
        }

        /// <summary>For things that are not drawn anymore. They go as soon as the lock is free.</summary>
        public static void Drop(IDisposable thing)
        {
            if (thing != null) Old.Add(thing);
        }

        /// <summary>Once a frame, and when a world is left.</summary>
        public static void Clean()
        {
            if (Old.Count == 0 || !TryLock()) return;
            try
            {
                foreach (IDisposable thing in Old) thing.Dispose();
            }
            finally
            {
                Old.Clear();
                Unlock();
            }
        }
    }
}

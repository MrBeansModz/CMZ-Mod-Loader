using System;
using System.Collections.Generic;
using DNA.Drawing;
using Microsoft.Xna.Framework.Graphics;

namespace NewWorlds
{
    /// <summary>
    /// The game's own threads make buffers too, one at a time under a lock. Whoever makes, fills or disposes something on the
    /// graphics card must hold it. This never waits: the game may need the drawing thread before it lets go.
    /// </summary>
    static class Gate
    {
        static readonly List<GraphicsResource> Old = new List<GraphicsResource>();

        /// <summary>Does the work if the graphics card is free now. False: try again next frame.</summary>
        public static bool Try(Action work)
        {
            GraphicsDeviceLocker gate = GraphicsDeviceLocker.Instance;
            if (gate != null && !gate.TryLockDevice()) return false;
            try
            {
                Empty();
                work();
            }
            finally { if (gate != null) gate.UnlockDevice(); }
            return true;
        }

        /// <summary>Disposes things now, or the next time that the graphics card is free. They must not be used any more.</summary>
        public static void Drop(params GraphicsResource[] things)
        {
            lock (Old)
                foreach (GraphicsResource thing in things) if (thing != null) Old.Add(thing);
            Try(delegate { });
        }

        static void Empty()
        {
            lock (Old)
            {
                foreach (GraphicsResource thing in Old) thing.Dispose();
                Old.Clear();
            }
        }
    }
}

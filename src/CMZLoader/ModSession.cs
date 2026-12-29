using System;
using System.Collections.Generic;
using System.IO;

namespace CMZLoader
{
    /// <summary>
    /// Remembers which mods this session started with. .NET cannot unload a mod, so every change to the
    /// list needs a restart, and this tells what a restart would change.
    /// </summary>
    static class ModSession
    {
        class Entry
        {
            public bool Enabled;
            public bool Failed;
            public string Problem;
            public long Stamp;
        }

        static readonly Dictionary<string, Entry> Start = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        internal static string ModsDir;

        internal static void Begin(string modsDir, List<ModInfo> mods)
        {
            ModsDir = modsDir;
            Start.Clear();
            foreach (ModInfo m in mods)
                if (m.ReplacedBy == null) Start[m.Id] = new Entry { Enabled = m.Enabled, Stamp = Stamp(m) };
        }

        internal static void MarkFailed(ModInfo mod)
        {
            Entry e;
            if (!Start.TryGetValue(mod.Id, out e)) return;
            e.Failed = true;
            e.Problem = mod.Problem;
        }

        /// <summary>Why a mod failed, in a few words, or null. The list is read again for each screen, so it is kept here.</summary>
        internal static string Problem(ModInfo mod)
        {
            Entry e;
            return Start.TryGetValue(mod.Id, out e) ? e.Problem : null;
        }

        internal static bool Failed(ModInfo mod)
        {
            Entry e;
            return Start.TryGetValue(mod.Id, out e) && e.Failed;
        }

        internal static bool WasOn(ModInfo mod)
        {
            Entry e;
            return Start.TryGetValue(mod.Id, out e) && e.Enabled;
        }

        /// <summary>The mod is on, and its files are newer or older than the ones that were loaded.</summary>
        internal static bool Updated(ModInfo mod)
        {
            Entry e;
            return mod.Enabled && Start.TryGetValue(mod.Id, out e) && e.Enabled && e.Stamp != Stamp(mod);
        }

        internal static bool NeedsReload(List<ModInfo> now)
        {
            HashSet<string> found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ModInfo m in now)
            {
                if (m.ReplacedBy != null) continue;
                found.Add(m.Id);
                if (m.Enabled != WasOn(m) || Updated(m)) return true;
            }
            foreach (KeyValuePair<string, Entry> e in Start)
                if (e.Value.Enabled && !found.Contains(e.Key)) return true;
            return false;
        }

        // A missing file has a fixed date, so this never throws for one.
        static long Stamp(ModInfo m)
        {
            return File.GetLastWriteTimeUtc(m.DllPath).Ticks ^ File.GetLastWriteTimeUtc(Path.Combine(m.Folder, "mod.txt")).Ticks;
        }
    }
}

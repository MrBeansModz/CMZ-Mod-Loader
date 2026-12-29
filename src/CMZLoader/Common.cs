using System;
using System.Collections.Generic;
using System.IO;

namespace CMZLoader
{
    public static class LoaderInfo
    {
        public const string Version = "0.6.1";
        /// <summary>Set on the game's AppDomain when the game should start again after it closes.</summary>
        public const string RestartKey = "CMZLoader.Restart";
        /// <summary>Set on the game's AppDomain when the game crashed, because it can still exit with code 0.</summary>
        public const string CrashedKey = "CMZLoader.Crashed";

        /// <summary>True if a mod that needs this version of the loader cannot run with this one.</summary>
        public static bool TooOldFor(string needed)
        {
            Version want;
            if (needed.Length == 0) return false;
            return !System.Version.TryParse(needed.Contains(".") ? needed : needed + ".0", out want) || ToVersion(needed) > ToVersion(Version);
        }

        /// <summary>1.2 and 1.2.0 are the same. Text that is no version is 0.</summary>
        internal static Version ToVersion(string text)
        {
            Version v;
            text = (text ?? "").Trim();
            if (!System.Version.TryParse(text.Contains(".") ? text : text + ".0", out v)) return new Version(0, 0, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
        }
    }

    public static class Log
    {
        static readonly object Gate = new object();
        static StreamWriter _out;

        internal static void Open(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            _out = new StreamWriter(path, false);
            _out.AutoFlush = true;
        }

        public static void Info(string msg) { Write("INFO ", msg); }
        public static void Warn(string msg) { Write("WARN ", msg); }
        public static void Error(string msg, Exception ex) { Write("ERROR", msg + (ex == null ? "" : Environment.NewLine + ex)); }

        static void Write(string level, string msg)
        {
            lock (Gate)
                if (_out != null) _out.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " " + level + " " + msg);
        }
    }

    /// <summary>
    /// One folder under Mods, described by its mod.txt. Used by both the launcher and the loader. A mod can have parts: folders
    /// like it in a folder Parts, each with its own dll, settings and switch.
    /// </summary>
    public class ModInfo
    {
        public string Folder;
        public string Id;
        public string Name;
        public string Author = "";
        public string Version = "";
        public string Description = "";
        public string DllPath;
        /// <summary>Its own switch. See Active.</summary>
        public bool Enabled;

        /// <summary>The mod that this is a part of, or null.</summary>
        public ModInfo Parent;
        public readonly List<ModInfo> Parts = new List<ModInfo>();
        /// <summary>For an old copy of a mod that is now a part of this one. It is never loaded.</summary>
        public ModInfo ReplacedBy;
        /// <summary>
        /// Shown while it is off. A part with this text is loaded even then, so that worlds made with it stay as they are. It has to
        /// look at Info.Enabled, and add nothing new while that is false.
        /// </summary>
        public string WhenOff = "";
        /// <summary>IDs that have to run for this mod to load, and IDs that only load before it.</summary>
        public string[] Needs = new string[0], After = new string[0];
        /// <summary>The version of the mod API it was made for.</summary>
        public int Api;
        public string NeedsLoader = "";
        /// <summary>Why it did not load, in a few words, or null.</summary>
        public string Problem;

        /// <summary>It is to run: it is on, and so is the mod it belongs to.</summary>
        public bool Active { get { return ReplacedBy == null && Enabled && (Parent == null || Parent.Enabled); } }

        /// <summary>It is to be loaded, although it may be switched off.</summary>
        public bool Loads { get { return ReplacedBy == null && (Parent == null ? Enabled : Parent.Enabled && (Enabled || WhenOff.Length > 0)); } }

        const string DisabledFile = "disabled.txt";
        const string PartsFolder = "Parts";

        /// <summary>All mods in the order of their folders. The parts of a mod come right behind it.</summary>
        public static List<ModInfo> Scan(string modsDir)
        {
            List<ModInfo> result = new List<ModInfo>();
            if (!Directory.Exists(modsDir)) return result;

            HashSet<string> disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string list = Path.Combine(modsDir, DisabledFile);
            if (File.Exists(list))
                foreach (string line in File.ReadAllLines(list))
                    if (line.Trim().Length > 0) disabled.Add(line.Trim());

            foreach (string dir in Folders(modsDir))
            {
                ModInfo m = Read(dir, disabled);
                if (m == null) continue;
                result.Add(m);
                string parts = Path.Combine(dir, PartsFolder);
                if (!Directory.Exists(parts)) continue;
                foreach (string partDir in Folders(parts))
                {
                    ModInfo part = Read(partDir, disabled);
                    if (part == null) continue;
                    part.Parent = m;
                    m.Parts.Add(part);
                    result.Add(part);
                }
            }

            // Two copies of a mod at once would do everything twice, so an old one never runs beside the part. The name of the dll
            // finds a copy whose folder was renamed.
            foreach (ModInfo old in result)
            {
                if (old.Parent != null || old.Parts.Count > 0) continue;
                foreach (ModInfo part in result)
                    if (part.Parent != null && (Same(part.Id, old.Id) || Same(Path.GetFileName(part.DllPath), Path.GetFileName(old.DllPath))))
                        old.ReplacedBy = part.Parent;
            }
            return result;
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        static string[] Folders(string dir)
        {
            string[] dirs = Directory.GetDirectories(dir);
            Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            return dirs;
        }

        internal static ModInfo Read(string dir, HashSet<string> disabled)
        {
            string file = Path.Combine(dir, "mod.txt");
            if (!File.Exists(file)) return null;

            ModInfo m = new ModInfo();
            m.Folder = dir;
            m.Id = Path.GetFileName(dir);
            m.Name = m.Id;
            string dll = m.Id + ".dll";
            foreach (string line in File.ReadAllLines(file))
            {
                int eq = line.IndexOf('=');
                if (eq < 1) continue;
                string value = line.Substring(eq + 1).Trim();
                switch (line.Substring(0, eq).Trim().ToLowerInvariant())
                {
                    case "name": m.Name = value; break;
                    case "author": m.Author = value; break;
                    case "version": m.Version = value; break;
                    case "description": m.Description = value; break;
                    case "dll": dll = value; break;
                    case "when off": m.WhenOff = value; break;
                    case "needs": m.Needs = Ids(value); break;
                    case "after": m.After = Ids(value); break;
                    case "needs loader": m.NeedsLoader = value; break;
                    case "api": int.TryParse(value, out m.Api); break;
                }
            }
            m.DllPath = Path.Combine(dir, Path.GetFileName(dll));
            m.Enabled = !disabled.Contains(m.Id);
            return m;
        }

        static string[] Ids(string text)
        {
            List<string> ids = new List<string>();
            foreach (string id in text.Split(',')) if (id.Trim().Length > 0) ids.Add(id.Trim());
            return ids.ToArray();
        }

        /// <summary>The mods to load: by ID, but behind those they need or name in "after". A circle is cut at some place.</summary>
        public static List<ModInfo> LoadOrder(List<ModInfo> all)
        {
            List<ModInfo> rest = new List<ModInfo>(), order = new List<ModInfo>();
            Dictionary<string, ModInfo> byId = new Dictionary<string, ModInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (ModInfo m in all)
                if (m.Loads) { rest.Add(m); byId[m.Id] = m; }
            // Parts and other mods are mixed, so they load in the same order as when each part was a mod.
            rest.Sort(delegate(ModInfo a, ModInfo b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Id, b.Id); });
            HashSet<ModInfo> seen = new HashSet<ModInfo>();
            foreach (ModInfo m in rest) Visit(m, byId, seen, order);
            return order;
        }

        static void Visit(ModInfo m, Dictionary<string, ModInfo> byId, HashSet<ModInfo> seen, List<ModInfo> order)
        {
            if (!seen.Add(m)) return;
            foreach (string[] ids in new[] { m.Needs, m.After })
                foreach (string id in ids)
                {
                    ModInfo first;
                    if (!byId.TryGetValue(id, out first)) continue;
                    Visit(first, byId, seen, order);
                    foreach (ModInfo part in first.Parts) if (part.Loads && part != m) Visit(part, byId, seen, order);
                }
            order.Add(m);
        }

        /// <summary>Mods that are parts of another one now keep their switch, because it is saved by ID.</summary>
        public static void SaveEnabled(string modsDir, IEnumerable<ModInfo> mods)
        {
            List<string> off = new List<string>();
            foreach (ModInfo m in mods) if (!m.Enabled && m.ReplacedBy == null) off.Add(m.Id);
            Directory.CreateDirectory(modsDir);
            File.WriteAllLines(Path.Combine(modsDir, DisabledFile), off.ToArray());
        }
    }
}

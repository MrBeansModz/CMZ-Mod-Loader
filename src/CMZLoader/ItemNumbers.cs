using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DNA.CastleMinerZ;

namespace CMZLoader
{
    /// <summary>
    /// Which number an item name has in the save files. A number is worked out from the name, so it is nearly always the same on every
    /// PC. If two names want the same one, the later one moves up. The list is kept next to the worlds and nothing is ever taken
    /// off it, so a mod that is removed and comes back finds its items again.
    /// </summary>
    static class ItemNumbers
    {
        /// <summary>Below this are the numbers that mods chose themselves, before there were names.</summary>
        internal const int First = 10000;
        const int Count = CustomItems.MaxId - First + 1;
        const string FileName = "mod-items.txt";
        const string Head = "# CMZ Mod Loader: the numbers of the items of all mods. Your worlds need this file. Keep it with them.";

        sealed class Entry { public int Number; public string Name, Shown, Mod; }

        static Dictionary<string, Entry> _names;
        static Dictionary<int, Entry> _numbers;
        static bool _changed, _unreadable;

        /// <summary>For the tests. Null = next to the worlds.</summary>
        internal static string Folder;

        static string FilePath { get { return Path.Combine(Folder ?? GlobalSettings.GetAppDataDirectory(), FileName); } }

        internal static int Of(string name)
        {
            Load();
            Entry e;
            if (_names.TryGetValue(name, out e)) return e.Number;
            int start = (int)(Hash(name) % Count);
            for (int i = 0; i < Count; i++)
            {
                int number = First + (start + i) % Count;
                // Also not one that is in use without being on the list: it belongs to somebody.
                if (_numbers.ContainsKey(number) || CustomItem.Find(number) != null) continue;
                Put(new Entry { Number = number, Name = name, Shown = "", Mod = "" });
                return number;
            }
            throw new InvalidOperationException("There are no item numbers left.");
        }

        internal static bool TryGet(string name, out int number)
        {
            Load();
            Entry e;
            bool found = _names.TryGetValue(name, out e);
            number = found ? e.Number : 0;
            return found;
        }

        /// <summary>Remembers what an item is called, for the time when its mod is off. Also reserves numbers that mods chose themselves.</summary>
        internal static void Note(int number, string shown, ModInfo mod)
        {
            Load();
            string id = mod == null ? "" : mod.Id, name = mod == null ? "" : mod.Name;
            Entry e;
            if (!_numbers.TryGetValue(number, out e)) Put(e = new Entry { Number = number, Name = id + ":#" + number });
            else if (e.Name.IndexOf(":#", StringComparison.Ordinal) >= 0 && e.Name != id + ":#" + number)
            {
                // The number moved to another mod, for example when a mod was renamed.
                _names.Remove(e.Name);
                Put(e = new Entry { Number = number, Name = id + ":#" + number });
            }
            shown = Clean(shown);
            name = Clean(name);
            if (e.Shown == shown && e.Mod == name) return;
            e.Shown = shown;
            e.Mod = name;
            _changed = true;
        }

        /// <summary>The mod that a number was given to by name, or null.</summary>
        internal static string OwnerOf(int number)
        {
            Load();
            Entry e;
            if (!_numbers.TryGetValue(number, out e) || e.Name.IndexOf(":#", StringComparison.Ordinal) >= 0) return null;
            return e.Name.Substring(0, e.Name.IndexOf(':'));
        }

        /// <summary>What to call an item whose mod is off.</summary>
        internal static bool Describe(int number, out string shown, out string mod)
        {
            shown = mod = "";
            try { Load(); } catch (Exception) { return false; }
            Entry e;
            if (!_numbers.TryGetValue(number, out e) || string.IsNullOrEmpty(e.Shown)) return false;
            shown = e.Shown;
            mod = string.IsNullOrEmpty(e.Mod) ? "its mod" : e.Mod;
            return true;
        }

        static readonly object Gate = new object();

        // Items of missing mods are met on the threads that load a world, so the first reading is guarded.
        static void Load()
        {
            if (_names != null) return;
            lock (Gate)
            {
                if (_names != null) return;
                Dictionary<string, Entry> names = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                _numbers = new Dictionary<int, Entry>();
                foreach (string path in new string[] { FilePath, FilePath + ".bak" })
                {
                    try
                    {
                        if (!File.Exists(path)) continue;
                        Read(File.ReadAllLines(path), names, _numbers);
                    }
                    catch (Exception ex)
                    {
                        // Do not write over a list that could not be read.
                        _unreadable = true;
                        Log.Error("The list of item numbers could not be read: " + path, ex);
                    }
                }
                _names = names;
            }
        }

        /// <summary>The first file wins, so the copy only fills in what is missing.</summary>
        static void Read(string[] lines, Dictionary<string, Entry> names, Dictionary<int, Entry> numbers)
        {
            foreach (string line in lines)
            {
                string[] part = line.Split('\t');
                int number;
                if (line.StartsWith("#") || part.Length < 2 || !int.TryParse(part[0], out number)) continue;
                if (number < CustomItems.MinId || number > CustomItems.MaxId || part[1].IndexOf(':') < 0) continue;
                if (numbers.ContainsKey(number) || names.ContainsKey(part[1])) continue;
                Entry e = new Entry { Number = number, Name = part[1], Shown = part.Length > 2 ? part[2] : "", Mod = part.Length > 3 ? part[3] : "" };
                numbers[number] = e;
                names[e.Name] = e;
            }
        }

        // Only while mods load, when no world is open and nobody else reads.
        static void Put(Entry e)
        {
            _numbers[e.Number] = e;
            _names[e.Name] = e;
            _changed = true;
        }

        /// <summary>Called when all mods have loaded, so before any world is opened.</summary>
        internal static void Save()
        {
            if (_names == null || !_changed) return;
            if (_unreadable) { Log.Warn("The list of item numbers is not saved, because the old one could not be read."); return; }
            List<Entry> all = new List<Entry>(_numbers.Values);
            all.Sort(delegate(Entry a, Entry b) { return a.Number.CompareTo(b.Number); });
            StringBuilder text = new StringBuilder(Head + "\r\n");
            foreach (Entry e in all) text.Append(e.Number).Append('\t').Append(e.Name).Append('\t').Append(e.Shown).Append('\t').Append(e.Mod).Append("\r\n");

            string path = FilePath, fresh = path + ".new", old = path + ".bak";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(fresh, text.ToString(), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(fresh, path, old);
            else File.Move(fresh, path);
            _changed = false;
        }

        static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim(); }

        /// <summary>FNV-1a over the name in small letters. It must never change.</summary>
        internal static uint Hash(string name)
        {
            uint h = 2166136261;
            unchecked
            {
                foreach (byte b in Encoding.UTF8.GetBytes(name.ToLowerInvariant())) { h ^= b; h *= 16777619; }
                h ^= h >> 15;
            }
            return h;
        }

        /// <summary>For the tests.</summary>
        internal static void Forget() { _names = null; _numbers = null; _changed = _unreadable = false; }
    }
}

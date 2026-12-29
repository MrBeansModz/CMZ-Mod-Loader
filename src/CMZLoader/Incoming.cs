using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace CMZLoader
{
    /// <summary>
    /// Puts mods that somebody dropped into the Mods folder into their place, Mods\Id. They can come as a zip, or in a folder that a
    /// zip was unpacked to. A mod can also bring others with it, in a folder With. A mod that is there already is only replaced by a
    /// newer version, and what the player made stays: settings.txt and everything in a folder "worlds".
    /// Runs in the launcher, before the game has any of the files open.
    /// </summary>
    public static class Incoming
    {
        const string WithFolder = "With", Done = "Added zips", Unpacking = "~unpacking", Worlds = "worlds";
        const int MaxDepth = 3;
        const long MaxSize = 1L << 30;

        /// <summary>There is something to put into its place.</summary>
        public static bool Waiting(string modsDir)
        {
            try
            {
                if (!Directory.Exists(modsDir)) return false;
                if (Directory.GetFiles(modsDir, "*.zip").Length > 0) return true;
                foreach (string dir in Directory.GetDirectories(modsDir))
                {
                    if (IsMod(dir)) { if (Directory.Exists(Path.Combine(dir, WithFolder))) return true; }
                    else
                        foreach (string mod in ModsIn(dir))
                            if (IsNewer(mod, Path.Combine(modsDir, Path.GetFileName(mod)))) return true;
                }
            }
            catch (Exception) { /* a folder that cannot be read has nothing for us */ }
            return false;
        }

        /// <summary>Returns lines for the player: what was added, and what could not be.</summary>
        public static List<string> Install(string modsDir)
        {
            List<string> notes = new List<string>();
            if (!Directory.Exists(modsDir)) return notes;
            string temp = Path.Combine(modsDir, Unpacking);
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
            catch (Exception ex) { notes.Add("Could not clear " + Unpacking + ": " + ex.Message); return notes; }

            foreach (string zip in Directory.GetFiles(modsDir, "*.zip"))
            {
                string name = Path.GetFileName(zip);
                try
                {
                    string dir = Path.Combine(temp, Path.GetFileNameWithoutExtension(zip));
                    Unpack(zip, dir);
                    List<string> mods = ModsIn(dir);
                    if (mods.Count == 0) { notes.Add("There is no mod in " + name); continue; }
                    foreach (string mod in mods) Place(mod, IdOf(mod, mod == dir), modsDir, notes, true);
                    string done = Path.Combine(modsDir, Done);
                    Directory.CreateDirectory(done);
                    File.Delete(Path.Combine(done, name));
                    File.Move(zip, Path.Combine(done, name));
                }
                catch (Exception ex) { notes.Add(name + " could not be added: " + ex.Message); }
            }
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
            catch (Exception) { /* next time */ }

            foreach (string dir in Directory.GetDirectories(modsDir))
            {
                if (IsMod(dir)) continue;
                foreach (string mod in ModsIn(dir)) TryPlace(mod, Path.GetFileName(mod), modsDir, notes, true);
                RemoveEmpty(dir);
            }
            foreach (string dir in Directory.GetDirectories(modsDir))
            {
                string with = Path.Combine(dir, WithFolder);
                if (!IsMod(dir) || !Directory.Exists(with)) continue;
                foreach (string mod in Directory.GetDirectories(with))
                {
                    if (!IsMod(mod) || !TryPlace(mod, Path.GetFileName(mod), modsDir, notes, false)) continue;
                    // The same version or a newer one is there, so this copy is of no use.
                    try { if (Directory.Exists(mod)) Directory.Delete(mod, true); }
                    catch (Exception) { /* next time */ }
                }
                RemoveEmpty(with);
            }
            return notes;
        }

        // ---- finding ----

        static bool IsMod(string dir) { return File.Exists(Path.Combine(dir, "mod.txt")); }

        /// <summary>The mods in a folder, or in the folders in it. A whole copy of the launcher is left alone: it has its own Mods.</summary>
        static List<string> ModsIn(string dir)
        {
            List<string> found = new List<string>();
            string name = Path.GetFileName(dir);
            if (name != Done && name != Unpacking) Find(dir, 0, found);
            return found;
        }

        static void Find(string dir, int depth, List<string> found)
        {
            if (IsMod(dir)) { found.Add(dir); return; }
            if (depth == MaxDepth || File.Exists(Path.Combine(dir, "CMZLoader.dll"))) return;
            foreach (string sub in Directory.GetDirectories(dir)) Find(sub, depth + 1, found);
        }

        /// <summary>The name of the folder. For a zip without a folder in it, the name of the dll.</summary>
        static string IdOf(string mod, bool noFolder)
        {
            if (!noFolder) return Path.GetFileName(mod);
            string[] dlls = Directory.GetFiles(mod, "*.dll");
            return Path.GetFileNameWithoutExtension(dlls.Length == 1 ? dlls[0] : mod);
        }

        static ModInfo Read(string dir) { return ModInfo.Read(dir, new HashSet<string>()); }

        static bool IsNewer(string mod, string there)
        {
            return !Directory.Exists(there) || !IsMod(there) || Compare(Read(mod).Version, Read(there).Version) > 0;
        }

        /// <summary>Above 0 if a is newer. Text that is no version counts as the oldest.</summary>
        internal static int Compare(string a, string b)
        {
            Version x = LoaderInfo.ToVersion(a), y = LoaderInfo.ToVersion(b);
            return x.CompareTo(y);
        }

        // ---- placing ----

        static bool TryPlace(string mod, string id, string modsDir, List<string> notes, bool tell)
        {
            try { Place(mod, id, modsDir, notes, tell); return true; }
            catch (Exception ex) { notes.Add(Path.GetFileName(mod) + " could not be added: " + ex.Message); return false; }
        }

        static void Place(string mod, string id, string modsDir, List<string> notes, bool tell)
        {
            string there = Path.Combine(modsDir, id);
            ModInfo info = Read(mod);
            if (!Directory.Exists(there))
            {
                Directory.Move(mod, there);
                notes.Add("Added " + info.Name + " " + info.Version);
                return;
            }
            if (!IsNewer(mod, there))
            {
                ModInfo old = Read(there);
                if (tell && Compare(info.Version, old.Version) < 0) notes.Add(info.Name + " " + info.Version + " is older than yours, so it was not used");
                return;
            }
            foreach (string dll in Directory.GetFiles(there, "*.dll", SearchOption.AllDirectories))
                using (File.Open(dll, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }      // throws while the game has it open
            // mod.txt with the new version comes last, so if this breaks off, it starts again next time.
            MoveOver(mod, there, true);
            string last = Path.Combine(there, "mod.txt");
            File.Copy(Path.Combine(mod, "mod.txt"), last, true);
            File.Delete(Path.Combine(mod, "mod.txt"));
            RemoveEmpty(mod);
            notes.Add("Updated " + info.Name + " to " + info.Version);
        }

        static void MoveOver(string from, string to, bool top)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                string name = Path.GetFileName(file), target = Path.Combine(to, name);
                if (top && Same(name, "mod.txt")) continue;
                if (File.Exists(target) && Same(name, "settings.txt")) continue;
                File.Copy(file, target, true);
                File.Delete(file);
            }
            foreach (string dir in Directory.GetDirectories(from))
            {
                string target = Path.Combine(to, Path.GetFileName(dir));
                if (Same(Path.GetFileName(dir), Worlds) && Directory.Exists(target)) continue;
                MoveOver(dir, target, false);
            }
        }

        /// <summary>Removes folders with nothing in them. Files that were not needed stay where they are.</summary>
        static void RemoveEmpty(string dir)
        {
            try
            {
                foreach (string sub in Directory.GetDirectories(dir)) RemoveEmpty(sub);
                if (Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
            }
            catch (Exception) { /* an empty folder does no harm */ }
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        // ---- zips ----

        /// <summary>.NET 4.0 can unpack the data of a zip, but not read its list of files.</summary>
        static void Unpack(string zip, string to)
        {
            Directory.CreateDirectory(to);
            string root = Path.GetFullPath(to) + Path.DirectorySeparatorChar;
            using (FileStream s = File.OpenRead(zip))
            using (BinaryReader r = new BinaryReader(s))
            {
                long end = -1;
                for (long at = s.Length - 22; at >= 0 && at >= s.Length - 22 - 65535 && end < 0; at--)
                {
                    s.Position = at;
                    if (r.ReadUInt32() == 0x06054b50) end = at;
                }
                if (end < 0) throw new InvalidDataException("it is damaged, or not a zip");
                s.Position = end + 10;
                int count = r.ReadUInt16();
                r.ReadUInt32();
                long next = r.ReadUInt32(), size = 0;
                for (int i = 0; i < count; i++)
                {
                    s.Position = next;
                    if (r.ReadUInt32() != 0x02014b50) throw new InvalidDataException("its list of files is damaged");
                    s.Position = next + 8;
                    int flags = r.ReadUInt16(), method = r.ReadUInt16();
                    s.Position = next + 20;
                    long packed = r.ReadUInt32(), full = r.ReadUInt32();
                    int nameLength = r.ReadUInt16(), extra = r.ReadUInt16(), comment = r.ReadUInt16();
                    s.Position = next + 42;
                    long header = r.ReadUInt32();
                    string name = ((flags & 0x800) != 0 ? Encoding.UTF8 : Encoding.Default).GetString(r.ReadBytes(nameLength)).Replace('\\', '/');
                    next += 46 + nameLength + extra + comment;

                    if ((flags & 1) != 0) throw new InvalidDataException("it has a password");
                    if (method != 0 && method != 8 || packed == uint.MaxValue || header == uint.MaxValue) throw new InvalidDataException("this kind of zip has to be unpacked by hand");
                    size += full;
                    if (size > MaxSize) throw new InvalidDataException("it is too large");
                    // A bad zip could name a place outside of its folder.
                    string target = Path.GetFullPath(Path.Combine(to, name.Replace('/', Path.DirectorySeparatorChar)));
                    if (name.IndexOf(':') >= 0 || !(target + Path.DirectorySeparatorChar).StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("it has a file with a wrong path");
                    if (name.EndsWith("/")) { Directory.CreateDirectory(target); continue; }

                    s.Position = header + 26;
                    int skip = r.ReadUInt16() + r.ReadUInt16();
                    s.Position = header + 30 + skip;
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using (FileStream o = File.Create(target))
                    {
                        if (method == 0) Copy(s, o, full);
                        else using (DeflateStream d = new DeflateStream(s, CompressionMode.Decompress, true)) Copy(d, o, full);
                    }
                }
            }
        }

        static void Copy(Stream from, Stream to, long count)
        {
            byte[] buffer = new byte[65536];
            while (count > 0)
            {
                int n = from.Read(buffer, 0, (int)Math.Min(buffer.Length, count));
                if (n <= 0) throw new InvalidDataException("it is damaged");
                to.Write(buffer, 0, n);
                count -= n;
            }
        }
    }
}

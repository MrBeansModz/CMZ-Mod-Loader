using System;
using System.Collections.Generic;
using System.IO;
using CMZLoader;
using DNA;

namespace MysticalFarming
{
    /// <summary>The crops and accelerators of one world, as kept in its file.</summary>
    public class CropState
    {
        public string FilePath;
        public double PlaySeconds;
        public bool Dirty;
        public readonly Dictionary<IntVector3, Crop> Crops = new Dictionary<IntVector3, Crop>(BlockComparer.One);
        public readonly Dictionary<IntVector3, Boost> Boosts = new Dictionary<IntVector3, Boost>(BlockComparer.One);
        public readonly Dictionary<IntVector3, Farmland> Farmland = new Dictionary<IntVector3, Farmland>(BlockComparer.One);
        /// <summary>These are in a file of their own (see CruxStore).</summary>
        public readonly Dictionary<IntVector3, BuriedCrux> Cruxes = new Dictionary<IntVector3, BuriedCrux>(BlockComparer.One);
        public string CruxPath;
        public bool CruxesDirty;
    }

    /// <summary>
    /// Reads and writes crop files: magic, version, payload length, payload, CRC32 of everything before it.
    /// A damaged file is renamed, never overwritten, and the previous save (.bak) is used instead.
    /// </summary>
    public static class CropStore
    {
        const int Magic = 0x434D5A46;
        const int Version = 3;      // 2 added the accelerators after the crops, 3 the farmland after those
        const int HeaderSize = 12;
        const int CropSize = 24;    // 3 ints, 1 int crop index, 1 double age
        const int BoostSize = 13;   // 3 ints, 1 byte count; then 1 byte tier for each accelerator
        const int FarmlandSize = 13;    // 3 ints, 1 byte tier

        /// <summary>The file comes from a newer version of the mod: readable by that version, so hands off.</summary>
        class NewerFileException : Exception
        {
            public NewerFileException() : base("The crop file was made by a newer version of this mod.") { }
        }

        /// <summary>Null means the file could not be handled safely, so farming must stay off and nothing may be saved.</summary>
        public static CropState Load(string path)
        {
            try
            {
                CropState s = TryRead(path);
                if (s == null)
                {
                    s = TryRead(path + ".bak");
                    if (s != null) Log.Warn("[MysticalFarming] Using the previous crop save.");
                }
                if (s == null) s = new CropState();
                s.FilePath = path;
                return s;
            }
            catch (Exception ex)
            {
                Log.Error("[MysticalFarming] Farming is off in this world, because its crop file could not be read. The file was left as it is: " + path, ex);
                return null;
            }
        }

        /// <summary>Null if the file is missing or damaged; a damaged file has then been renamed. Other failures throw.</summary>
        static CropState TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] data = File.ReadAllBytes(path);
            try
            {
                return Deserialize(data);
            }
            catch (InvalidDataException ex)
            {
                Log.Error("[MysticalFarming] A crop file is damaged and was set aside: " + path, ex);
                MoveAside(path, "damaged");
                return null;
            }
        }

        public static void Save(CropState s) { WriteSafely(s.FilePath, Serialize(s)); }

        /// <summary>The old file is kept as .bak, and there is a complete file at every moment.</summary>
        internal static void WriteSafely(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (FileStream f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                f.Write(data, 0, data.Length);
                f.Flush(true);
            }
            KeepFuller(path, data.Length);
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak", true);
            else File.Move(temp, path);
        }

        /// <summary>Before a file is replaced by one of less than half its size, a copy stays as .kept. Nothing reads it: it is there to be put
        /// back by hand. A fuller copy from the last week is left alone, so that a loss in several steps does not wear it down.</summary>
        static void KeepFuller(string path, int newLength)
        {
            try
            {
                FileInfo old = new FileInfo(path), kept = new FileInfo(path + ".kept");
                if (!old.Exists || old.Length < 250 || newLength >= old.Length / 2) return;
                if (kept.Exists && kept.Length >= old.Length && DateTime.UtcNow - kept.LastWriteTimeUtc < TimeSpan.FromDays(7)) return;
                old.CopyTo(kept.FullName, true);
            }
            catch (Exception ex) { Log.Warn("[MysticalFarming] No copy of the fuller file could be made: " + ex.Message); }
        }

        /// <summary>Renames a world's files so they no longer apply but can still be recovered.</summary>
        public static void SetAside(string path, string reason, bool backupToo = true)
        {
            if (File.Exists(path)) MoveAside(path, reason);
            if (backupToo && File.Exists(path + ".bak")) MoveAside(path + ".bak", reason);
            if (backupToo && File.Exists(path + ".kept")) MoveAside(path + ".kept", reason);
        }

        static void MoveAside(string path, string reason)
        {
            string target = path + "." + reason + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string unique = target;
            for (int i = 2; File.Exists(unique); i++) unique = target + "-" + i;
            File.Move(path, unique);
        }

        public static byte[] Serialize(CropState s)
        {
            int boostBytes = 4;
            foreach (Boost b in s.Boosts.Values) boostBytes += BoostSize + b.Tiers.Count;

            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m);
            w.Write(Magic);
            w.Write(Version);
            w.Write(12 + s.Crops.Count * CropSize + boostBytes + 4 + s.Farmland.Count * FarmlandSize);
            w.Write(s.PlaySeconds);
            w.Write(s.Crops.Count);
            foreach (KeyValuePair<IntVector3, Crop> kv in s.Crops)
            {
                w.Write(kv.Key.X);
                w.Write(kv.Key.Y);
                w.Write(kv.Key.Z);
                w.Write(kv.Value.Def.Index);
                w.Write(kv.Value.Age);
            }
            w.Write(s.Boosts.Count);
            foreach (KeyValuePair<IntVector3, Boost> kv in s.Boosts)
            {
                w.Write(kv.Key.X);
                w.Write(kv.Key.Y);
                w.Write(kv.Key.Z);
                w.Write((byte)kv.Value.Tiers.Count);
                foreach (int tier in kv.Value.Tiers) w.Write((byte)tier);
            }
            w.Write(s.Farmland.Count);
            foreach (KeyValuePair<IntVector3, Farmland> kv in s.Farmland)
            {
                w.Write(kv.Key.X);
                w.Write(kv.Key.Y);
                w.Write(kv.Key.Z);
                w.Write((byte)kv.Value.Tier);
            }
            w.Flush();
            w.Write(Crc32(m.GetBuffer(), (int)m.Length));
            w.Flush();
            return m.ToArray();
        }

        public static CropState Deserialize(byte[] data)
        {
            if (data.Length < HeaderSize + 4) throw new InvalidDataException("The file is too short.");
            if (Crc32(data, data.Length - 4) != BitConverter.ToUInt32(data, data.Length - 4))
                throw new InvalidDataException("The checksum does not match.");

            BinaryReader r = new BinaryReader(new MemoryStream(data));
            if (r.ReadInt32() != Magic) throw new InvalidDataException("This is not a crop file.");
            int version = r.ReadInt32();
            if (version > Version) throw new NewerFileException();
            int length = r.ReadInt32();
            if (length != data.Length - HeaderSize - 4) throw new InvalidDataException("The length does not match.");

            if (length < 12) throw new InvalidDataException("The file is too short.");

            CropState s = new CropState();
            s.PlaySeconds = r.ReadDouble();
            int count = r.ReadInt32();
            long left = length - 12 - (long)count * CropSize;   // what follows the crops
            if (count < 0 || left < 0 || (version == 1 && left > 0)) throw new InvalidDataException("The crop count does not match.");
            for (int i = 0; i < count; i++)
            {
                int x = r.ReadInt32(), y = r.ReadInt32(), z = r.ReadInt32();
                int index = r.ReadInt32();
                double age = r.ReadDouble();
                if (index < 0) throw new InvalidDataException("Unknown crop " + index + ".");
                if (Farm.CropAt(index) == null) throw new NewerFileException();

                Crop crop = new Crop();
                crop.Def = Farm.CropAt(index);
                crop.Restore(age >= 0 ? age : 0);      // also turns NaN into 0
                s.Crops[new IntVector3(x, y, z)] = crop;
            }
            if (version >= 2) left = ReadBoosts(r, s, left);
            if (version >= 3) left = ReadFarmland(r, s, left);
            if (left != 0) throw new InvalidDataException("The length does not match.");
            return s;
        }

        /// <summary>These return how many bytes are left after them.</summary>
        static long ReadFarmland(BinaryReader r, CropState s, long left)
        {
            if ((left -= 4) < 0) throw new InvalidDataException("The farmland is missing.");
            int count = r.ReadInt32();
            if (count < 0 || (left -= (long)count * FarmlandSize) < 0) throw new InvalidDataException("The farmland count does not match.");
            for (int i = 0; i < count; i++)
            {
                IntVector3 soil = new IntVector3(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                int tier = r.ReadByte();
                if (tier >= Art.Farmland.Length) throw new NewerFileException();
                s.Farmland[soil] = new Farmland { Tier = tier };
            }
            return left;
        }

        static long ReadBoosts(BinaryReader r, CropState s, long left)
        {
            if ((left -= 4) < 0) throw new InvalidDataException("The accelerators are missing.");
            int count = r.ReadInt32();
            if (count < 0) throw new InvalidDataException("The accelerator count does not match.");
            for (int i = 0; i < count; i++)
            {
                if ((left -= BoostSize) < 0) throw new InvalidDataException("The accelerators are cut off.");
                int x = r.ReadInt32(), y = r.ReadInt32(), z = r.ReadInt32();
                int tiers = r.ReadByte();
                if ((left -= tiers) < 0) throw new InvalidDataException("The accelerators are cut off.");
                if (tiers == 0) continue;

                // More than Farm.MaxAccelerators is fine: the limit may have been lowered since.
                Boost boost = new Boost();
                for (int k = 0; k < tiers; k++)
                {
                    int tier = r.ReadByte();
                    if (tier >= Farm.AcceleratorSpeed.Length) throw new NewerFileException();
                    boost.Add(tier);
                }
                IntVector3 soil = new IntVector3(x, y, z);
                s.Boosts[soil] = boost;
                Crop crop;
                if (s.Crops.TryGetValue(soil, out crop)) crop.Boost = boost;
            }
            return left;
        }

        internal static uint Crc32(byte[] data, int length)
        {
            uint crc = 0xFFFFFFFF;
            for (int i = 0; i < length; i++)
            {
                crc ^= data[i];
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
            return ~crc;
        }
    }
}

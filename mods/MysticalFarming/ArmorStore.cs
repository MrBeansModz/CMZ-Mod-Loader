using System;
using System.IO;
using CMZLoader;

namespace MysticalFarming
{
    /// <summary>What was worn when a certain inventory was saved.</summary>
    public sealed class ArmorRecord
    {
        public readonly uint Inventory;     // checksum of that inventory
        public readonly int[] Worn;         // item IDs by slot, 0 = nothing

        public ArmorRecord(uint inventory, int[] worn) { Inventory = inventory; Worn = worn; }

        public bool SameArmor(ArmorRecord other)
        {
            for (int i = 0; i < Worn.Length; i++) if (Worn[i] != other.Worn[i]) return false;
            return true;
        }
    }

    /// <summary>
    /// Reads and writes armor files: magic, version, record count, records (newest first), CRC32 of everything
    /// before it. Version 1 had no augments, version 2 one for each piece. A damaged file is renamed, never overwritten, and the previous save (.bak) is used instead.
    /// </summary>
    public static class ArmorStore
    {
        const int Magic = 0x414D5A43;
        const int Version = 3;
        const int Pieces = Armor.Pieces, Slots = Armor.Slots;
        const int HeaderSize = 12, MaxRecords = 2;

        class NewerFileException : Exception
        {
            public NewerFileException() : base("The armor file was made by a newer version of this mod.") { }
        }

        /// <summary>Always at least one record. Null means the file could not be handled safely, so armor must stay off.</summary>
        public static ArmorRecord[] Load(string path)
        {
            try
            {
                ArmorRecord[] r = TryRead(path);
                if (r == null)
                {
                    r = TryRead(path + ".bak");
                    if (r != null) Log.Warn("[MysticalFarming] Using the previous armor save.");
                }
                return r ?? new ArmorRecord[] { new ArmorRecord(0, new int[Slots]) };
            }
            catch (Exception ex)
            {
                Log.Error("[MysticalFarming] Armor is off in this world, because its file could not be read. The file was left as it is: " + path, ex);
                return null;
            }
        }

        /// <summary>The record saved with this inventory, or the newest if neither matches.</summary>
        public static ArmorRecord Choose(ArmorRecord[] records, uint inventory)
        {
            foreach (ArmorRecord r in records) if (r.Inventory == inventory) return r;
            return records[0];
        }

        /// <summary>Null if the file is missing or damaged; a damaged file has then been renamed. Other failures throw.</summary>
        static ArmorRecord[] TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] data = File.ReadAllBytes(path);
            try { return Deserialize(data); }
            catch (InvalidDataException ex)
            {
                Log.Error("[MysticalFarming] An armor file is damaged and was set aside: " + path, ex);
                string target = path + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), unique = target;
                for (int i = 2; File.Exists(unique); i++) unique = target + "-" + i;
                File.Move(path, unique);
                return null;
            }
        }

        public static void Save(string path, params ArmorRecord[] records)
        {
            byte[] data = Serialize(records);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (FileStream f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                f.Write(data, 0, data.Length);
                f.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak", true);
            else File.Move(temp, path);
        }

        public static byte[] Serialize(params ArmorRecord[] records)
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m);
            w.Write(Magic);
            w.Write(Version);
            w.Write(records.Length);
            foreach (ArmorRecord r in records)
            {
                w.Write(r.Inventory);
                foreach (int id in r.Worn) w.Write(id);
            }
            w.Flush();
            w.Write(Crc32(m.GetBuffer(), (int)m.Length));
            w.Flush();
            return m.ToArray();
        }

        public static ArmorRecord[] Deserialize(byte[] data)
        {
            if (data.Length < HeaderSize + 4) throw new InvalidDataException("The file is too short.");
            if (Crc32(data, data.Length - 4) != BitConverter.ToUInt32(data, data.Length - 4))
                throw new InvalidDataException("The checksum does not match.");

            BinaryReader r = new BinaryReader(new MemoryStream(data));
            if (r.ReadInt32() != Magic) throw new InvalidDataException("This is not an armor file.");
            int version = r.ReadInt32();
            if (version > Version) throw new NewerFileException();
            if (version < 1) throw new InvalidDataException("There is no such version.");
            int slots = Math.Min(version, 3) * Pieces;
            int count = r.ReadInt32();
            if (count < 1 || count > MaxRecords || data.Length != HeaderSize + count * (4 + 4 * slots) + 4)
                throw new InvalidDataException("The length does not match.");

            ArmorRecord[] records = new ArmorRecord[count];
            for (int i = 0; i < count; i++)
            {
                uint inventory = r.ReadUInt32();
                int[] worn = new int[Slots];
                for (int p = 0; p < slots; p++)
                {
                    int id = worn[p] = r.ReadInt32();
                    if (id == 0) continue;
                    if (p >= Pieces)
                    {
                        if (id < Farm.FirstAugmentId) throw new InvalidDataException("Item " + id + " is not an augment.");
                        if (!Augments.IsAugment(id)) throw new NewerFileException();
                        continue;
                    }
                    if (id < Farm.FirstArmorId || (id - Farm.FirstArmorId) % Pieces != p) throw new InvalidDataException("Item " + id + " is in the wrong slot.");
                    if (!Armor.IsArmor(id)) throw new NewerFileException();
                }
                records[i] = new ArmorRecord(inventory, worn);
            }
            return records;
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

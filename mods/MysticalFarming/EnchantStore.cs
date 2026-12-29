using System;
using System.IO;
using CMZLoader;

namespace MysticalFarming
{
    /// <summary>The enchantments that belong to a certain saved inventory.</summary>
    sealed class EnchantRecord
    {
        public readonly uint Inventory;     // checksum of that inventory
        public readonly byte[] Levels;      // see Enchanting.Place

        public EnchantRecord(uint inventory, byte[] levels) { Inventory = inventory; Levels = levels; }

        public bool SameLevels(EnchantRecord other)
        {
            for (int i = 0; i < Levels.Length; i++) if (Levels[i] != other.Levels[i]) return false;
            return true;
        }
    }

    /// <summary>
    /// The file of the enchantments: magic, version, number of records, records (newest first), CRC32 of everything before it. A record is the
    /// checksum of an inventory, a count, and that many times tool, enchantment and level. Damaged files are set aside, newer ones are refused.
    /// </summary>
    static class EnchantStore
    {
        const int Magic = 0x454D5A43, Version = 1, HeaderSize = 12, MaxRecords = 2;

        class NewerFileException : Exception
        {
            public NewerFileException() : base("The enchantment file was made by a newer version of this mod.") { }
        }

        /// <summary>Always at least one record. Null means the file could not be handled safely, so enchantments stay off and nothing may be saved.</summary>
        internal static EnchantRecord[] Load(string path)
        {
            try { return TryRead(path) ?? TryRead(path + ".bak") ?? new[] { new EnchantRecord(0, new byte[Enchanting.Size]) }; }
            catch (Exception ex)
            {
                Log.Error("[MysticalFarming] Enchantments are off in this world, because their file could not be read. The file was left as it is: " + path, ex);
                return null;
            }
        }

        /// <summary>The record saved with this inventory, or the newest if none matches.</summary>
        internal static EnchantRecord Choose(EnchantRecord[] records, uint inventory)
        {
            foreach (EnchantRecord r in records) if (r.Inventory == inventory) return r;
            return records[0];
        }

        static EnchantRecord[] TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] data = File.ReadAllBytes(path);
            try { return Deserialize(data); }
            catch (InvalidDataException ex)
            {
                Log.Error("[MysticalFarming] An enchantment file is damaged and was set aside: " + path, ex);
                CropStore.SetAside(path, "damaged", false);
                return null;
            }
        }

        internal static void Save(string path, params EnchantRecord[] records) { CropStore.WriteSafely(path, Serialize(records)); }

        internal static byte[] Serialize(params EnchantRecord[] records)
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m);
            w.Write(Magic); w.Write(Version); w.Write(records.Length);
            foreach (EnchantRecord r in records)
            {
                w.Write(r.Inventory);
                int count = 0;
                foreach (byte level in r.Levels) if (level > 0) count++;
                w.Write((ushort)count);
                for (int i = 0; i < r.Levels.Length; i++)
                {
                    if (r.Levels[i] == 0) continue;
                    w.Write((byte)(i / Enchanting.Kinds)); w.Write((byte)(i % Enchanting.Kinds)); w.Write(r.Levels[i]);
                }
            }
            w.Flush();
            w.Write(CropStore.Crc32(m.GetBuffer(), (int)m.Length));
            w.Flush();
            return m.ToArray();
        }

        internal static EnchantRecord[] Deserialize(byte[] data)
        {
            if (data.Length < HeaderSize + 4) throw new InvalidDataException("The file is too short.");
            if (CropStore.Crc32(data, data.Length - 4) != BitConverter.ToUInt32(data, data.Length - 4)) throw new InvalidDataException("The checksum does not match.");
            BinaryReader r = new BinaryReader(new MemoryStream(data, 0, data.Length - 4));
            if (r.ReadInt32() != Magic) throw new InvalidDataException("This is not an enchantment file.");
            int version = r.ReadInt32();
            if (version > Version) throw new NewerFileException();
            if (version < 1) throw new InvalidDataException("There is no such version.");
            int count = r.ReadInt32();
            if (count < 1 || count > MaxRecords) throw new InvalidDataException("The number of records does not match.");
            EnchantRecord[] records = new EnchantRecord[count];
            try
            {
                for (int i = 0; i < count; i++)
                {
                    uint inventory = r.ReadUInt32();
                    byte[] levels = new byte[Enchanting.Size];
                    for (int left = r.ReadUInt16(); left > 0; left--)
                    {
                        int gear = r.ReadByte(), kind = r.ReadByte(), level = r.ReadByte();
                        if (gear == 0 || kind == 0 || level == 0) throw new InvalidDataException("There is no such enchantment.");
                        if (gear >= Enchanting.Gears || kind >= Enchanting.Kinds) throw new NewerFileException();
                        EnchantDef d = Enchanting.Find((EnchantKind)kind);
                        if (d == null || level > d.Levels) throw new NewerFileException();
                        levels[Enchanting.Place((EnchantGear)gear, (EnchantKind)kind)] = (byte)level;
                    }
                    records[i] = new EnchantRecord(inventory, levels);
                }
            }
            catch (EndOfStreamException) { throw new InvalidDataException("The file is cut off."); }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("The length does not match.");
            return records;
        }
    }
}

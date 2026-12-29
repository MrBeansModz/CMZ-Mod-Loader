using System;
using System.Collections.Generic;
using System.IO;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>A crux under one block of soil. The star crop above it grows only while the right one is there.</summary>
    public class BuriedCrux : Rooted
    {
        public int ItemId;
    }

    public static partial class CropField
    {
        static readonly Dictionary<IntVector3, BuriedCrux> NoCruxes = new Dictionary<IntVector3, BuriedCrux>();

        internal static Dictionary<IntVector3, BuriedCrux> AllCruxes
        {
            get { CropState s = _state; return s == null ? NoCruxes : s.Cruxes; }
        }

        /// <summary>The crux under a block that is still soil, or null.</summary>
        internal static BuriedCrux GetCrux(IntVector3 soil)
        {
            BuriedCrux crux;
            CropState s = _state;
            return s != null && s.Cruxes.TryGetValue(soil, out crux) && IsSoil(BlockTerrain.Instance.GetBlockWithChanges(soil)) ? crux : null;
        }

        /// <summary>Whether the only thing missing for this crop is its crux.</summary>
        internal static bool LacksCrux(IntVector3 soil, CropDef def)
        {
            if (def.Crux == 0 || FarmlandTier(soil) != def.Tier - 1 || Get(soil) != null || !IsLoaded(soil) || !IsLoaded(Above(soil)) || !SoilAndCellAreGood(soil)) return false;
            BuriedCrux crux = GetCrux(soil);
            return crux == null || crux.ItemId != def.Crux;
        }

        /// <summary>One crux fits under one block. Does not touch inventory.</summary>
        internal static bool TryBuryCrux(IntVector3 soil, int itemId)
        {
            CropState s = _state;
            if (s == null || s.Cruxes.ContainsKey(soil) || !IsLoaded(soil) || !IsSoil(BlockTerrain.Instance.GetBlockWithChanges(soil))) return false;
            SetCrux(s, soil, new BuriedCrux { ItemId = itemId });
            return true;
        }

        /// <summary>Does not touch inventory. False if there is none.</summary>
        internal static bool TryDigOutCrux(IntVector3 soil)
        {
            if (GetCrux(soil) == null) return false;
            SetCrux(_state, soil, null);
            return true;
        }

        static void SetCrux(CropState s, IntVector3 soil, BuriedCrux crux)
        {
            if (crux == null) s.Cruxes.Remove(soil);
            else s.Cruxes[soil] = crux;
            Crop crop;
            if (s.Crops.TryGetValue(soil, out crop)) crop.Crux = crux;
            s.CruxesDirty = s.Dirty = true;
        }

        /// <summary>The soil is gone: gives the crux back. Far from the player it waits, like the accelerators.</summary>
        static void Uproot(CropState s, IntVector3 soil)
        {
            BuriedCrux crux;
            if (!s.Cruxes.TryGetValue(soil, out crux)) return;
            crux.Dug = true;
            if (TooFarToDrop(soil)) return;
            Farm.Guard("Crux", delegate
            {
                InventoryItem item = Gameplay.Make(crux.ItemId, 1);     // made first: if that fails, it stays
                SetCrux(s, soil, null);
                Gameplay.Drop(item, soil);
            });
        }
    }

    public static partial class Gameplay
    {
        /// <summary>Left click with a crux. True if buried; the caller consumes one.</summary>
        internal static bool UseCrux(InGameHUD hud, int itemId)
        {
            if (FarmingIsOff() || !MayUse(hud)) return false;
            IntVector3 soil;
            if (!FindSoil(hud, out soil)) return false;
            if (!CropField.TryBuryCrux(soil, itemId))
            {
                if (CropField.GetCrux(soil) != null) Console.WriteLine("There is a crux under this block already.");
                return false;
            }
            Play("Place");
            return true;
        }

        static bool RefusesFertilizer(IntVector3 soil)
        {
            Crop crop = CropField.Get(soil);
            if (crop == null || crop.Def.Crux == 0) return false;
            Console.WriteLine("Fertilizer does nothing for a crop of this kind.");
            return true;
        }

        static bool HoldsCrux(InGameHUD hud)
        {
            InventoryItem held = hud.ActiveInventoryItem;
            int id = held == null ? 0 : (int)held.ItemClass.ID;
            return id == Insanium.InfernalCruxId || id == Insanium.DragonCruxId;
        }

        static bool LooksAtCrux(InGameHUD hud, out IntVector3 soil)
        {
            if (FindCrop(hud, out soil)) return CropField.GetCrux(soil) != null;
            ConstructionProbeClass probe = hud.ConstructionProbe;
            soil = probe._worldIndex;
            return probe._collides && !probe.HitZombie && !probe.HitPlayer && CropField.GetCrux(soil) != null;
        }

        static void TakeCrux(InGameHUD hud, IntVector3 soil)
        {
            BuriedCrux crux = CropField.GetCrux(soil);
            if (crux == null || InventoryIsFinal(hud) || hud.LocalPlayer.Dead) return;
            InventoryItem item = Make(crux.ItemId, 1);      // made first: if that fails, the crux stays in the ground
            if (!CropField.TryDigOutCrux(soil)) return;
            hud.PlayerInventory.AddInventoryItem(item, false);  // drops it at the player's feet if there is no room
            Play("Place");
        }
    }

    partial class CropRenderer
    {
        static readonly ShapeBuffer[] _cruxes = new ShapeBuffer[4];

        /// <summary>Crystals that stick out of the soil above a crux. They glow like the marks of the accelerators.</summary>
        void AddCruxes(BoundingFrustum frustum, Vector3 eye)
        {
            foreach (KeyValuePair<IntVector3, BuriedCrux> kv in CropField.AllCruxes)
            {
                Vector3 cell;
                bool far;
                if (kv.Value.BadChecks > 0 || !InView(kv.Key, frustum, eye, out cell, out far)) continue;
                CropDef crop = Array.Find(Farm.Crops, delegate(CropDef c) { return c.Crux == kv.Value.ItemId; });
                if (crop == null) continue;
                int i = (kv.Value.ItemId == Insanium.InfernalCruxId ? 0 : 2) + (far ? 1 : 0);
                Item item = new Item();
                item.World = Matrix.CreateTranslation(cell + new Vector3(0.5f, 0, 0.5f));
                item.Shape = _cruxes[i] ?? (_cruxes[i] = Buffer(Plants.CruxCrystals(crop.Color, far)));
                item.Texture = Art.PlantSkin;
                item.Light = Vector3.One;
                _crops.Add(item);
            }
        }
    }

    /// <summary>
    /// The cruxes of a world, in a file beside the one of the crops and written right after it: magic, version, payload length, payload,
    /// CRC32 of everything before it. Worlds without a crux have no such file.
    /// </summary>
    static class CruxStore
    {
        const int Magic = 0x58435A46, Version = 1, HeaderSize = 12, EntrySize = 13;     // 3 ints, 1 byte kind

        /// <summary>The kinds as written to files: never renumber.</summary>
        static readonly int[] Kinds = { Insanium.InfernalCruxId, Insanium.DragonCruxId };

        class NewerFileException : Exception
        {
            public NewerFileException() : base("The crux file was made by a newer version of this mod.") { }
        }

        /// <summary>Fills in the cruxes. False means that the file could not be handled safely, so farming must stay off and nothing may be saved.</summary>
        internal static bool Load(string path, CropState s)
        {
            try
            {
                Dictionary<IntVector3, BuriedCrux> all = TryRead(path) ?? TryRead(path + ".bak");
                s.CruxPath = path;
                if (all == null) return true;
                foreach (KeyValuePair<IntVector3, BuriedCrux> kv in all)
                {
                    s.Cruxes[kv.Key] = kv.Value;
                    Crop crop;
                    if (s.Crops.TryGetValue(kv.Key, out crop)) crop.Crux = kv.Value;
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("[MysticalFarming] Farming is off in this world, because its crux file could not be read. The file was left as it is: " + path, ex);
                return false;
            }
        }

        static Dictionary<IntVector3, BuriedCrux> TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] data = File.ReadAllBytes(path);
            try { return Deserialize(data); }
            catch (InvalidDataException ex)
            {
                Log.Error("[MysticalFarming] A crux file is damaged and was set aside: " + path, ex);
                CropStore.SetAside(path, "damaged", false);
                return null;
            }
        }

        /// <summary>Only if something changed. Called right after the crops were written.</summary>
        internal static void Save(CropState s)
        {
            if (!s.CruxesDirty || s.CruxPath == null) return;
            CropStore.WriteSafely(s.CruxPath, Serialize(s.Cruxes));
            s.CruxesDirty = false;
        }

        internal static byte[] Serialize(Dictionary<IntVector3, BuriedCrux> all)
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m);
            w.Write(Magic); w.Write(Version); w.Write(4 + all.Count * EntrySize);
            w.Write(all.Count);
            foreach (KeyValuePair<IntVector3, BuriedCrux> kv in all)
            {
                w.Write(kv.Key.X); w.Write(kv.Key.Y); w.Write(kv.Key.Z);
                w.Write((byte)Array.IndexOf(Kinds, kv.Value.ItemId));
            }
            w.Flush();
            w.Write(CropStore.Crc32(m.GetBuffer(), (int)m.Length));
            w.Flush();
            return m.ToArray();
        }

        internal static Dictionary<IntVector3, BuriedCrux> Deserialize(byte[] data)
        {
            if (data.Length < HeaderSize + 8) throw new InvalidDataException("The file is too short.");
            if (CropStore.Crc32(data, data.Length - 4) != BitConverter.ToUInt32(data, data.Length - 4)) throw new InvalidDataException("The checksum does not match.");
            BinaryReader r = new BinaryReader(new MemoryStream(data));
            if (r.ReadInt32() != Magic) throw new InvalidDataException("This is not a crux file.");
            if (r.ReadInt32() > Version) throw new NewerFileException();
            if (r.ReadInt32() != data.Length - HeaderSize - 4) throw new InvalidDataException("The length does not match.");
            int count = r.ReadInt32();
            if (count < 0 || 4 + (long)count * EntrySize != data.Length - HeaderSize - 4) throw new InvalidDataException("The crux count does not match.");
            Dictionary<IntVector3, BuriedCrux> all = new Dictionary<IntVector3, BuriedCrux>();
            for (int i = 0; i < count; i++)
            {
                IntVector3 soil = new IntVector3(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                int kind = r.ReadByte();
                if (kind >= Kinds.Length) throw new NewerFileException();
                all[soil] = new BuriedCrux { ItemId = Kinds[kind] };
            }
            return all;
        }
    }
}

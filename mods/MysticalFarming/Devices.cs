using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>One thing to draw for a device, in its own space: (0, 0, 0) is the middle of the block's bottom, 1 = one block.</summary>
    public sealed class DevicePart
    {
        public string Key;                                              // the same key always means the same shape
        public Func<bool, VertexPositionColorTexture[]> Build;          // true = seen from far away, so use few triangles
        public Texture2D Texture;
        public Matrix Place = Matrix.Identity;
        public bool Glows;                                              // not darker at night
        public Vector3 Tint = Vector3.One;                              // multiplies all colors, so it may change in every frame
        public bool Adds;                                               // light only: drawn last, without hiding anything behind it
    }

    /// <summary>What one kind of device is and does. Devices sit on normal blocks of the game, which stay what they are.</summary>
    public abstract class DeviceKind
    {
        /// <summary>1-255, written to save files: never renumber.</summary>
        public abstract int Number { get; }
        /// <summary>The item that makes a block into this device, and that comes back when the block is dug up.</summary>
        public abstract int ItemId { get; }
        /// <summary>The same for one device, where the kind has more than one item.</summary>
        public virtual int ItemOf(Device device) { return ItemId; }
        public abstract string Name { get; }
        /// <summary>How many numbers a device of this kind keeps in the save file. May grow in a later version: new ones are 0.</summary>
        public virtual int DataSize { get { return 0; } }

        public abstract bool CanSitOn(BlockTypeEnum block);
        /// <summary>The line of text for the player who looks at it, or null.</summary>
        public virtual string Text(Device device) { return Name; }
        /// <summary>What the Mystical Guide says in place of what is inside and how to take it away, or null.</summary>
        public virtual string Help { get { return null; } }
        /// <summary>True if another renderer than DeviceRenderer draws it.</summary>
        public virtual bool DrawnElsewhere { get { return false; } }
        /// <summary>About twice a second of play time, only while the blocks around are loaded.</summary>
        public virtual void Tick(Device device, double seconds) { }
        /// <summary>Called once, right after the player made the block into this device.</summary>
        public virtual void Placed(InGameHUD hud, Device device) { }
        /// <summary>True if the click did something, so that the game does not see it.</summary>
        public virtual bool RightClick(InGameHUD hud, Device device) { return false; }
        /// <summary>Everything inside, as pairs of item ID and count. It drops together with the device's own item.</summary>
        public virtual IEnumerable<KeyValuePair<int, int>> Contents(Device device) { yield break; }
        /// <summary>How far around its block it draws anything.</summary>
        public virtual float Reach { get { return 1.6f; } }
        /// <summary>How far it stands out of the top of its block. The player can aim at that part too.</summary>
        public virtual float Above { get { return 0; } }
        /// <summary>Called every frame while it is in view. Time is in seconds of play.</summary>
        public virtual IEnumerable<DevicePart> Parts(Device device, double time) { yield break; }
    }

    public sealed class Device : Rooted
    {
        public DeviceKind Kind;
        public IntVector3 At;       // the block it sits on
        public int[] Data;          // saved. Call Devices.Changed after changing anything that came from or went to an inventory
        public object Memo;         // not saved: whatever the kind wants to remember
    }

    /// <summary>All devices of the current world. They live, are saved and are left out exactly when the crops are. Main thread only.</summary>
    public static class Devices
    {
        const double TickSeconds = 0.5, CheckSeconds = 1.0, IdleSaveSeconds = 60;
        const float DropDistance = 24f;

        static readonly SortedDictionary<int, DeviceKind> Kinds = new SortedDictionary<int, DeviceKind>();
        static Dictionary<IntVector3, Device> _all;      // null = off
        static string _path;
        static bool _dirty, _savedAfterQuit;
        static double _sinceTick, _sinceCheck, _sinceSave, _time;

        public static bool Active { get { return _all != null && CropField.Active; } }
        public static double Time { get { return _time; } }

        /// <summary>Once for each kind, when the mod loads.</summary>
        public static void Add(DeviceKind kind)
        {
            if (kind.Number < 1 || kind.Number > 255) throw new ArgumentException("A device number must be 1 to 255.");
            Kinds.Add(kind.Number, kind);
        }

        internal static DeviceKind KindOf(int number)
        {
            DeviceKind kind;
            return Kinds.TryGetValue(number, out kind) ? kind : null;
        }

        public static IEnumerable<Device> All { get { return _all == null ? (IEnumerable<Device>)new Device[0] : _all.Values; } }

        /// <summary>The device there, or null. One that sleeps, because its block is another one now, does not count (see CropField.CheckSoil).</summary>
        public static Device At(IntVector3 block)
        {
            Device d;
            return _all != null && _all.TryGetValue(block, out d) && !d.Asleep ? d : null;
        }

        /// <summary>The device the player looks at, or null.</summary>
        public static Device LookedAt(InGameHUD hud)
        {
            ConstructionProbeClass probe = hud == null ? null : hud.ConstructionProbe;
            if (probe == null || !Active || probe.HitZombie || probe.HitPlayer) return null;
            Device hit = probe._collides ? At(probe._worldIndex) : null;
            return AboveBlock(probe._start, probe._collides ? probe._start + (probe._end - probe._start) * probe._inT : probe._end) ?? hit;
        }

        /// <summary>The first device whose upper part, which is not a block, crosses a line.</summary>
        internal static Device AboveBlock(Vector3 from, Vector3 to)
        {
            int steps = (int)((to - from).Length() / 0.08f);
            for (int i = 0; i < steps; i++)
            {
                Vector3 point = from + (to - from) * ((float)i / steps);
                IntVector3 cell = IntVector3.FromVector3(point);
                Vector3 inside = point - IntVector3.ToVector3(cell);
                if (Math.Abs(inside.X - 0.5f) > 0.42f || Math.Abs(inside.Z - 0.5f) > 0.42f) continue;
                Device d = At(new IntVector3(cell.X, cell.Y - 1, cell.Z));
                if (d != null && inside.Y < d.Kind.Above) return d;
            }
            return null;
        }

        /// <summary>Slabs and stairs of the More Blocks mod: a device would float above them.</summary>
        static bool IsSlab(IntVector3 at)
        {
            BlockTypeEnum type = BlockTerrain.Instance.GetBlockWithChanges(at);
            if (type != BlockTypeEnum.Rock && type != BlockTypeEnum.Sand && type != BlockTypeEnum.Wood) return false;
            int look, shape;
            BlockLooks.Get(at.X, at.Y, at.Z, out look, out shape);
            if (shape != 0) Console.WriteLine("This needs a full block. Slabs and stairs do not carry it.");
            return shape != 0;
        }

        /// <summary>For the item's OnUse: makes the block the player looks at into a device. True if the item is used up.</summary>
        public static bool TryPlace(InGameHUD hud, DeviceKind kind)
        {
            ConstructionProbeClass probe = hud.ConstructionProbe;
            if (!Active || Saving || hud.LocalPlayer.FinalSaveRegistered || !probe._collides || probe.HitZombie || probe.HitPlayer) return false;
            IntVector3 at = probe._worldIndex;
            Device there;
            if (_all.TryGetValue(at, out there))
            {
                if (there.Asleep) Console.WriteLine("Your " + there.Kind.Name + " is hidden in this block. Dig the block up to get it back.");
                return false;
            }
            if (!CropField.IsLoaded(at) || !kind.CanSitOn(BlockTerrain.Instance.GetBlockWithChanges(at)) || IsSlab(at)) return false;
            Device made = new Device { Kind = kind, At = at, Data = new int[kind.DataSize] };
            _all[at] = made;
            _dirty = true;
            Farm.Guard("Placing " + kind.Name, delegate { kind.Placed(hud, made); });
            return true;
        }

        /// <summary>An entry that is no block, for what a whole world shares: it is saved in the same moment as all machines.
        /// The place must be one that is never loaded, so that nothing ticks, draws or loses it.</summary>
        internal static Device Shared(DeviceKind kind, IntVector3 never, bool make)
        {
            Device d = At(never);
            if (d != null || !make || _all == null) return d;
            _dirty = true;
            return _all[never] = new Device { Kind = kind, At = never, Data = new int[kind.DataSize] };
        }

        /// <summary>Something changed that must be saved together with the inventory.</summary>
        public static void Changed() { _dirty = true; }

        // ---- the game's saves ----

        // The game asks for a save on this thread, and we write our files right then. Its own files (crates, then the inventory)
        // are written a little later by another thread. Between the two nothing may move between them.
        const int LongestSave = 20000;      // milliseconds. A save that never ends must not stop the machines for good
        static int _saves, _saveAsked;
        static readonly List<Action> Waiting = new List<Action>();

        /// <summary>True while the game writes its files. Devices do not tick then; the time is made up for afterwards.</summary>
        public static bool Saving
        {
            get
            {
                if (_saves <= 0) return false;
                if (unchecked(Environment.TickCount - _saveAsked) < LongestSave) return true;
                Interlocked.Exchange(ref _saves, 0);
                return false;
            }
        }

        /// <summary>For changes that touch both a device and the inventory or a crate: does it now, or as soon as the save is over.</summary>
        public static void WhenSaved(Action change)
        {
            if (Saving) Waiting.Add(change);
            else change();
        }

        internal static void SaveAsked()
        {
            _saveAsked = Environment.TickCount;
            Interlocked.Increment(ref _saves);
        }

        /// <summary>Called on another thread.</summary>
        internal static void SaveDone()
        {
            if (Interlocked.Decrement(ref _saves) < 0) Interlocked.Increment(ref _saves);
        }

        // ---- world lifetime, called from CropField ----

        internal static void EnterWorld(string path, GameScreen screen)
        {
            _all = null;
            List<Device> loaded = DeviceStore.Load(path);
            if (loaded == null) return;     // the reason is in the log, and the file stays as it is
            Dictionary<IntVector3, Device> all = new Dictionary<IntVector3, Device>(BlockComparer.One);
            foreach (Device d in loaded) all[d.At] = d;
            _path = path;
            _dirty = _savedAfterQuit = false;
            _sinceTick = _sinceCheck = _sinceSave = _time = 0;
            Waiting.Clear();
            _all = all;
            if (screen != null) { screen.mainScene.Children.Add(new DeviceRenderer()); screen.mainScene.Children.Add(new LampRenderer()); }
            if (all.Count > 0) Log.Info("[MysticalFarming] " + all.Count + " device(s) in this world");
        }

        internal static void LeaveWorld()
        {
            try { Save(true); }
            finally { _all = null; }
        }

        internal static void Save(bool force)
        {
            if (_all == null) return;
            if (!_dirty && !(_all.Count > 0 && (force ? _sinceSave > 0 : _sinceSave >= IdleSaveSeconds))) return;
            DeviceStore.Save(_path, _all.Values);
            _dirty = false;
            _sinceSave = 0;
        }

        internal static void SaveOnExit(bool inventorySaved) { if (inventorySaved || !_dirty) Save(true); }

        // ---- per frame ----

        internal static void Update(double seconds)
        {
            if (_all == null) return;
            _time += seconds;
            _sinceTick += seconds;
            _sinceCheck += seconds;
            _sinceSave += seconds;
            // After Quit the inventory is final, and crates and crops must stay as they were at that moment.
            if (CastleMinerZGame.Instance.LocalPlayer.FinalSaveRegistered)
            {
                Waiting.Clear();
                _sinceTick = 0;
                // Quit saves only the inventory, and the rest a second later. Closing the window in between would leave old crates and devices.
                if (!_savedAfterQuit && !Saving)
                {
                    _savedAfterQuit = true;
                    CastleMinerZGame.Instance.SaveData();
                }
            }
            if (Waiting.Count > 0 && !Saving)
            {
                Action[] now = Waiting.ToArray();
                Waiting.Clear();
                foreach (Action change in now) Farm.Guard("Delayed click", change);
            }
            if (_sinceTick >= TickSeconds && !Saving)
            {
                double passed = _sinceTick;
                _sinceTick = 0;
                Farm.Guard("Water around the player", delegate { Comfort.Water(passed); });
                foreach (Device d in new List<Device>(_all.Values))
                {
                    Device device = d;
                    if (At(d.At) != d || !CropField.IsLoaded(d.At) || !d.Kind.CanSitOn(BlockTerrain.Instance.GetBlockWithChanges(d.At))) continue;
                    Farm.Guard("Device " + d.Kind.Name, delegate { device.Kind.Tick(device, passed); });
                }
                CropField.NextWaterRound();     // last, so that the can in the hand counts since the tick before
            }
            if (_sinceCheck < CheckSeconds || Saving || CastleMinerZGame.Instance.LocalPlayer.FinalSaveRegistered) return;
            _sinceCheck = 0;
            foreach (Device d in new List<Device>(_all.Values))
            {
                bool loaded = CropField.IsLoaded(d.At);
                if (d.Check(loaded, loaded && d.Kind.CanSitOn(BlockTerrain.Instance.GetBlockWithChanges(d.At)))) Lose(d);
            }
        }

        /// <summary>How many have the wrong block under them, though nobody was seen to take it away.</summary>
        internal static int Sleeping
        {
            get
            {
                int n = 0;
                if (_all != null) foreach (Device d in _all.Values) if (d.Asleep && !d.Dug) n++;
                return n;
            }
        }

        internal static void BlockChanged(IntVector3 at, BlockTypeEnum type)
        {
            Device d;       // one that sleeps too: that is how the player gets it out of the wrong land
            if (_all != null && _all.TryGetValue(at, out d) && !d.Kind.CanSitOn(type)) Lose(d);
        }

        /// <summary>Its block is gone: it drops with everything in it. Far from the player it waits, because items on the ground vanish.</summary>
        static void Lose(Device d)
        {
            d.Dug = true;
            Vector3 player = CastleMinerZGame.Instance.LocalPlayer.WorldPosition;
            if (Vector3.DistanceSquared(player, IntVector3.ToVector3(d.At)) > DropDistance * DropDistance) return;
            // Make the items first: if that fails, the device stays.
            List<InventoryItem> items = new List<InventoryItem>();
            items.AddRange(Stacks(d.Kind.ItemOf(d), 1));
            foreach (KeyValuePair<int, int> kv in d.Kind.Contents(d)) items.AddRange(Stacks(kv.Key, kv.Value));
            _all.Remove(d.At);
            _dirty = true;
            foreach (InventoryItem item in items) Gameplay.Drop(item, d.At);
        }

        static IEnumerable<InventoryItem> Stacks(int id, int count)
        {
            int most = count <= 0 ? 1 : InventoryItem.GetClass((InventoryItemIDs)id).MaxStackCount;
            for (int left = count; left > 0; left -= most) yield return InventoryItem.CreateItem((InventoryItemIDs)id, Math.Min(left, most));
        }
    }

    [HarmonyPatch(typeof(CastleMinerZGame), "SaveData")]
    static class DeviceSaveStart
    {
        static void Prefix(CastleMinerZGame __instance, bool ____saving)
        {
            // Exactly when the game starts one.
            if (Devices.Active && !____saving && __instance.GameScreen != null && __instance.GameScreen.HUD != null) Devices.SaveAsked();
        }
    }

    [HarmonyPatch(typeof(CastleMinerZGame), "SaveDataInternal")]
    static class DeviceSaveEnd
    {
        static void Finalizer() { Devices.SaveDone(); }
    }

    /// <summary>The file of the devices: magic, version, payload length, payload, CRC32 of everything before it. Damaged files are set aside, as for crops.</summary>
    static class DeviceStore
    {
        const int Magic = 0x44445A46, Version = 1, HeaderSize = 12;

        class NewerFileException : Exception
        {
            public NewerFileException() : base("The device file was made by a newer version of this mod.") { }
        }

        /// <summary>Null means the file could not be handled safely, so devices stay off and nothing may be saved.</summary>
        internal static List<Device> Load(string path)
        {
            try { return TryRead(path) ?? TryRead(path + ".bak") ?? new List<Device>(); }
            catch (Exception ex)
            {
                Log.Error("[MysticalFarming] Machines are off in this world, because their file could not be read. The file was left as it is: " + path, ex);
                return null;
            }
        }

        static List<Device> TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            byte[] data = File.ReadAllBytes(path);
            try { return Deserialize(data); }
            catch (InvalidDataException ex)
            {
                Log.Error("[MysticalFarming] A device file is damaged and was set aside: " + path, ex);
                CropStore.SetAside(path, "damaged", false);
                return null;
            }
        }

        internal static void Save(string path, ICollection<Device> devices) { CropStore.WriteSafely(path, Serialize(devices)); }

        internal static byte[] Serialize(ICollection<Device> devices)
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m);
            w.Write(Magic); w.Write(Version); w.Write(0);
            w.Write(devices.Count);
            foreach (Device d in devices)
            {
                w.Write(d.At.X); w.Write(d.At.Y); w.Write(d.At.Z);
                w.Write((byte)d.Kind.Number);
                w.Write((ushort)d.Data.Length);
                foreach (int n in d.Data) w.Write(n);
            }
            w.Flush();
            m.Position = 8;
            w.Write((int)m.Length - HeaderSize);
            w.Flush();
            m.Position = m.Length;
            w.Write(CropStore.Crc32(m.GetBuffer(), (int)m.Length));
            w.Flush();
            return m.ToArray();
        }

        internal static List<Device> Deserialize(byte[] data)
        {
            if (data.Length < HeaderSize + 8) throw new InvalidDataException("The file is too short.");
            if (CropStore.Crc32(data, data.Length - 4) != BitConverter.ToUInt32(data, data.Length - 4)) throw new InvalidDataException("The checksum does not match.");
            BinaryReader r = new BinaryReader(new MemoryStream(data, 0, data.Length - 4));
            if (r.ReadInt32() != Magic) throw new InvalidDataException("This is not a device file.");
            if (r.ReadInt32() > Version) throw new NewerFileException();
            if (r.ReadInt32() != data.Length - HeaderSize - 4) throw new InvalidDataException("The length does not match.");
            List<Device> all = new List<Device>();
            try
            {
                int count = r.ReadInt32();
                if (count < 0) throw new InvalidDataException("The count does not match.");
                for (int i = 0; i < count; i++)
                {
                    Device d = new Device();
                    d.At = new IntVector3(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                    d.Kind = Devices.KindOf(r.ReadByte());
                    if (d.Kind == null) throw new NewerFileException();
                    int size = r.ReadUInt16();
                    if (size > d.Kind.DataSize) throw new NewerFileException();
                    d.Data = new int[d.Kind.DataSize];
                    for (int k = 0; k < size; k++) d.Data[k] = r.ReadInt32();
                    all.Add(d);
                }
            }
            catch (EndOfStreamException) { throw new InvalidDataException("The file is cut off."); }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("The length does not match.");
            return all;
        }
    }
}

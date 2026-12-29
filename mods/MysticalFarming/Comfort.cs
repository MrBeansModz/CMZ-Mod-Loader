using System;
using System.IO;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    /// <summary>
    /// Water from different sources never adds up: in each round of half a second a crop gets as much as the strongest of them gives.
    /// Growth accelerators are not water and work beside it.
    /// </summary>
    public static partial class CropField
    {
        static int _waterRound;

        internal static void NextWaterRound() { unchecked { _waterRound++; } }

        static double WateredNow(Crop crop)
        {
            if (crop.WaterRound != _waterRound) { crop.WaterRound = _waterRound; crop.Watered = 0; }
            return crop.Watered;
        }

        /// <summary>For what waters by itself: tops the crop up to this much growth in this round.</summary>
        internal static void Moisten(Crop crop, double seconds)
        {
            double before = WateredNow(crop);
            if (before >= seconds) return;
            crop.Grow(seconds - before);        // growth is saved once a minute, like all growth
            crop.Watered = seconds;
        }

        /// <summary>For the can in the hand, of which there is only one: always gives all of it, and the others then give less.</summary>
        static void Pour(Crop crop, double seconds)
        {
            crop.Watered = WateredNow(crop) + seconds;
            crop.Grow(seconds);
        }

        /// <summary>Whether something waters this crop now.</summary>
        internal static bool IsWatered(Crop crop) { return Devices.Active && crop.Watered > 0 && unchecked(_waterRound - crop.WaterRound) <= 1; }

        /// <summary>Moistens everything around a block.</summary>
        internal static void Moisten(IntVector3 middle, int reach, double seconds)
        {
            for (int y = -1; y <= 1; y++)
                for (int z = -reach; z <= reach; z++)
                    for (int x = -reach; x <= reach; x++)
                    {
                        Crop crop = Get(new IntVector3(middle.X + x, middle.Y + y, middle.Z + z));
                        if (crop != null && !crop.Ready && !crop.Stuck) Moisten(crop, seconds);
                    }
        }
    }

    /// <summary>Small helpers: watering cans that water by themselves, the awakened armor that makes crops grow, and the pause of Mining AOE.</summary>
    static class Comfort
    {
        /// <summary>A can that waters by itself gives this share of what it gives in the hand.</summary>
        public const double CarriedCan = 0.5;
        /// <summary>Extra seconds of growth for each second near somebody in the full awakened set. As much as the best sprinkler, over 9x9 blocks.</summary>
        public const double SetWater = 1.5;
        public const int SetReach = 4;

        static bool _watering;          // cans water by themselves in this world. Saved in a file of its own
        static string _path;            // null = the choice is not saved

        internal static bool Watering { get { return _watering; } }

        /// <summary>One block at a time, whatever Mining AOE is worn. Not saved: every world starts with it at work.</summary>
        internal static bool MiningPaused { get; private set; }

        // ---- water ----

        /// <summary>The tier index of the best watering can the player carries, or -1.</summary>
        internal static int BestCan(PlayerInventory inventory)
        {
            int best = -1;
            foreach (InventoryItem item in inventory.Inventory) best = Math.Max(best, CanTier(item));
            foreach (InventoryItem item in inventory.TrayManager.Trays) best = Math.Max(best, CanTier(item));
            return best;
        }

        static int CanTier(InventoryItem item)
        {
            int tier = item == null ? -1 : (int)item.ItemClass.ID - Farm.FirstCanId;
            return tier < Farm.AllTiers ? tier : -1;
        }

        /// <summary>Once for each round of water, about twice a second.</summary>
        internal static void Water(double seconds)
        {
            bool set = Armor.FullSet;
            if (!_watering && !set) return;
            Player me = CastleMinerZGame.Instance.LocalPlayer;
            if (me == null || me.Dead || me.PlayerInventory == null) return;
            // The soil that the player stands on, or the block under it on a step.
            IntVector3 feet = IntVector3.FromVector3(me.WorldPosition + new Vector3(0, 0.1f, 0)), soil = new IntVector3(feet.X, feet.Y - 1, feet.Z);
            int can = _watering ? BestCan(me.PlayerInventory) : -1;
            if (can >= 0) CropField.Moisten(soil, Farm.ToolReach[can], Farm.CanSpeed[can] * CarriedCan * seconds);
            if (set) CropField.Moisten(soil, SetReach, SetWater * seconds);
        }

        /// <summary>A left click with a can that looks at no crop. Holding the button calls this again and again, so only the press itself counts.</summary>
        internal static void ClickCan(InGameHUD hud)
        {
            ConstructionProbeClass probe = hud.ConstructionProbe;
            CastleMinerZControllerMapping keys = CastleMinerZGame.Instance._controllerMapping;
            if (keys == null || !keys.Use.Pressed || hud.LocalPlayer.Dead || probe == null || probe._collides || probe.HitZombie || probe.HitPlayer || Devices.LookedAt(hud) != null) return;
            _watering = !_watering;
            int wide = Farm.ToolReach[Math.Max(0, BestCan(hud.PlayerInventory))] * 2 + 1;
            Console.WriteLine(_watering ? "Your best watering can now waters " + wide + "x" + wide + " blocks around you by itself." : "Your watering cans no longer water by themselves.");
            Gameplay.Play("Click");
            Farm.Guard("Saving the watering", delegate { if (_path != null) CropStore.WriteSafely(_path, ComfortStore.Serialize(_watering)); });
        }

        // ---- Mining AOE ----

        internal static int MiningLevel { get { return MiningPaused ? 0 : Augments.Level(AugmentKind.Mining); } }

        /// <summary>The key for reloading does nothing in the game without a gun or a locator in the hand, and it follows the player's own controls.</summary>
        [HarmonyPatch(typeof(CastleMinerZControllerMapping), "ProcessInput")]
        static class PausePatch
        {
            static void Postfix(CastleMinerZControllerMapping __instance)
            {
                if (__instance.Reload.Pressed && Armor.Active) Run();
            }

            static void Run() { Farm.Guard("Pausing Mining AOE", delegate { TryPause(InGameHUD.Instance); }); }
        }

        static void TryPause(InGameHUD hud)
        {
            if (!Gameplay.IsPlaying(CastleMinerZGame.Instance, hud)) return;
            InventoryItem held = hud.ActiveInventoryItem;
            if (held == null || !Augments.IsEssenceTool(held) && Sickles.SickleTier(held) < 0 || !Augments.Has(AugmentKind.Mining)) return;
            MiningPaused = !MiningPaused;
            Console.WriteLine(MiningPaused ? "Mining AOE is paused. The reload key switches it on again." : "Mining AOE is on again.");
            Gameplay.Play("Click");
        }

        // ---- jars and crystals ----

        internal static void AddRecipes()
        {
            foreach (SoulKind soul in (SoulKind[])Enum.GetValues(typeof(SoulKind)))
                FarmRecipes.AddTo("Farming", "Souls", Farm.EmptyJarId, 1, FarmRecipes.Of(Souls.JarId(soul), 1));
        }

        // ---- world lifetime ----

        internal static void EnterWorld(string path)
        {
            _watering = MiningPaused = false;
            _path = null;
            _watering = ComfortStore.Load(path);
            _path = path;
        }
    }

    /// <summary>One choice of the player: magic, version, payload length, one byte, CRC32 of everything before it. No items depend on it, so it is
    /// written at once, and without the file the cans just wait for a click.</summary>
    static class ComfortStore
    {
        const int Magic = 0x4D435A46, Version = 1;

        /// <summary>A file of a newer version throws, and must then not be written.</summary>
        internal static bool Load(string path)
        {
            if (!File.Exists(path)) return false;
            try { return Deserialize(File.ReadAllBytes(path)); }
            catch (InvalidDataException ex)
            {
                Log.Error("[MysticalFarming] A file is damaged and was set aside: " + path, ex);
                CropStore.SetAside(path, "damaged", false);
                return false;
            }
        }

        internal static byte[] Serialize(bool watering)
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m);
            w.Write(Magic); w.Write(Version); w.Write(1); w.Write(watering);
            w.Flush();
            w.Write(CropStore.Crc32(m.GetBuffer(), (int)m.Length));
            w.Flush();
            return m.ToArray();
        }

        internal static bool Deserialize(byte[] data)
        {
            if (data.Length < 16) throw new InvalidDataException("The file is too short.");
            if (CropStore.Crc32(data, data.Length - 4) != BitConverter.ToUInt32(data, data.Length - 4)) throw new InvalidDataException("The checksum does not match.");
            if (BitConverter.ToInt32(data, 0) != Magic) throw new InvalidDataException("This is not a comfort file.");
            if (BitConverter.ToInt32(data, 4) > Version) throw new NotSupportedException("The file was made by a newer version of this mod.");
            if (data.Length != 17 || BitConverter.ToInt32(data, 8) != 1) throw new InvalidDataException("The length does not match.");
            return data[12] != 0;
        }
    }
}

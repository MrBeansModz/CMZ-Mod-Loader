using System;
using System.Collections.Generic;
using System.Threading;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using HarmonyLib;

namespace MysticalFarming
{
    /// <summary>The kinds of tools that enchantments belong to. Written to save files: never renumber.</summary>
    public enum EnchantGear { None, Pickaxe, Spade, Axe, Sword, Scythe, Dagger, Sickle, Paxel, Gun, Spear }

    /// <summary>Written to save files: never renumber.</summary>
    public enum EnchantKind { Enlightenment = 1, Siphoning, Looting, Prospecting, Smelting, Knockback, LifeSteal, Critical, Reaping, Gleaning }

    public sealed class EnchantDef
    {
        public EnchantKind Kind;
        public string Name, Text;           // {0} in the text is the value of the level
        public string[] Values;             // one for each level
        public int[] Tiers, Costs;          // the tier index of the essence and how much of it, by level
        public EnchantGear[] Fits;

        static readonly string[] Roman = { "I", "II", "III" };

        public int Levels { get { return Tiers.Length; } }
        public string NameOf(int level) { return Name + " " + Roman[level - 1]; }
        public string TextOf(int level) { return string.Format(Text, Values[level - 1]); }
        public Pile Price(int level) { return new Pile(Farm.FirstTierEssenceId + Tiers[level - 1], Costs[level - 1]); }

        /// <summary>What comes back for taking it off: half of what each level has cost.</summary>
        public IEnumerable<Pile> Refund(int level)
        {
            for (int l = 1; l <= level; l++) yield return new Pile(Price(l).Id, Costs[l - 1] / 2);
        }
    }

    /// <summary>
    /// Enchantments. Items of the game remember nothing but their number, so an enchantment does not sit on an item: it belongs to
    /// the player, for one kind of essence tool in one world. Every tool of that kind has it, whatever its tier. So it cannot be lost,
    /// sold or doubled when a tool is dropped, put in a crate, upgraded or bought anew.
    ///
    /// The essence that pays for it is in the game's inventory file, and the enchantment is in ours. As with armor (see there), our file
    /// is written together with the inventory, and in between it holds the old and the new state, each with a checksum of its inventory.
    /// </summary>
    public static class Enchanting
    {
        /// <summary>Different enchantments on one kind of tool.</summary>
        public const int MostPerGear = 3;
        internal const int Gears = 11, Kinds = 11, Size = Gears * Kinds;

        static readonly int[] Three = { 2, 3, 4 }, Eight = { 8, 8, 8 };

        public static readonly EnchantDef[] All =
        {
            Def(EnchantKind.Enlightenment, "Mystical Enlightenment", "Dragons you kill with it leave {0} more Cognizant Dust.", new[] { "1", "2", "3" }, new[] { 3, 4, 5 }, new[] { 8, 8, 4 },
                EnchantGear.Sword, EnchantGear.Dagger, EnchantGear.Gun),
            Def(EnchantKind.Siphoning, "Soul Siphoning", "A kill fills {0}.", new[] { "1 more soul jar", "2 more soul jars" }, new[] { 3, 5 }, new[] { 8, 4 }, EnchantGear.Dagger),
            Def(EnchantKind.Looting, "Looting", "In {0} of kills the monster drops things twice.", new[] { "20%", "40%", "60%" }, Three, Eight,
                EnchantGear.Sword, EnchantGear.Dagger, EnchantGear.Gun, EnchantGear.Scythe, EnchantGear.Sickle, EnchantGear.Spear),
            Def(EnchantKind.Prospecting, "Prospecting", "Ore gives one more Prosperity Shard in {0} of cases.", new[] { "15%", "30%", "45%" }, Three, Eight, EnchantGear.Pickaxe, EnchantGear.Paxel),
            Def(EnchantKind.Smelting, "Smelting Touch", "{0} of copper, iron and gold ore comes out as a bar.", new[] { "35%", "65%", "100%" }, Three, Eight, EnchantGear.Pickaxe, EnchantGear.Paxel),
            Def(EnchantKind.Knockback, "Knockback", "Hits push monsters back {0}, once a second.", new[] { "1 block", "2 blocks", "3 blocks" }, Three, Eight,
                EnchantGear.Sword, EnchantGear.Axe, EnchantGear.Spade, EnchantGear.Scythe, EnchantGear.Paxel, EnchantGear.Gun, EnchantGear.Spear),
            Def(EnchantKind.LifeSteal, "Life Steal", "Each swing that hits gives back {0} of your health.", new[] { "1%", "2%", "3%" }, Three, Eight,
                EnchantGear.Sword, EnchantGear.Axe, EnchantGear.Scythe, EnchantGear.Dagger, EnchantGear.Sickle, EnchantGear.Spear),
            Def(EnchantKind.Critical, "Critical Hits", "{0} of hits do twice the damage.", new[] { "10%", "20%", "30%" }, Three, Eight,
                EnchantGear.Sword, EnchantGear.Axe, EnchantGear.Dagger, EnchantGear.Sickle, EnchantGear.Paxel, EnchantGear.Gun, EnchantGear.Spear),
            Def(EnchantKind.Reaping, "Reaping", "Crops you cut with it give {0} more essence on average.", new[] { "10%", "15%", "20%" }, Three, Eight, EnchantGear.Scythe),
            Def(EnchantKind.Gleaning, "Gleaning", "Grass hides tier 1 seeds in {0} of cases, leaves in a third of that.", new[] { "3%", "6%", "9%" }, Three, Eight,
                EnchantGear.Spade, EnchantGear.Axe, EnchantGear.Sickle, EnchantGear.Paxel)
        };

        // The same values as numbers, by level.
        public static readonly int[] MoreDust = { 0, 1, 2, 3 };
        public static readonly double[] LootingChance = { 0, 0.20, 0.40, 0.60 }, ShardChance = { 0, 0.15, 0.30, 0.45 }, SmeltingChance = { 0, 0.35, 0.65, 1 },
            CriticalChance = { 0, 0.10, 0.20, 0.30 }, ReapingChance = { 0, 0.10, 0.15, 0.20 }, SeedChance = { 0, 0.03, 0.06, 0.09 };
        public static readonly float[] PushBlocks = { 0, 1, 2, 3 }, Healing = { 0, 0.01f, 0.02f, 0.03f };

        static EnchantDef Def(EnchantKind kind, string name, string text, string[] values, int[] tiers, int[] costs, params EnchantGear[] fits)
        {
            return new EnchantDef { Kind = kind, Name = name, Text = text, Values = values, Tiers = tiers, Costs = costs, Fits = fits };
        }

        public static EnchantDef Find(EnchantKind kind) { return Array.Find(All, delegate(EnchantDef d) { return d.Kind == kind; }); }

        /// <summary>All that a kind of tool can have, in a fixed order.</summary>
        public static List<EnchantDef> For(EnchantGear gear)
        {
            List<EnchantDef> fit = new List<EnchantDef>();
            foreach (EnchantDef d in All) if (Array.IndexOf(d.Fits, gear) >= 0) fit.Add(d);
            return fit;
        }

        public static string Many(EnchantGear gear) { return gear == EnchantGear.Gun ? "guns, bows and crossbows" : gear.ToString().ToLowerInvariant() + "s"; }

        // ---- which item is what ----

        static readonly Dictionary<int, EnchantGear> Others = new Dictionary<int, EnchantGear>();

        /// <summary>For tools with item IDs outside the ranges below: call it once for each when the mod loads.</summary>
        public static void AddGear(int itemId, EnchantGear gear) { Others[itemId] = gear; }

        public static EnchantGear GearOf(int id)
        {
            EnchantGear other;
            if (id < 1000) return EnchantGear.None;
            if (Others.TryGetValue(id, out other)) return other;
            int kind, tier;
            if (Tools.Find(id, out kind, out tier)) return EnchantGear.Pickaxe + kind;
            if (id == Farm.SouliumDaggerId || id == Farm.AwakenedDaggerId) return EnchantGear.Dagger;
            if (id >= Farm.FirstScytheId && id < Farm.FirstScytheId + Farm.AllTiers) return EnchantGear.Scythe;
            if (id >= Sickles.FirstSickleId && id < Sickles.FirstSickleId + Sickles.Tiers) return EnchantGear.Sickle;
            if (id >= Sickles.FirstPaxelId && id < Sickles.FirstPaxelId + Sickles.Tiers) return EnchantGear.Paxel;
            if (id == Insanium.PaxelId) return EnchantGear.Paxel;
            if (id >= Bows.FirstBowId && id < Bows.FirstArrowId) return EnchantGear.Gun;
            if (id >= Spears.FirstId && id < Spears.FirstId + Farm.AllTiers) return EnchantGear.Spear;
            int gun = id - Guns.FirstGunId;
            return gun >= 0 && gun < 20 && gun % 10 < Guns.Tiers ? EnchantGear.Gun : EnchantGear.None;
        }

        public static EnchantGear GearOf(InventoryItem item) { return item == null ? EnchantGear.None : GearOf((int)item.ItemClass.ID); }

        // ---- the levels of the current world ----

        sealed class State
        {
            public string FilePath, WorldPath;
            public Player Player;
            public bool Playing = true;
            public PlayerInventory Inventory;       // null until the game has loaded it
            public EnchantRecord[] Saved;           // as in the file, newest first
            public volatile byte[] Levels = new byte[Size];     // replaced, never changed
            public EnchantRecord OnDisk, Saving;    // see Armor
            public bool Settled = true;
        }

        /// <summary>Held while essence turns into an enchantment and while the inventory is saved, which happens on another thread.</summary>
        static readonly object Gate = new object();
        static volatile State _state;

        /// <summary>Goes up with every change, so that texts are made anew only then.</summary>
        internal static int Version;

        public static bool Active
        {
            get { State s = _state; return s != null && s.Playing && s.Inventory != null && CropField.Active; }
        }

        public static int Level(EnchantGear gear, EnchantKind kind)
        {
            State s = _state;
            return gear == EnchantGear.None || s == null || !Active ? 0 : At(s.Levels, gear, kind);
        }

        /// <summary>A level from a file counts only as far as this version still has it, and only on the tools it is for.</summary>
        internal static int At(byte[] levels, EnchantGear gear, EnchantKind kind)
        {
            int level = levels[Place(gear, kind)];
            if (level == 0) return 0;
            EnchantDef d = Find(kind);
            return Array.IndexOf(d.Fits, gear) < 0 ? 0 : Math.Min(level, d.Levels);
        }

        internal static int Place(EnchantGear gear, EnchantKind kind) { return (int)gear * Kinds + (int)kind; }

        /// <summary>How many different ones a kind of tool has.</summary>
        public static int Count(EnchantGear gear)
        {
            int count = 0;
            foreach (EnchantDef d in All) if (Level(gear, d.Kind) > 0) count++;
            return count;
        }

        static void Put(State s, EnchantGear gear, EnchantKind kind, int level)
        {
            byte[] levels = (byte[])s.Levels.Clone();
            levels[Place(gear, kind)] = (byte)level;
            s.Levels = levels;
            Version++;
        }

        /// <summary>Why the next level cannot be bought now, or null. have counts what the player carries.</summary>
        public static string Refusal(EnchantGear gear, EnchantDef d, Func<int, int> have)
        {
            int level = Level(gear, d.Kind);
            if (Array.IndexOf(d.Fits, gear) < 0) return d.Name + " does nothing on " + Many(gear) + ".";
            if (level >= d.Levels) return d.NameOf(level) + " is the best level.";
            if (level == 0 && Count(gear) >= MostPerGear) return "Your " + Many(gear) + " have " + MostPerGear + " enchantments already. Take one off first.";
            Pile price = d.Price(level + 1);
            return have(price.Id) < price.Count ? d.NameOf(level + 1) + " costs " + price.Text + "." : null;
        }

        /// <summary>One more level for the essence, both or neither. take removes items from the player, all of them or none.</summary>
        public static bool Buy(EnchantGear gear, EnchantDef d, Func<int, int> have, Func<int, int, bool> take)
        {
            if (!Active || Refusal(gear, d, have) != null) return false;
            State s = _state;
            int level = Level(gear, d.Kind) + 1;
            Pile price = d.Price(level);
            lock (Gate)
            {
                if (!take(price.Id, price.Count)) return false;
                Put(s, gear, d.Kind, level);
            }
            return true;
        }

        /// <summary>Takes an enchantment off, all levels at once, and hands over half of its essence.</summary>
        public static bool TakeOff(EnchantGear gear, EnchantDef d, bool refund, Action<InventoryItem> give)
        {
            int level = Level(gear, d.Kind);
            if (level == 0) return false;
            // Made first: if that fails, the enchantment stays.
            List<InventoryItem> back = new List<InventoryItem>();
            if (refund) foreach (Pile p in d.Refund(level)) back.Add(Gameplay.Make(p.Id, p.Count));
            lock (Gate)
            {
                Put(_state, gear, d.Kind, 0);
                foreach (InventoryItem item in back) give(item);
            }
            return true;
        }

        // ---- world lifetime and saving: the same steps as in Armor, and the same worlds ----

        static string PathFor(WorldInfo world) { return CropField.FileFor(world, ".enchants"); }

        static void EnterWorld()
        {
            _state = null;
            Version++;
            CastleMinerZGame game = CastleMinerZGame.Instance;
            WorldInfo world = game.CurrentWorld;
            if (game.GameMode == GameModeTypes.Endurance || world == null || world.SavePath == null) return;
            if (game.IsOnlineGame || game.MyNetworkGamer == null || !game.MyNetworkGamer.IsHost) return;
            Open(PathFor(world), world.SavePath, game.LocalPlayer);
        }

        internal static void Open(string file, string worldPath, Player player)
        {
            State s = new State { FilePath = file, WorldPath = worldPath, Player = player, Saved = EnchantStore.Load(file) };
            _state = s.Saved == null ? null : s;    // null: the reason is in the log
        }

        internal static void InventoryArrived()
        {
            State s = _state;
            if (s == null || !s.Playing || s.Player.PlayerInventory == null || s.Player.PlayerInventory == s.Inventory) return;
            lock (Gate)
            {
                uint stamp = Armor.Stamp(s.Player.PlayerInventory);
                EnchantRecord right = EnchantStore.Choose(s.Saved, stamp);
                s.Levels = right.Levels;
                s.OnDisk = new EnchantRecord(stamp, right.Levels);
                s.Settled = s.Saved.Length < 2;
                s.Inventory = s.Player.PlayerInventory;
                Version++;
            }
        }

        /// <summary>The state stays until the game has saved the inventory a last time.</summary>
        internal static void LeaveWorld()
        {
            State s = _state;
            if (s != null) s.Playing = false;
            Version++;
            EnchantEffects.Forget();
        }

        static void WorldDeleted(WorldInfo world)
        {
            if (world == null || world.SavePath == null) return;
            lock (Gate)
            {
                if (_state != null && _state.WorldPath == world.SavePath) _state = null;
                CropStore.SetAside(PathFor(world), "deleted");
            }
        }

        static bool IsOurs(Player player, string path)
        {
            State s = _state;
            return s != null && s.Inventory != null && s.Player == player && s.WorldPath == path;
        }

        static void BeforeInventorySave()
        {
            State s = _state;
            s.Saving = null;
            EnchantRecord now = new EnchantRecord(Armor.Stamp(s.Player.PlayerInventory), s.Levels);
            if (!now.SameLevels(s.OnDisk))
            {
                s.Settled = false;
                EnchantStore.Save(s.FilePath, now, s.OnDisk);
            }
            else if (!s.Settled)
            {
                EnchantStore.Save(s.FilePath, now);
                s.Settled = true;
            }
            s.Saving = now;
        }

        static void AfterInventorySave()
        {
            State s = _state;
            if (s.Saving == null) return;           // our file could not be written: try again next time
            s.OnDisk = s.Saving;
            s.Saving = null;
            if (!s.Settled)
            {
                EnchantStore.Save(s.FilePath, s.OnDisk);
                s.Settled = true;
            }
            // Nothing of a world that was left stays in memory.
            if (!s.Playing && s.Levels == s.OnDisk.Levels) _state = null;
        }

        [HarmonyPatch(typeof(GameScreen), "Inialize")]
        static class EnterPatch
        {
            static void Postfix() { Farm.Guard("Loading enchantments", EnterWorld); }
        }

        [HarmonyPatch(typeof(CastleMinerZGame), "_processInventoryRetrieveFromServerMessage")]
        static class InventoryPatch
        {
            static void Postfix() { Farm.Guard("Finding enchantments", InventoryArrived); }
        }

        [HarmonyPatch(typeof(CastleMinerZGame), "EndGame")]
        static class LeavePatch
        {
            static void Prefix() { Farm.Guard("Leaving with enchantments", LeaveWorld); }
        }

        [HarmonyPatch(typeof(WorldManager), "Delete")]
        static class DeletePatch
        {
            static void Prefix(WorldInfo info) { Farm.Guard("Deleting enchantments", delegate { WorldDeleted(info); }); }
        }

        [HarmonyPatch(typeof(Player), "SaveInventory")]
        internal static class SavePatch
        {
            internal static void Prefix(Player __instance, string path, ref bool __state)
            {
                if (!IsOurs(__instance, path)) return;
                Monitor.Enter(Gate, ref __state);
                if (IsOurs(__instance, path)) Farm.Guard("Saving enchantments", BeforeInventorySave);
            }

            internal static void Finalizer(Player __instance, string path, bool __state)
            {
                if (!__state) return;
                try { if (IsOurs(__instance, path)) Farm.Guard("Saving enchantments", AfterInventorySave); }
                finally { Monitor.Exit(Gate); }
            }
        }
    }
}

using System;
using System.Globalization;
using System.IO;
using System.Threading;
using CMZLoader;
using DNA.Audio;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// Armor: 24 items, what the player wears in this world, and the damage it takes away. Every piece has a slot
    /// for an augment next to it: slots 0-3 are the pieces, 4-7 their augments. Awakened pieces have a second one, 8-11.
    /// Taking armor off never moves an augment. It stays in its slot and sleeps until fitting armor is worn there
    /// again, and it can be taken out at any time.
    ///
    /// Worn pieces are not in the game's inventory file, so the two files must never disagree, or a piece
    /// would be lost or doubled. Worn armor is therefore only written together with the inventory, and
    /// for the moment in between the file holds both the old and the new armor, each with a checksum of
    /// the inventory it belongs to. After a crash, the inventory that was loaded tells which one is right.
    /// </summary>
    public static class Armor
    {
        internal const int Pieces = 4, Slots = 3 * Pieces;

        /// <summary>The armor of one world.</summary>
        sealed class State
        {
            public string FilePath, WorldPath;
            public Player Player;
            public bool Playing = true;
            public PlayerInventory Inventory;       // null until the game has loaded it
            public ArmorRecord[] Saved;             // as in the file, newest first
            public volatile int[] Worn = new int[Slots];    // item IDs, 0 = nothing. Replaced, never changed.
            public ArmorRecord OnDisk;              // belongs to the last saved inventory
            public ArmorRecord Saving;
            public bool Settled = true;             // the file holds only OnDisk
        }

        /// <summary>Held while pieces move and while the inventory is saved, which happens on another thread.</summary>
        static readonly object Gate = new object();
        static volatile State _state;
        static WorldInfo _toldOff;

        /// <summary>True in the worlds where farming works too, once the inventory is there.</summary>
        public static bool Active
        {
            get { State s = _state; return s != null && s.Playing && s.Inventory != null; }
        }

        /// <summary>Item ID in a slot (0 helmet, 1 chest, 2 legs, 3 boots, then their first and their second augments), or 0.</summary>
        public static int Worn(int piece)
        {
            State s = _state;
            return s != null && Active ? s.Worn[piece] : 0;
        }

        /// <summary>True if there is armor that makes the augment in this slot work.</summary>
        internal static bool Works(int slot) { State s = _state; return s != null && Active && Works(s.Worn, slot); }

        static bool Works(int[] worn, int slot) { return slot < 2 * Pieces ? worn[slot % Pieces] != 0 : IsAwakened(worn[slot % Pieces]); }

        /// <summary>First augment slots are always there, even without armor. The second one only opens with awakened armor.</summary>
        static bool Open(int[] worn, int slot) { return slot < 2 * Pieces || Works(worn, slot); }

        /// <summary>The second slot shows with awakened armor, or while an augment still sleeps in it.</summary>
        internal static bool SecondShown(int piece) { return Worn(2 * Pieces + piece) != 0 || IsAwakened(Worn(piece)); }

        /// <summary>All four awakened pieces are worn, which heals slowly even in a fight, makes a little faster and waters the crops around.</summary>
        internal static bool FullSet
        {
            get
            {
                State s = _state;
                if (s == null || !Active) return false;
                int[] worn = s.Worn;
                for (int p = 0; p < Pieces; p++) if (!IsAwakened(worn[p])) return false;
                return true;
            }
        }

        // ---- items ----

        static readonly Texture2D[] AwakenedIcons = new Texture2D[Pieces];

        /// <summary>Before Art.Build, which paints the icons of the basic tiers.</summary>
        public static void PaintIcons()
        {
            ArmorPanel.Paint();
            for (int p = 0; p < Pieces; p++)
            {
                int piece = p;
                Art.Paint(delegate { return IconPainter.ArmorPiece(Farm.AwakenedTier, piece); }, delegate(Texture2D t) { AwakenedIcons[piece] = t; });
            }
        }

        public static void Register(CastleMinerZGame game)
        {
            Model model = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            ArmorPanel.Build(game.GraphicsDevice);
            for (int t = 0; t <= Farm.AwakenedTier; t++)
                for (int p = 0; p < Pieces; p++)
                {
                    int id = IdOf(t, p);
                    CustomItemClass item = new CustomItemClass(id, model, Farm.TierNames[t] + " " + Farm.ArmorPieces[p],
                        "Takes away " + Percent(Protection(id)) + " of damage. " + (IsAwakened(id) ? "2 augment slots. " + SetBonus : "Left click to wear."), 1, Farm.TierColors[t]);
                    item.Icon = t == Farm.AwakenedTier ? AwakenedIcons[p] : Art.Armor[t][p];
                    item.OnUse = delegate(InGameHUD hud) { WearFromHand(hud, id); return false; };
                    CustomItems.Register(item);
                }
        }

        internal const string SetBonus = "Full set: heals, 10% faster, crops near you grow.";

        /// <summary>Awakened armor. The other recipes are in FarmRecipes.</summary>
        public static void AddRecipes()
        {
            for (int p = 0; p < Pieces; p++)
                FarmRecipes.AddTo("Armor", Farm.TierNames[Farm.AwakenedTier], IdOf(Farm.AwakenedTier, p), 1,
                    FarmRecipes.Of(Farm.FirstTierEssenceId + Farm.AwakenedTier, Farm.ArmorEssence[p]), FarmRecipes.Of(IdOf(Farm.AwakenedTier - 1, p), 1));
        }

        public static int IdOf(int tier, int piece) { return Farm.FirstArmorId + tier * Pieces + piece; }
        public static bool IsArmor(int id) { return id >= Farm.FirstArmorId && id < IdOf(Farm.AwakenedTier + 1, 0); }
        static bool IsAwakened(int id) { return id >= IdOf(Farm.AwakenedTier, 0) && IsArmor(id); }
        static int PieceOf(int id) { return (id - Farm.FirstArmorId) % Pieces; }

        public static float Protection(int id)
        {
            return IsArmor(id) ? Farm.ArmorProtection[(id - Farm.FirstArmorId) / Pieces] * Farm.ArmorShare[PieceOf(id)] : 0;
        }

        public static float Total(int[] worn)
        {
            float sum = 0;
            foreach (int id in worn) sum += Protection(id);
            return MathHelper.Clamp(sum, 0, 1);
        }

        /// <summary>Share of damage the worn armor takes away: 0 to 1.</summary>
        public static float Total() { State s = _state; return s != null && Active ? Total(s.Worn) : 0; }

        internal static string Percent(float share) { return (share * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%"; }

        static InventoryItem Make(int id) { return id == 0 ? null : InventoryItem.CreateItem((InventoryItemIDs)id, 1); }

        // ---- wearing ----

        /// <summary>
        /// Left click with a piece or an augment in hand. It trades places with the worn one, so there is always room.
        /// The hand slot is changed here and OnUse returns false, because the loader would otherwise consume a piece as well.
        /// </summary>
        internal static void WearFromHand(InGameHUD hud, int id)
        {
            if (!Active)
            {
                WorldInfo world = CastleMinerZGame.Instance.CurrentWorld;
                if (_toldOff != world) Console.WriteLine("Armor only works in a saved single-player world.");
                _toldOff = world;
                return;
            }
            lock (Gate)
            {
                PlayerInventory inventory = hud.PlayerInventory;
                InventoryItem held = inventory.TrayManager.GetItemFromCurrentTray(inventory.SelectedInventoryIndex);
                InventoryItem back;
                if (held == null || (int)held.ItemClass.ID != id) return;
                if (!Trade(held, IsArmor(id) ? PieceOf(id) : AugmentSlotFor(id), out back))
                {
                    if (!IsArmor(id)) Console.WriteLine("Wear armor with a free augment slot first.");
                    return;
                }
                inventory.TrayManager.SetItem(inventory.SelectedInventoryIndex, back);
            }
            if (IsArmor(id)) Console.WriteLine("Armor: " + Percent(Total()));
            Click(true);
        }

        /// <summary>The slot that has the same kind of augment, or else a free one next to worn armor, or -1.</summary>
        static int AugmentSlotFor(int id)
        {
            int[] worn = _state.Worn;
            for (int i = Pieces; i < Slots; i++) if (Open(worn, i) && Augments.SameKind(worn[i], id)) return i;
            for (int i = Pieces; i < Slots; i++) if (worn[i] == 0 && Works(worn, i)) return i;
            return -1;
        }

        /// <summary>Where an augment goes that is dropped on a piece, not on one of its small slots.</summary>
        internal static int AugmentSlotOf(int piece, int id)
        {
            int first = Pieces + piece, second = first + Pieces;
            if (!IsAwakened(Worn(piece)) || Augments.SameKind(Worn(first), id)) return first;
            return Worn(first) != 0 && (Worn(second) == 0 || Augments.SameKind(Worn(second), id)) ? second : first;
        }

        /// <summary>Wears an item if it fits the slot. The caller puts what comes back where the item was.</summary>
        static bool Trade(InventoryItem item, int piece, out InventoryItem back)
        {
            back = null;
            State s = _state;
            int id = (int)item.ItemClass.ID;
            if (piece < 0 || !Fits(item, piece) || item.StackCount != 1 || s.Worn[piece] == id) return false;
            // Two of a kind do not add up, so the second one would be wasted. One that sleeps in a closed slot does not count.
            for (int i = Pieces; i < Slots; i++) if (i != piece && Open(s.Worn, i) && Augments.SameKind(s.Worn[i], id)) return false;
            back = Make(s.Worn[piece]);     // may fail, so it comes before any change
            Put(s, piece, id);
            return true;
        }

        static void Put(State s, int piece, int id)
        {
            int[] worn = (int[])s.Worn.Clone();
            worn[piece] = id;
            s.Worn = worn;
        }

        internal static bool Fits(InventoryItem item, int piece)
        {
            if (item == null) return false;
            int id = (int)item.ItemClass.ID;
            return piece < Pieces ? IsArmor(id) && PieceOf(id) == piece : Augments.IsAugment(id) && (piece < 2 * Pieces || Works(piece));
        }

        /// <summary>A click on an armor slot. Returns what the mouse holds afterwards.</summary>
        internal static InventoryItem ClickSlot(PlayerInventory inventory, int piece, InventoryItem held, bool shift)
        {
            bool done = false;
            lock (Gate)
            {
                State s = _state;
                InventoryItem back;
                if (held != null)
                {
                    done = Trade(held, piece, out back);
                    if (done) held = back;
                }
                else if (s.Worn[piece] != 0)
                {
                    back = Make(s.Worn[piece]);
                    // With no free slot it simply stays on.
                    done = !shift || inventory.AddItemToInventory(back) == 0 || inventory.AddItemToTray(back) == 0;
                    if (done) Put(s, piece, 0);
                    if (done && !shift) held = back;
                }
                else return held;
            }
            Click(done);
            return held;
        }

        static void Click(bool ok)
        {
            Farm.Guard("Armor sound", delegate { SoundManager.Instance.PlayInstance(ok ? "Click" : "Error"); });
        }

        /// <summary>In hardcore everything is dropped on death.</summary>
        static void DropAll(InGameHUD hud)
        {
            CastleMinerZGame game = CastleMinerZGame.Instance;
            if (!Active || game.Difficulty != GameDifficultyTypes.HARDCORE || game.GameMode == GameModeTypes.Creative) return;
            Vector3 position = hud.LocalPlayer.LocalPosition + Vector3.Up;
            lock (Gate)
                for (int p = 0; p < Slots; p++)
                {
                    InventoryItem item = Make(_state.Worn[p]);
                    if (item == null) continue;
                    PickupManager.Instance.CreatePickup(item, position, true);
                    Put(_state, p, 0);
                }
        }

        // ---- world lifetime ----

        /// <summary>The same worlds as CropField.EnterWorld.</summary>
        static void EnterWorld()
        {
            _state = null;
            CastleMinerZGame game = CastleMinerZGame.Instance;
            WorldInfo world = game.CurrentWorld;
            if (game.GameMode == GameModeTypes.Endurance || world == null || world.SavePath == null) return;
            if (game.IsOnlineGame || game.MyNetworkGamer == null || !game.MyNetworkGamer.IsHost) return;

            State s = new State();
            s.FilePath = PathFor(world);
            s.WorldPath = world.SavePath;
            s.Player = game.LocalPlayer;
            s.Saved = ArmorStore.Load(s.FilePath);
            if (s.Saved != null) _state = s;        // otherwise the reason is in the log
        }

        /// <summary>
        /// The game has given the player the inventory it read from disk. Until then nothing can be worn,
        /// because this replaces everything the player holds.
        /// </summary>
        static void InventoryArrived()
        {
            State s = _state;
            if (s == null || !s.Playing || s.Player.PlayerInventory == null || s.Player.PlayerInventory == s.Inventory) return;
            lock (Gate)
            {
                uint stamp = Stamp(s.Player.PlayerInventory);
                ArmorRecord right = ArmorStore.Choose(s.Saved, stamp);
                s.Worn = right.Worn;
                s.OnDisk = new ArmorRecord(stamp, right.Worn);
                s.Settled = s.Saved.Length < 2;
                s.Inventory = s.Player.PlayerInventory;
            }
        }

        /// <summary>Protection stops at once. The state stays, because the game saves the inventory a last time after this.</summary>
        static void LeaveWorld()
        {
            State s = _state;
            if (s != null) s.Playing = false;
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

        static string PathFor(WorldInfo world) { return CropField.FileFor(world, ".armor"); }

        // ---- saving, inside the game's own inventory save ----

        static bool IsOurs(Player player, string path)
        {
            State s = _state;
            return s != null && s.Inventory != null && s.Player == player && s.WorldPath == path;
        }

        static void BeforeInventorySave()
        {
            State s = _state;
            s.Saving = null;
            ArmorRecord now = new ArmorRecord(Stamp(s.Player.PlayerInventory), s.Worn);
            if (!now.SameArmor(s.OnDisk))
            {
                s.Settled = false;
                Write(s, now, s.OnDisk);
            }
            else if (!s.Settled)
            {
                Write(s, now);
                s.Settled = true;
            }
            s.Saving = now;
        }

        static void AfterInventorySave()
        {
            State s = _state;
            if (s.Saving == null) return;           // the armor could not be saved: try again next time
            s.OnDisk = s.Saving;
            s.Saving = null;
            if (s.Settled) return;
            Write(s, s.OnDisk);
            s.Settled = true;
        }

        static void Write(State s, params ArmorRecord[] records)
        {
            ArmorStore.Save(s.FilePath, records);
            s.Saved = records;
        }

        /// <summary>Tells one saved inventory from another.</summary>
        internal static uint Stamp(PlayerInventory inventory)
        {
            MemoryStream m = new MemoryStream();
            BinaryWriter w = new BinaryWriter(m);
            foreach (InventoryItem item in inventory.Inventory) Stamp(w, item);
            foreach (InventoryItem item in inventory.TrayManager.Trays) Stamp(w, item);
            w.Flush();
            return ArmorStore.Crc32(m.GetBuffer(), (int)m.Length);
        }

        static void Stamp(BinaryWriter w, InventoryItem item)
        {
            w.Write(item != null);
            if (item != null) item.Write(w);
        }

        // ---- patches ----

        [HarmonyPatch(typeof(InGameHUD), "ApplyDamage")]
        static class DamagePatch
        {
            static void Prefix(ref float damageAmount) { damageAmount *= 1 - Total(); }
        }

        [HarmonyPatch(typeof(InGameHUD), "KillPlayer")]
        static class DeathPatch
        {
            static void Prefix(InGameHUD __instance) { Farm.Guard("Dropping armor", delegate { DropAll(__instance); }); }
        }

        [HarmonyPatch(typeof(GameScreen), "Inialize")]
        static class EnterPatch
        {
            static void Postfix() { Farm.Guard("Loading armor", EnterWorld); }
        }

        [HarmonyPatch(typeof(CastleMinerZGame), "_processInventoryRetrieveFromServerMessage")]
        static class InventoryPatch
        {
            static void Postfix() { Farm.Guard("Putting armor on", InventoryArrived); }
        }

        [HarmonyPatch(typeof(CastleMinerZGame), "EndGame")]
        static class LeavePatch
        {
            static void Prefix() { Farm.Guard("Leaving with armor", LeaveWorld); }
        }

        [HarmonyPatch(typeof(WorldManager), "Delete")]
        static class DeletePatch
        {
            static void Prefix(WorldInfo info) { Farm.Guard("Deleting armor", delegate { WorldDeleted(info); }); }
        }

        /// <summary>Every save of the inventory goes through here: every 10 seconds, on quitting, and on leaving a world.</summary>
        [HarmonyPatch(typeof(Player), "SaveInventory")]
        static class SavePatch
        {
            static void Prefix(Player __instance, string path, ref bool __state)
            {
                if (!IsOurs(__instance, path)) return;
                Monitor.Enter(Gate, ref __state);
                if (IsOurs(__instance, path)) Farm.Guard("Saving armor", BeforeInventorySave);
            }

            static void Finalizer(Player __instance, string path, bool __state)
            {
                if (!__state) return;
                try { if (IsOurs(__instance, path)) Farm.Guard("Saving armor", AfterInventorySave); }
                finally { Monitor.Exit(Gate); }
            }
        }
    }
}

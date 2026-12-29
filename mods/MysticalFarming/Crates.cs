using System;
using System.Collections.Generic;
using System.Reflection;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Net.GamerServices;
using HarmonyLib;

namespace MysticalFarming
{
    /// <summary>
    /// The game's own crates, for machines that stand beside them. Slots are changed with the game's message, like its crate
    /// screen does. An Essence Vault beside them counts as one more crate, for essence only. A crate that is open, not loaded or just being destroyed is left alone until later. Main thread only.
    /// </summary>
    public static class Crates
    {
        const int GoneMilliseconds = 3000;      // from the message that destroys a crate until its block is surely gone

        static readonly IntVector3[] Sides =
        {
            new IntVector3(1, 0, 0), new IntVector3(-1, 0, 0), new IntVector3(0, 0, 1), new IntVector3(0, 0, -1), new IntVector3(0, 1, 0), new IntVector3(0, -1, 0)
        };
        static readonly FieldInfo Screen = AccessTools.Field(typeof(InGameHUD), "_crateScreen");
        static readonly Dictionary<IntVector3, int> Gone = new Dictionary<IntVector3, int>();

        /// <summary>The crates that touch a block and may be changed now.</summary>
        public static List<Crate> Beside(IntVector3 at)
        {
            List<Crate> all = new List<Crate>();
            CastleMinerZGame game = CastleMinerZGame.Instance;
            WorldInfo world = game == null ? null : game.CurrentWorld;
            if (world == null) return all;
            foreach (IntVector3 side in Sides)
            {
                IntVector3 p = new IntVector3(at.X + side.X, at.Y + side.Y, at.Z + side.Z);
                if (!CropField.IsLoaded(p) || !BlockType.IsContainer(BlockTerrain.Instance.GetBlockWithChanges(p)) || IsGoing(p)) continue;
                Crate crate = world.GetCrate(p, true);      // a crate that was never opened has no entry yet
                if (!crate.Destroyed && !IsOpen(game, crate)) all.Add(crate);
            }
            EssenceVault.AddBeside(at, Sides, all);
            return all;
        }

        /// <summary>Whether one of the crates beside a block is on the screen now.</summary>
        public static bool OpenBeside(IntVector3 at)
        {
            Crate open = Open(CastleMinerZGame.Instance);
            if (open == null) return false;
            IntVector3 p = open.Location;
            return Math.Abs(p.X - at.X) + Math.Abs(p.Y - at.Y) + Math.Abs(p.Z - at.Z) == 1;
        }

        static bool IsOpen(CastleMinerZGame game, Crate crate)
        {
            Crate open = Open(game);
            return open != null && (ReferenceEquals(open, crate) || open.Location == crate.Location);
        }

        /// <summary>The crate the player is looking into, also while a menu lies over it.</summary>
        static Crate Open(CastleMinerZGame game)
        {
            GameScreen screen = game == null ? null : game.GameScreen;
            if (screen == null || screen.HUD == null || screen._uiGroup == null) return null;
            CrateScreen crates = (CrateScreen)Screen.GetValue(screen.HUD);
            return crates != null && screen._uiGroup.Contains(crates) ? crates.CurrentCrate : null;
        }

        static bool IsGoing(IntVector3 p)
        {
            int when;
            if (!Gone.TryGetValue(p, out when)) return false;
            if (unchecked(Environment.TickCount - when) < GoneMilliseconds) return true;
            Gone.Remove(p);
            return false;
        }

        public static int Count(List<Crate> crates, int id)
        {
            int count = EssenceVault.CountIn(crates, id);
            foreach (Crate crate in crates)
                foreach (InventoryItem item in crate.Inventory)
                    if (item != null && (int)item.ItemClass.ID == id) count += item.StackCount;
            return count;
        }

        /// <summary>The first item that fits, or 0.</summary>
        public static int Find(List<Crate> crates, Predicate<int> fits)
        {
            foreach (Crate crate in crates)
                foreach (InventoryItem item in crate.Inventory)
                    if (item != null && item.StackCount > 0 && fits((int)item.ItemClass.ID)) return (int)item.ItemClass.ID;
            return EssenceVault.FindIn(crates, fits);
        }

        /// <summary>Puts in as many as fit, first onto stacks of the same item. Returns how many.</summary>
        public static int Put(List<Crate> crates, int id, int count)
        {
            InventoryItem.InventoryItemClass kind = InventoryItem.GetClass((InventoryItemIDs)id);
            if (kind == null || count <= 0) return 0;
            int left = count - EssenceVault.PutIn(crates, id, count);
            foreach (Crate crate in crates)
                for (int i = 0; i < crate.Inventory.Length && left > 0; i++)
                {
                    InventoryItem item = crate.Inventory[i];
                    if (item == null || item.ItemClass != kind || item.StackCount >= kind.MaxStackCount) continue;
                    int n = Math.Min(left, kind.MaxStackCount - item.StackCount);
                    item.StackCount += n;
                    left -= n;
                    Set(crate, i, item);
                }
            foreach (Crate crate in crates)
                for (int i = 0; i < crate.Inventory.Length && left > 0; i++)
                {
                    if (crate.Inventory[i] != null) continue;
                    int n = Math.Min(left, kind.MaxStackCount);
                    Set(crate, i, kind.CreateItem(n));
                    left -= n;
                }
            return count - left;
        }

        /// <summary>Takes out as many as there are, up to count. Returns how many.</summary>
        public static int Take(List<Crate> crates, int id, int count)
        {
            int left = count;
            foreach (Crate crate in crates)
                for (int i = 0; i < crate.Inventory.Length && left > 0; i++)
                {
                    InventoryItem item = crate.Inventory[i];
                    if (item == null || (int)item.ItemClass.ID != id) continue;
                    int n = Math.Min(left, item.StackCount);
                    item.StackCount -= n;
                    left -= n;
                    Set(crate, i, item.StackCount > 0 ? item : null);
                }
            if (left > 0) left -= EssenceVault.TakeFrom(crates, id, left);
            return count - left;
        }

        /// <summary>The slot is changed even if the message fails, so that the counts always stay right.</summary>
        static void Set(Crate crate, int slot, InventoryItem item)
        {
            crate.Inventory[slot] = item;
            LocalNetworkGamer me = CastleMinerZGame.Instance.MyNetworkGamer;
            if (me != null) Farm.Guard("Crate message", delegate { ItemCrateMessage.Send(me, item, crate, slot); });
        }

        /// <summary>The game empties a crate at once, but its block goes away a little later. What came in between would be lost.</summary>
        [HarmonyPatch(typeof(DestroyCrateMessage), "Send")]
        static class DestroyPatch
        {
            static void Prefix(IntVector3 location)
            {
                if (!Devices.Active) return;
                Farm.Guard("Crate destroyed", delegate
                {
                    if (Gone.Count > 200) Gone.Clear();
                    Gone[location] = Environment.TickCount;
                });
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// <summary>Items, recipes and balance of the farm machines.</summary>
    public static class Machines
    {
        public const int HarvesterId = 1500, PlanterId = 1501, SpreaderId = 1502, SprinklerId = 1503, CrafterId = 1504;
        public const int FirstUpgradeId = 1510;     // + tier index, 5 = awakened
        public const int Upgrades = 6;

        /// <summary>By number of the upgrade: 0 = none, 1 = Inferium ... 6 = awakened. Reach 1 = 3x3, 7 = 15x15.</summary>
        public static readonly int[] Reach = { 1, 2, 3, 4, 5, 6, 7 };
        public static readonly double[] Speed = { 1, 1.5, 2, 3, 4.5, 7, 10 };
        /// <summary>Extra seconds of growth for each second beside a sprinkler. A can gives 4 to 12.</summary>
        public static readonly double[] WaterSpeed = { 0.25, 0.4, 0.6, 0.8, 1.0, 1.25, 1.5 };

        /// <summary>Fuel is counted in pieces of work: one crop harvested, one seed planted and so on.</summary>
        public const int CoalWork = 40, CoalEssenceWork = 60;       // 4 Coal Essence make 6 coal
        public const int MostFuel = 256 * CoalWork;      // two pieces of Insanium Coal
        public const int CoalEssenceId = Farm.FirstCropEssenceId + 3;

        internal static readonly Machine[] All = { new Harvester(), new Planter(), new Spreader(), new Sprinkler(), new EssenceCrafter(),
            new SeedReprocessor(), new EssenceFurnace(), new OreInfuser(), new SoulExtractor(), new Altarnator(), new EssenceGarden() };

        public static int FuelOf(int id) { return id == CoalEssenceId ? CoalEssenceWork : EssenceCoal.CoalsIn(id) * CoalWork; }

        /// <summary>The upgrade number (1-6) of an item, or 0.</summary>
        public static int UpgradeOf(int id) { return id >= FirstUpgradeId && id < FirstUpgradeId + Upgrades ? id - FirstUpgradeId + 1 : 0; }

        /// <summary>Before Art.Build.</summary>
        public static void Prepare()
        {
            Art.Paint(MachineIcons.White, delegate(Texture2D t) { Machine.White = t; });
            foreach (Machine machine in All)
            {
                Machine m = machine;
                Devices.Add(m);
                Art.Paint(delegate { return MachineIcons.Machine(m); }, delegate(Texture2D t) { m.Icon = t; });
            }
            for (int i = 0; i < Upgrades; i++)
            {
                int tier = i;
                Art.Paint(delegate { return IconPainter.MachineUpgrade(tier); }, delegate(Texture2D t) { UpgradeIcons[tier] = t; });
            }
        }

        static readonly Texture2D[] UpgradeIcons = new Texture2D[Upgrades];

        public static void Register(CastleMinerZGame game)
        {
            Model model = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            foreach (Machine machine in All)
            {
                Machine m = machine;
                FarmItems.Add(model, m.ItemId, m.Name, m.Description, m.Color, m.Icon, delegate(InGameHUD hud)
                {
                    if (Gameplay.FarmingIsOff()) return false;
                    if (!Devices.TryPlace(hud, m)) return false;
                    Gameplay.Play("Place");
                    return true;
                });
            }
            for (int i = 0; i < Upgrades; i++)
            {
                int side = Reach[i + 1] * 2 + 1;
                FarmItems.Add(model, FirstUpgradeId + i, Farm.TierNames[i] + " Machine Upgrade",
                    "Right click a machine to install it. " + side + "x" + side + " blocks, " + Speed[i + 1].ToString("0.#", CultureInfo.InvariantCulture) + "x speed.",
                    Farm.TierColors[i], UpgradeIcons[i], null);
            }
        }

        public static void RegisterRecipes()
        {
            int ingot = Farm.FirstIngotId, essence = Farm.FirstTierEssenceId;
            Make(HarvesterId, FarmRecipes.Of(ingot + 1, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 10), FarmRecipes.Of(Farm.FirstScytheId, 1), FarmRecipes.Of(InventoryItemIDs.Coal, 8));
            Make(PlanterId, FarmRecipes.Of(ingot, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 8), FarmRecipes.Of(Farm.SeedBaseId, 4), FarmRecipes.Of(InventoryItemIDs.Coal, 4));
            Make(SpreaderId, FarmRecipes.Of(ingot + 1, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 8), FarmRecipes.Of(Farm.FertilizedEssenceId, 4), FarmRecipes.Of(InventoryItemIDs.Coal, 4));
            Make(SprinklerId, FarmRecipes.Of(ingot, 3), FarmRecipes.Of(InventoryItemIDs.Copper, 8), FarmRecipes.Of(Farm.FirstCanId, 1));
            Make(CrafterId, FarmRecipes.Of(ingot + 2, 3), FarmRecipes.Of(InventoryItemIDs.Iron, 10), FarmRecipes.Of(InventoryItemIDs.Diamond, 1), FarmRecipes.Of(InventoryItemIDs.Coal, 8));
            ProcessWork.AddRecipes();
            AutoMachine.AddRecipes();
            for (int t = 0; t < Upgrades; t++)
            {
                // The awakened items come from another part of the mod.
                if (InventoryItem.GetClass((InventoryItemIDs)(essence + t)) == null || InventoryItem.GetClass((InventoryItemIDs)(ingot + t)) == null) continue;
                FarmRecipes.AddTo("Machines", "Upgrades", FirstUpgradeId + t, 1, FarmRecipes.Of(ingot + t, 2), FarmRecipes.Of(essence + t, 4),
                    t == 0 ? FarmRecipes.Of(InventoryItemIDs.Iron, 4) : FarmRecipes.Of(FirstUpgradeId + t - 1, 1));
            }
        }

        static void Make(int id, params InventoryItem[] cost) { FarmRecipes.AddTo("Machines", "Farm machines", id, 1, cost); }
    }

    public enum MachineState { Starting, Working, Waiting, NoFuel, Full, NoInput, Off }

    /// <summary>
    /// What all farm machines share: nine slots, fuel, an upgrade, a mode and the clicks. Work never makes an item that has no
    /// room: results go into the slots, and from there into the crates beside the machine.
    /// </summary>
    public abstract class Machine : DeviceKind
    {
        // Places in Device.Data, which is saved: never change them.
        const int FuelAt = 0, UpgradeAt = 1, ModeAt = 2, FacingAt = 3, SoakedAt = 4, SlotsAt = 5;
        public const int Slots = 9, SlotSize = 100;
        /// <summary>The first place in Data for numbers of one kind of machine only.</summary>
        protected const int OwnAt = SlotsAt + Slots * 2;
        const double Rest = 1.0;        // seconds until it looks again after it found nothing to do
        const float Top = 0.35f;        // how fast the moving parts get up to speed

        internal static Texture2D White;
        internal Texture2D Icon;

        public abstract string Description { get; }
        public abstract Color Color { get; }
        /// <summary>Seconds for one piece of work without an upgrade.</summary>
        protected abstract double WorkSeconds { get; }
        protected virtual bool UsesFuel { get { return true; } }
        protected virtual bool HasArea { get { return true; } }
        /// <summary>What is in the slots is a result that goes into the crates. Otherwise it is stock that the machine uses up.</summary>
        protected virtual bool MakesItems { get { return false; } }
        /// <summary>Whether it takes this item as stock.</summary>
        protected virtual bool Accepts(int id) { return false; }
        protected virtual int Modes { get { return 1; } }
        protected virtual string ModeName(int mode) { return ""; }
        protected abstract string Why(MachineState state);
        protected virtual string Why(Device d, MachineState state) { return Why(state); }
        /// <summary>What it is set to, for its text, or null.</summary>
        protected virtual string Choice(Device d) { return Modes > 1 ? ModeName(Mode(d)) : null; }
        /// <summary>What the Mystical Guide says about it, or null.</summary>
        internal virtual string Guide(Device d) { return null; }
        /// <summary>One piece of work. Anything but Working means that there was nothing to do, and says why.</summary>
        internal abstract MachineState Work(Device device, List<Crate> crates);

        internal abstract MachinePart[] Look { get; }
        /// <summary>For the icon, which cannot show what is inside.</summary>
        internal virtual MachinePart[] IconLook { get { return Look; } }
        internal virtual Matrix Move(string part, float angle, float power) { return Matrix.Identity; }

        public override int DataSize { get { return SlotsAt + Slots * 2; } }

        public override bool CanSitOn(BlockTypeEnum block)
        {
            return block == BlockTypeEnum.IronWall || block == BlockTypeEnum.CopperWall || block == BlockTypeEnum.GoldenWall || block == BlockTypeEnum.DiamondWall
                || block == BlockTypeEnum.Rock || block == BlockTypeEnum.Wood;
        }

        /// <summary>Not saved.</summary>
        internal sealed class Run
        {
            public double Ready, Rest, LastWork = -99, LastSeen;
            public MachineState State;
            public int Cursor;              // where in the area it goes on
            public float Angle, Power;      // of the moving parts
            public DevicePart[] Parts;
            public string[] Names;
            public int LookOf = -1;
            public DevicePart[] Extra;      // what lies in it, for the kinds that show that
            public int ExtraOf;
        }

        internal static Run RunOf(Device d) { return (Run)(d.Memo ?? (d.Memo = new Run())); }

        public static int Fuel(Device d) { return d.Data[FuelAt]; }
        public static int Upgrade(Device d) { return Math.Max(0, Math.Min(Machines.Upgrades, d.Data[UpgradeAt])); }
        internal int Mode(Device d) { return d.Data[ModeAt] >= 0 && d.Data[ModeAt] < Modes ? d.Data[ModeAt] : 0; }
        protected static int ReachOf(Device d) { return Machines.Reach[Upgrade(d)]; }

        // ---- the area ----

        protected static int Cells(Device d) { int side = ReachOf(d) * 2 + 1; return side * side * 3; }

        /// <summary>The same blocks as CropField.Around, by number, so that a machine can go on where it stopped.</summary>
        internal static IntVector3 Cell(Device d, int index)
        {
            int reach = ReachOf(d), side = reach * 2 + 1, flat = index % (side * side);
            return new IntVector3(d.At.X + flat % side - reach, d.At.Y + index / (side * side) - 1, d.At.Z + flat / side - reach);
        }

        // ---- slots ----

        internal static int SlotItem(Device d, int slot) { return d.Data[SlotsAt + slot * 2]; }
        internal static int SlotCount(Device d, int slot) { return SlotItem(d, slot) == 0 ? 0 : Math.Max(0, d.Data[SlotsAt + slot * 2 + 1]); }

        static void SetSlot(Device d, int slot, int id, int count)
        {
            d.Data[SlotsAt + slot * 2] = count > 0 ? id : 0;
            d.Data[SlotsAt + slot * 2 + 1] = Math.Max(0, count);
            Devices.Changed();
        }

        static int Most(int id)
        {
            InventoryItem.InventoryItemClass kind = InventoryItem.GetClass((InventoryItemIDs)id);
            return kind == null ? 0 : Math.Min(SlotSize, kind.MaxStackCount);
        }

        internal static bool IsEmpty(Device d)
        {
            for (int i = 0; i < Slots; i++) if (SlotCount(d, i) > 0) return false;
            return true;
        }

        internal static int CountOf(Device d, int id)
        {
            int count = 0;
            for (int i = 0; i < Slots; i++) if (SlotItem(d, i) == id) count += SlotCount(d, i);
            return count;
        }

        /// <summary>Whether all of these fit in together. Items must be different ones.</summary>
        internal static bool HasRoom(Device d, params KeyValuePair<int, int>[] items)
        {
            int free = 0;
            for (int i = 0; i < Slots; i++) if (SlotCount(d, i) == 0) free++;
            foreach (KeyValuePair<int, int> kv in items)
            {
                int most = Most(kv.Key), left = kv.Value;
                if (most == 0) return false;
                for (int i = 0; i < Slots; i++) if (SlotCount(d, i) > 0 && SlotItem(d, i) == kv.Key) left -= Math.Max(0, most - SlotCount(d, i));
                while (left > 0) { free--; left -= most; }
            }
            return free >= 0;
        }

        /// <summary>Puts in as many as fit and returns how many.</summary>
        internal static int Put(Device d, int id, int count)
        {
            int most = Most(id), left = count;
            for (int pass = 0; pass < 2; pass++)        // stacks of the same item first
                for (int i = 0; i < Slots && left > 0; i++)
                {
                    int have = SlotCount(d, i);
                    if (pass == 0 ? have == 0 || SlotItem(d, i) != id : have != 0) continue;
                    int n = Math.Min(left, most - have);
                    if (n <= 0) continue;
                    SetSlot(d, i, id, have + n);
                    left -= n;
                }
            return count - left;
        }

        internal static int Take(Device d, int id, int count)
        {
            int left = count;
            for (int i = 0; i < Slots && left > 0; i++)
            {
                if (SlotItem(d, i) != id) continue;
                int n = Math.Min(left, SlotCount(d, i));
                SetSlot(d, i, id, SlotCount(d, i) - n);
                left -= n;
            }
            return count - left;
        }

        /// <summary>One item of the stock, or from the crates.</summary>
        internal static bool TakeOne(Device d, List<Crate> crates, int id) { return Take(d, id, 1) == 1 || Crates.Take(crates, id, 1) == 1; }

        internal static int FindStock(Device d, List<Crate> crates, Predicate<int> fits)
        {
            for (int i = 0; i < Slots; i++) if (SlotCount(d, i) > 0 && fits(SlotItem(d, i))) return SlotItem(d, i);
            return Crates.Find(crates, fits);
        }

        internal static void Pour(Device d, List<Crate> crates)
        {
            if (crates.Count == 0) return;
            for (int i = 0; i < Slots; i++)
            {
                int count = SlotCount(d, i);
                if (count == 0) continue;
                int moved = Crates.Put(crates, SlotItem(d, i), count);
                if (moved > 0) SetSlot(d, i, SlotItem(d, i), count - moved);
            }
        }

        public override IEnumerable<KeyValuePair<int, int>> Contents(Device d)
        {
            // Essence Coal comes back as its lowest tier, not as coal. Otherwise an essence and a machine would double coal.
            int each = Machines.FuelOf(EssenceCoal.FirstId), soaked = Math.Max(0, Math.Min(d.Data[SoakedAt], Fuel(d))) / each, coal = (Fuel(d) - soaked * each) / Machines.CoalWork;
            if (soaked > 0) yield return new KeyValuePair<int, int>(EssenceCoal.FirstId, soaked);
            if (coal > 0) yield return new KeyValuePair<int, int>((int)InventoryItemIDs.Coal, coal);
            if (Upgrade(d) > 0) yield return new KeyValuePair<int, int>(Machines.FirstUpgradeId + Upgrade(d) - 1, 1);
            for (int i = 0; i < Slots; i++)
                if (SlotCount(d, i) > 0) yield return new KeyValuePair<int, int>(SlotItem(d, i), SlotCount(d, i));
        }

        // ---- work ----

        public override void Tick(Device d, double seconds)
        {
            Run r = RunOf(d);
            if (UsesFuel && Fuel(d) <= 0 && !(MakesItems && !IsEmpty(d))) { r.State = MachineState.NoFuel; return; }
            r.Rest -= seconds;
            if (r.Rest > 0) return;

            List<Crate> crates = Crates.Beside(d.At);
            if (MakesItems) Pour(d, crates);
            double each = WorkSeconds / Machines.Speed[Upgrade(d)];
            bool worked = false;
            r.Ready += seconds;
            while (r.Ready >= each)
            {
                r.State = UsesFuel && Fuel(d) <= 0 ? MachineState.NoFuel : Work(d, crates);
                if (r.State != MachineState.Working)
                {
                    r.Ready = Math.Min(r.Ready, each);
                    r.Rest = Rest;
                    break;
                }
                r.Ready -= each;
                r.LastWork = Devices.Time;
                worked = true;
                if (UsesFuel) Burn(d, 1);
                Devices.Changed();
            }
            if (worked && MakesItems) Pour(d, crates);
        }

        /// <summary>Plain coal burns first.</summary>
        internal static void Burn(Device d, int work) { d.Data[SoakedAt] = Math.Min(d.Data[SoakedAt], d.Data[FuelAt] -= work); }

        // ---- clicks ----

        public override void Placed(InGameHUD hud, Device d)
        {
            // The front turns to the player.
            Vector3 way = hud.ConstructionProbe._end - hud.ConstructionProbe._start;
            d.Data[FacingAt] = (int)Math.Round(Math.Atan2(-way.X, -way.Z) / MathHelper.PiOver2) & 3;
        }

        public override bool RightClick(InGameHUD hud, Device d)
        {
            if (!Wants(hud, d)) return false;
            // While the game writes its files, a click waits for a moment, so that both sides of it end up in the same save.
            Devices.WhenSaved(delegate
            {
                if (Devices.At(d.At) == d && !hud.LocalPlayer.FinalSaveRegistered && Wants(hud, d)) Click(hud, d);
            });
            return true;
        }

        bool Wants(InGameHUD hud, Device d)
        {
            int held = Held(hud);
            return held == (int)InventoryItemIDs.BareHands || UsesFuel && Machines.FuelOf(held) > 0 || Machines.UpgradeOf(held) > 0 || Accepts(held) || SetsMode(held);
        }

        /// <summary>Another item than the bare hand that also changes the mode.</summary>
        protected virtual bool SetsMode(int id) { return false; }

        static int Held(InGameHUD hud)
        {
            InventoryItem held = hud.ActiveInventoryItem;
            return held == null ? (int)InventoryItemIDs.BareHands : (int)held.ItemClass.ID;
        }

        void Click(InGameHUD hud, Device d)
        {
            PlayerInventory inventory = hud.PlayerInventory;
            InventoryItem held = hud.ActiveInventoryItem;
            int id = Held(hud);
            RunOf(d).Rest = 0;
            if (UsesFuel && Machines.FuelOf(id) > 0)
            {
                int n = AddFuel(d, id, held.StackCount);
                if (n == 0) return;
                inventory.Consume(held, n, false);
            }
            else if (Machines.UpgradeOf(id) > 0)
            {
                // Make the old one first: if that fails, nothing has changed.
                int old = Upgrade(d);
                if (old == Machines.UpgradeOf(id)) return;
                InventoryItem back = old == 0 ? null : Gameplay.Make(Machines.FirstUpgradeId + old - 1, 1);
                if (!inventory.Consume(held, 1, false)) return;
                d.Data[UpgradeAt] = Machines.UpgradeOf(id);
                RunOf(d).Cursor = 0;
                Devices.Changed();
                if (back != null) inventory.AddInventoryItem(back, false);      // drops it at the player's feet if there is no room
            }
            else if (Accepts(id))
            {
                int n = Put(d, id, held.StackCount);
                if (n == 0) return;
                inventory.Consume(held, n, false);
            }
            else if (id == (int)InventoryItemIDs.BareHands && !IsEmpty(d))
            {
                if (!TakeOut(inventory, d)) { Console.WriteLine("Your inventory is full."); return; }
            }
            else if (!Choose(hud, d, id)) return;
            Gameplay.Play("Click");
        }

        /// <summary>A click with an empty hand, when no results are inside, or with an item of SetsMode. False if nothing changed.</summary>
        protected virtual bool Choose(InGameHUD hud, Device d, int id)
        {
            if (Modes < 2) return false;
            d.Data[ModeAt] = (Mode(d) + 1) % Modes;
            RunOf(d).State = MachineState.Starting;     // the old words do not fit the new mode
            Devices.Changed();
            return true;
        }

        /// <summary>Burns as many of these as there is room for, and returns how many.</summary>
        internal static int AddFuel(Device d, int id, int count)
        {
            int each = Machines.FuelOf(id), n = each == 0 ? 0 : Math.Min(count, (Machines.MostFuel - Fuel(d)) / each);
            if (n <= 0) return 0;
            d.Data[FuelAt] += n * each;
            if (EssenceCoal.CoalsIn(id) > 1) d.Data[SoakedAt] += n * each;
            Devices.Changed();
            return n;
        }

        /// <summary>Only as much as the player can carry. False if that is nothing.</summary>
        internal static bool TakeOut(PlayerInventory inventory, Device d)
        {
            bool any = false;
            for (int i = 0; i < Slots; i++)
            {
                int id = SlotItem(d, i), n = SlotCount(d, i) == 0 ? 0 : Math.Min(SlotCount(d, i), RoomFor(inventory, id));
                if (n <= 0) continue;
                InventoryItem item = Gameplay.Make(id, n);
                SetSlot(d, i, id, SlotCount(d, i) - n);
                inventory.AddInventoryItem(item, true);
                any = true;
            }
            return any;
        }

        internal static int RoomFor(PlayerInventory inventory, int id)
        {
            InventoryItem.InventoryItemClass kind = InventoryItem.GetClass((InventoryItemIDs)id);
            if (kind == null) return 0;
            int room = 0;
            foreach (InventoryItem item in inventory.Inventory) room += RoomIn(item, kind);
            foreach (InventoryItem item in inventory.TrayManager.Trays) room += RoomIn(item, kind);
            return room;
        }

        static int RoomIn(InventoryItem item, InventoryItem.InventoryItemClass kind)
        {
            return item == null ? kind.MaxStackCount : item.ItemClass == kind ? Math.Max(0, kind.MaxStackCount - item.StackCount) : 0;
        }

        // ---- text ----

        public override string Text(Device d)
        {
            int up = Upgrade(d), side = ReachOf(d) * 2 + 1;
            string text = up == 0 ? Name : Farm.TierNames[up - 1] + " " + Name;
            if (HasArea) text += " " + side + "x" + side;
            string choice = Choice(d);
            if (choice != null) text += " (" + choice + ")";
            MachineState state = RunOf(d).State;
            if (state == MachineState.NoFuel) text += " - no fuel, right-click with coal";
            else if (state == MachineState.Full) text += " - full, right-click with an empty hand";
            else if (state == MachineState.NoInput && Crates.OpenBeside(d.At)) text += " - waits while the crate is open";
            else if (state != MachineState.Starting) text += " - " + Why(d, state);
            return UsesFuel && state != MachineState.NoFuel ? text + ", fuel " + Fuel(d) : text;
        }

        // ---- looks ----

        static readonly Color[] Lamps = { new Color(255, 190, 60), new Color(110, 255, 110), new Color(255, 70, 50) };

        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            Run r = RunOf(d);
            bool busy = r.State == MachineState.Working || r.State == MachineState.Waiting && time - r.LastWork < 2.5;
            int lamp = busy ? 1 : r.State == MachineState.Waiting || r.State == MachineState.Starting ? 0 : 2, look = Upgrade(d) * 8 + lamp * 2 + (busy ? 1 : 0);
            if (r.LookOf != look || r.Parts == null) Dress(r, Upgrade(d), lamp, busy);
            r.LookOf = look;

            float passed = (float)Math.Max(0, Math.Min(0.1, time - r.LastSeen));
            r.LastSeen = time;
            r.Power += Math.Max(-passed / Top / 2, Math.Min(passed / Top / 2, (busy ? 1 : 0) - r.Power));
            r.Angle = (r.Angle + passed * r.Power * (2f + 0.7f * Upgrade(d))) % (MathHelper.TwoPi * 60);
            Matrix turn = Matrix.CreateRotationY(d.Data[FacingAt] * MathHelper.PiOver2);
            for (int i = 0; i < r.Parts.Length; i++) r.Parts[i].Place = Move(r.Names[i], r.Angle, r.Power) * turn;
            return r.Parts;
        }

        /// <summary>Chooses the shapes. Everything stays the same from frame to frame until the upgrade or the state changes.</summary>
        void Dress(Run r, int upgrade, int lamp, bool busy)
        {
            List<DevicePart> parts = new List<DevicePart>();
            List<string> names = new List<string>();
            foreach (MachinePart part in Look)
            {
                MachinePart p = part;
                if (p.When != null && p.When.Value != busy) continue;
                Color tint = p.Name == "lamp" ? Lamps[lamp] : !p.Tinted ? Color.White : upgrade == 0 ? MachineIcons.NoTier : Farm.TierColors[upgrade - 1];
                DevicePart made = new DevicePart();
                made.Key = Name + "/" + p.Name + (p.Name == "lamp" ? "/" + lamp : p.Tinted ? "/" + upgrade : "");
                made.Build = delegate(bool far) { return (far ? p.Far : p.Near).Tinted(tint); };
                made.Texture = White;
                made.Glows = p.Glows;
                parts.Add(made);
                names.Add(p.Name);
            }
            r.Parts = parts.ToArray();
            r.Names = names.ToArray();
        }
    }

    /// <summary>One model of a machine.</summary>
    sealed class MachinePart
    {
        public string Name;
        public Mesh Near, Far;
        public bool Tinted, Glows;
        public bool? When;              // only while it runs, or only while it stands still

        public static MachinePart Of(string name, Mesh near, Mesh far, bool tinted = false, bool glows = false, bool? when = null)
        {
            MachinePart p = new MachinePart();
            p.Name = name; p.Near = near; p.Far = far; p.Tinted = tinted; p.Glows = glows; p.When = when;
            return p;
        }
    }
}

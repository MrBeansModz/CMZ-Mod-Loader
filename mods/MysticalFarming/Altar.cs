using System;
using System.Collections.Generic;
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
    /// <summary>
    /// Altars with eight places around them. Items lie on pedestals, essence stands in vessels, and the wand turns them into something better.
    /// During the show nothing changes: all items stay where they are saved until it is over, and are then swapped in one step.
    /// So whatever interrupts it, nothing is lost.
    /// </summary>
    public static class Altar
    {
        public const int PedestalId = 1540, AltarId = 1541, WandId = 1542, AwakeningId = 1543, VesselId = 1544;

        /// <summary>From the altar's block, in order around it. The odd ones are the corners.</summary>
        public static readonly IntVector3[] Around =
        {
            new IntVector3(3, 0, 0), new IntVector3(2, 0, 2), new IntVector3(0, 0, 3), new IntVector3(-2, 0, 2),
            new IntVector3(-3, 0, 0), new IntVector3(-2, 0, -2), new IntVector3(0, 0, -3), new IntVector3(2, 0, -2)
        };

        internal static readonly PedestalKind Pedestal = new PedestalKind();
        internal static readonly VesselKind Vessel = new VesselKind();
        internal static readonly AltarKind Infusion = new AltarKind(false), Awakening = new AltarKind(true);

        /// <summary>Goes up with every change on any altar, pedestal or vessel, so that texts are made anew only then.</summary>
        internal static int Version;

        public static void Paint() { AltarArt.Paint(); }

        public static void Register(CastleMinerZGame game)
        {
            foreach (DeviceKind kind in new DeviceKind[] { Pedestal, Infusion, Awakening, Vessel }) Devices.Add(kind);
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            Place(lump, PedestalId, "Infusion Pedestal", "Left click stone or metal to build it. Eight of them stand around an altar.", new Color(170, 172, 184), Pedestal);
            Place(lump, AltarId, "Infusion Altar", "Left click stone or metal to build it. Marks show where the pedestals go.", new Color(110, 220, 170), Infusion);
            Place(lump, AwakeningId, "Awakening Altar", "Awakens Supremium Essence, with four pedestals and four vessels.", Farm.TierColors[Farm.AwakenedTier], Awakening);
            Place(lump, VesselId, "Essence Vessel", "Left click stone or metal to build it. Holds " + VesselKind.Capacity + " essence.", new Color(150, 120, 200), Vessel);

            SwungToolClass wand = new SwungToolClass(WandId, game.Content.Load<Model>(@"Props\Weapons\Conventional\Knife\Model"), "Infusion Wand",
                "Left click an altar to choose, right click to lay items and to start.", new Color(120, 235, 180), 0.5f);
            wand.Icon = AltarArt.Icons[WandId];
            wand.BladeScale = 1.2f;
            wand.OnUse = delegate(InGameHUD hud)
            {
                Device looked = Devices.LookedAt(hud);
                AltarKind altar = looked == null ? null : looked.Kind as AltarKind;
                if (altar != null && MayAct(hud)) altar.Choose(looked, delegate(int id) { return CountOf(hud, id); });
                return false;
            };
            CustomItems.Register(wand);
        }

        static void Place(Model model, int id, string name, string text, Color color, DeviceKind kind)
        {
            FarmItems.Add(model, id, name, text, color, AltarArt.Icons[id], delegate(InGameHUD hud)
            {
                if (Gameplay.FarmingIsOff() || !MayAct(hud) || !Devices.TryPlace(hud, kind)) return false;
                Version++;
                Gameplay.Play("Place");
                return true;
            });
        }

        public static void Recipes()
        {
            const string tab = "Altar", group = "Altars";
            FarmRecipes.AddTo(tab, group, PedestalId, 2, FarmRecipes.Of(InventoryItemIDs.RockBlock, 12), FarmRecipes.Of(Farm.FirstIngotId, 2));
            FarmRecipes.AddTo(tab, group, AltarId, 1, FarmRecipes.Of(InventoryItemIDs.RockBlock, 16), FarmRecipes.Of(Farm.FirstIngotId + 1, 4),
                FarmRecipes.Of(InventoryItemIDs.Gold, 4), FarmRecipes.Of(InventoryItemIDs.Diamond, 1));
            FarmRecipes.AddTo(tab, group, WandId, 1, FarmRecipes.Of(InventoryItemIDs.Stick, 2), FarmRecipes.Of(Farm.FirstIngotId + 1, 1), FarmRecipes.Of(Farm.ShardId, 2));
            FarmRecipes.AddTo(tab, group, AwakeningId, 1, FarmRecipes.Of(AltarId, 1), FarmRecipes.Of(Farm.FirstIngotId + 4, 4),
                FarmRecipes.Of(InventoryItemIDs.BloodStoneBlock, 8), FarmRecipes.Of(InventoryItemIDs.Diamond, 4));
            FarmRecipes.AddTo(tab, group, VesselId, 1, FarmRecipes.Of(InventoryItemIDs.RockBlock, 6), FarmRecipes.Of(InventoryItemIDs.SandBlock, 8), FarmRecipes.Of(Farm.FirstIngotId + 3, 1));
        }

        // ---- shared by all kinds ----

        internal static bool IsBase(BlockTypeEnum block)
        {
            switch (block)
            {
                case BlockTypeEnum.Rock: case BlockTypeEnum.Log: case BlockTypeEnum.Wood: case BlockTypeEnum.Sand: case BlockTypeEnum.Snow: case BlockTypeEnum.Ice:
                case BlockTypeEnum.IronWall: case BlockTypeEnum.CopperWall: case BlockTypeEnum.GoldenWall: case BlockTypeEnum.DiamondWall:
                case BlockTypeEnum.BloodStone: case BlockTypeEnum.SpaceRock: case BlockTypeEnum.SpaceRockInventory: return true;
                default: return false;
            }
        }

        /// <summary>False once the inventory was saved for the last time: nothing may move between it and a device then.</summary>
        /// <summary>While the game writes its files, a click waits, so that the altar and the inventory end up in the same save.</summary>
        internal static bool Later(InGameHUD hud, Device d, Action click)
        {
            Devices.WhenSaved(delegate { if (Devices.At(d.At) == d && !hud.LocalPlayer.FinalSaveRegistered) click(); });
            return true;
        }

        internal static bool MayAct(InGameHUD hud) { return !hud.LocalPlayer.FinalSaveRegistered && !Devices.Saving; }

        internal static int CountOf(InGameHUD hud, int id)
        {
            InventoryItem.InventoryItemClass c = InventoryItem.GetClass((InventoryItemIDs)id);
            return c == null ? 0 : hud.PlayerInventory.CountItems(c);
        }

        internal static bool TakeFrom(InGameHUD hud, int id, int count)
        {
            return CountOf(hud, id) >= count && hud.PlayerInventory.Consume(InventoryItem.GetClass((InventoryItemIDs)id), count);
        }

        internal static bool IsWand(InventoryItem item) { return item != null && (int)item.ItemClass.ID == WandId; }

        internal static Pile PileOf(Device d) { return new Pile(d.Data[0], d.Data[1]); }

        internal static void Set(Device d, int id, int count)
        {
            d.Data[0] = count > 0 ? id : 0;
            d.Data[1] = count > 0 ? count : 0;
            Version++;
            Devices.Changed();
        }

        internal static IEnumerable<KeyValuePair<int, int>> ContentsOf(Device d)
        {
            if (!PileOf(d).Empty) yield return new KeyValuePair<int, int>(d.Data[0], d.Data[1]);
        }

        /// <summary>Only an item that is no more than its kind and its number can lie here. The game's weapons also remember wear and ammo.</summary>
        internal static bool CanLie(InventoryItem item)
        {
            int id = (int)item.ItemClass.ID;
            if (id == 0 || item.StackCount <= 0) return false;
            if (item.ItemClass is CustomItemClass) return id != WandId;
            return item.MaxStackCount > 1 && item.ItemClass.ItemSelfDamagePerUse <= 0 && !(item is GunInventoryItem)
                && item.ItemClass.ID != InventoryItemIDs.TeleportStation && item.ItemClass.ID != InventoryItemIDs.SpawnBasic;
        }

        /// <summary>A pedestal or an empty altar: takes back what lies there, or lays down some of the held item.</summary>
        internal static void PutOrTake(InGameHUD hud, Device d)
        {
            if (!PileOf(d).Empty) { TakeBack(hud, d, d.Data[1]); return; }
            InventoryItem held = hud.ActiveInventoryItem;
            if (held == null || !CanLie(held)) return;
            int id = (int)held.ItemClass.ID, portion = AltarRecipes.Portion(id);
            if (held.StackCount < portion)
            {
                Console.WriteLine("It takes " + portion + " " + held.Name + " at a time.");
                Gameplay.Play("Error");
                return;
            }
            Set(d, id, portion);
            hud.PlayerInventory.Consume(held, portion, true);
            Gameplay.Play("Place");
        }

        internal static void TakeBack(InGameHUD hud, Device d, int count)
        {
            if (InventoryItem.GetClass((InventoryItemIDs)d.Data[0]) == null) return;     // its mod is off. It stays.
            InventoryItem item = Gameplay.Make(d.Data[0], count);       // made first: if that fails, it stays
            Set(d, d.Data[0], d.Data[1] - count);
            hud.PlayerInventory.AddInventoryItem(item, false);          // drops it at the player's feet if there is no room
            Gameplay.Play("pickupitem");
        }
    }

    /// <summary>Holds one item. Data: item ID and count.</summary>
    sealed class PedestalKind : DeviceKind
    {
        internal const float ItemHeight = 1.74f;

        public override int Number { get { return 30; } }
        public override int ItemId { get { return Altar.PedestalId; } }
        public override string Name { get { return "Infusion Pedestal"; } }
        public override int DataSize { get { return 2; } }
        public override float Above { get { return 0.95f; } }
        public override bool CanSitOn(BlockTypeEnum block) { return Altar.IsBase(block); }
        public override IEnumerable<KeyValuePair<int, int>> Contents(Device d) { return Altar.ContentsOf(d); }

        public override string Text(Device d)
        {
            Pile p = Altar.PileOf(d);
            return p.Empty ? "Infusion Pedestal\nRight click with an item to lay it down" : p.Text;
        }

        public override bool RightClick(InGameHUD hud, Device d) { return Altar.Later(hud, d, delegate { Click(hud, d); }); }

        bool Click(InGameHUD hud, Device d)
        {
            if (Altar.MayAct(hud) && !Altar.IsWand(hud.ActiveInventoryItem)) Altar.PutOrTake(hud, d);
            return true;
        }

        public override IEnumerable<DevicePart> Parts(Device d, double time) { return AltarScene.Pedestal(d, time); }
    }

    /// <summary>Holds up to 255 of one tier's essence. Data: item ID and count.</summary>
    sealed class VesselKind : DeviceKind
    {
        public const int Capacity = 255;

        public override int Number { get { return 33; } }
        public override int ItemId { get { return Altar.VesselId; } }
        public override string Name { get { return "Essence Vessel"; } }
        public override int DataSize { get { return 2; } }
        public override float Above { get { return 0.95f; } }
        public override bool CanSitOn(BlockTypeEnum block) { return Altar.IsBase(block); }
        public override IEnumerable<KeyValuePair<int, int>> Contents(Device d) { return Altar.ContentsOf(d); }

        internal static bool Fits(int id) { return id >= Farm.FirstTierEssenceId && id <= Farm.FirstTierEssenceId + Farm.AwakenedTier; }

        public override string Text(Device d)
        {
            Pile p = Altar.PileOf(d);
            return p.Empty ? "Essence Vessel\nRight click with the essence of a tier to fill it" : p.Count + " of " + Capacity + " " + AltarRecipes.NameOf(p.Id);
        }

        public override bool RightClick(InGameHUD hud, Device d) { return Altar.Later(hud, d, delegate { Click(hud, d); }); }

        bool Click(InGameHUD hud, Device d)
        {
            InventoryItem held = hud.ActiveInventoryItem;
            if (!Altar.MayAct(hud) || Altar.IsWand(held)) return true;
            Pile inside = Altar.PileOf(d);
            int id = held == null ? 0 : (int)held.ItemClass.ID;
            if (Fits(id) && (inside.Empty || inside.Id == id))
            {
                int more = Math.Min(held.StackCount, Capacity - inside.Count);
                if (more <= 0) { Gameplay.Play("Error"); return true; }
                Altar.Set(d, id, inside.Count + more);
                hud.PlayerInventory.Consume(held, more, true);
                Gameplay.Play("Place");
            }
            else if (!inside.Empty) Altar.TakeBack(hud, d, inside.Count);
            return true;
        }

        public override IEnumerable<DevicePart> Parts(Device d, double time) { return AltarScene.Vessel(d, time); }
    }

    /// <summary>The altar in the middle. Data: item ID and count of what lies on it. Everything else is worked out anew in each session.</summary>
    sealed class AltarKind : DeviceKind
    {
        const double LookAgain = 0.25;

        readonly bool _awakens;
        public AltarKind(bool awakens) { _awakens = awakens; }

        internal bool Awakens { get { return _awakens; } }
        public override int Number { get { return _awakens ? 32 : 31; } }
        public override int ItemId { get { return _awakens ? Altar.AwakeningId : Altar.AltarId; } }
        public override string Name { get { return _awakens ? "Awakening Altar" : "Infusion Altar"; } }
        public override int DataSize { get { return 2; } }
        public override float Above { get { return 0.95f; } }
        public override float Reach { get { return 4.5f; } }
        public override bool CanSitOn(BlockTypeEnum block) { return Altar.IsBase(block); }
        public override IEnumerable<KeyValuePair<int, int>> Contents(Device d) { return Altar.ContentsOf(d); }

        internal double Seconds { get { return _awakens ? 7 : 4.5; } }

        /// <summary>What an altar remembers while the world is open.</summary>
        internal sealed class State
        {
            public AltarRecipe Work, Plan, Last;    // going on now, chosen with the wand, done last
            public double Started, Done = -99;
            public Device[] Lent = new Device[AltarRecipes.Places];     // the pedestals whose items the altar draws now
            public Pile[] Flying = new Pile[AltarRecipes.Places];
            public float[] Marks = new float[AltarRecipes.Places];      // height of the mark of a missing pedestal, or NaN
            public Pile[] Ghosts = new Pile[AltarRecipes.Places + 1];   // what the plan still needs, by place; the last one is the altar
            public string Text;
            public int Version = -1;
            public double LookedAt = -99;
            public readonly AltarScene.Set Scene = new AltarScene.Set();
        }

        internal static State StateOf(Device d)
        {
            State s = d.Memo as State;
            if (s == null)
            {
                d.Memo = s = new State();
                for (int i = 0; i < s.Marks.Length; i++) s.Marks[i] = float.NaN;
            }
            return s;
        }

        internal bool IsVesselPlace(int place) { return _awakens && place % 2 == 0; }

        internal Device Neighbor(Device altar, int place)
        {
            Device d = Devices.At(IntVector3.Add(altar.At, Altar.Around[place]));
            if (d == null || d.BadChecks > 0) return null;
            return IsVesselPlace(place) ? d.Kind is VesselKind ? d : null : d.Kind is PedestalKind ? d : null;
        }

        internal Offering Look(Device altar, out int absent)
        {
            Offering o = new Offering { Center = Altar.PileOf(altar) };
            List<Pile> laid = new List<Pile>(), vessels = new List<Pile>();
            absent = 0;
            for (int i = 0; i < AltarRecipes.Places; i++)
            {
                Device d = Neighbor(altar, i);
                if (d == null) absent++;
                else (IsVesselPlace(i) ? vessels : laid).Add(Altar.PileOf(d));
            }
            o.Laid = laid.ToArray();
            o.Vessels = vessels.ToArray();
            return o;
        }

        // ---- the infusion ----

        internal bool Start(Device altar)
        {
            int absent;
            Offering o = Look(altar, out absent);
            AltarRecipe r = absent > 0 ? null : AltarRecipes.Complete(_awakens, o);
            if (r == null || InventoryItem.GetClass((InventoryItemIDs)r.Result.Id) == null) return false;
            State s = StateOf(altar);
            s.Work = r;
            s.Plan = null;
            s.Started = Devices.Time;
            for (int i = 0; i < AltarRecipes.Places; i++)
            {
                Device d = Neighbor(altar, i);
                s.Flying[i] = Altar.PileOf(d);
                s.Lent[i] = IsVesselPlace(i) ? null : d;
                if (s.Lent[i] != null) d.Memo = altar;
            }
            Altar.Version++;
            return true;
        }

        internal static void Stop(Device altar)
        {
            State s = StateOf(altar);
            s.Work = null;
            Array.Clear(s.Lent, 0, s.Lent.Length);
            Altar.Version++;
        }

        /// <summary>True while the altar draws the pedestal's item on its way. Holds only as long as that altar is there and working.</summary>
        internal static bool IsLent(Device pedestal)
        {
            Device altar = pedestal.Memo as Device;
            State s = altar == null ? null : altar.Memo as State;
            return s != null && s.Work != null && Devices.At(altar.At) == altar && Array.IndexOf(s.Lent, pedestal) >= 0;
        }

        /// <summary>Everything at once and only if all of it is still there. Nothing in here can fail halfway.</summary>
        internal bool Finish(Device altar)
        {
            State s = StateOf(altar);
            AltarRecipe r = s.Work;
            int absent;
            Offering o = Look(altar, out absent);
            Missing missing = r == null || absent > 0 || o.Center.Empty ? null : AltarRecipes.Compare(r, o);
            if (missing == null || !missing.Nothing) return false;
            foreach (Pile p in r.Poured)
                for (int i = 0; i < AltarRecipes.Places; i++)
                {
                    Device vessel = IsVesselPlace(i) ? Neighbor(altar, i) : null;
                    if (vessel == null || vessel.Data[0] != p.Id || vessel.Data[1] < p.Count) continue;
                    Altar.Set(vessel, p.Id, vessel.Data[1] - p.Count);
                    break;
                }
            for (int i = 0; i < AltarRecipes.Places; i++)
                if (!IsVesselPlace(i)) Altar.Set(Neighbor(altar, i), 0, 0);
            Altar.Set(altar, r.Result.Id, r.Result.Count);
            Stop(altar);
            s.Last = r;
            s.Done = Devices.Time;
            return true;
        }

        public override void Tick(Device altar, double seconds)
        {
            State s = StateOf(altar);
            if (s.Work != null && !CastleMinerZGame.Instance.LocalPlayer.FinalSaveRegistered) Advance(altar, s);
            BlockTerrain terrain = BlockTerrain.Instance;
            for (int i = 0; i < AltarRecipes.Places; i++)
            {
                s.Marks[i] = float.NaN;
                if (Neighbor(altar, i) != null) continue;
                IntVector3 at = IntVector3.Add(altar.At, Altar.Around[i]), over = new IntVector3(at.X, at.Y + 1, at.Z);
                if (!CropField.IsLoaded(at)) continue;
                if (terrain.GetBlockWithChanges(at) == BlockTypeEnum.Empty) s.Marks[i] = 0.03f;
                else if (terrain.GetBlockWithChanges(over) == BlockTypeEnum.Empty) s.Marks[i] = 1.03f;
            }
        }

        internal void Advance(Device altar, State s)
        {
            int absent;
            Offering o = Look(altar, out absent);
            Missing missing = absent > 0 || o.Center.Empty ? null : AltarRecipes.Compare(s.Work, o);
            if (missing == null || !missing.Nothing)
            {
                Stop(altar);
                Gameplay.Play("Douse");
            }
            else if (Devices.Time >= s.Started + Seconds && Finish(altar)) Gameplay.Play("Award");
        }

        // ---- the wand and the hand ----

        /// <summary>Left click with the wand: the next thing that can still be made. What the player carries all items for comes first.</summary>
        internal void Choose(Device altar, Func<int, int> carried)
        {
            State s = StateOf(altar);
            if (s.Work != null) return;
            int absent;
            Offering o = Look(altar, out absent);
            List<AltarRecipe> can = new List<AltarRecipe>(), cannot = new List<AltarRecipe>();
            foreach (AltarRecipe r in AltarRecipes.Possible(_awakens, o)) (CanFill(r, o, carried) ? can : cannot).Add(r);
            can.AddRange(cannot);
            if (can.Count == 0) { Gameplay.Play("Error"); return; }
            s.Plan = can[(can.IndexOf(s.Plan) + 1) % can.Count];
            Altar.Version++;
            Gameplay.Play("Click");
        }

        static bool CanFill(AltarRecipe r, Offering o, Func<int, int> carried)
        {
            foreach (KeyValuePair<int, int> kv in AltarRecipes.Sum(AltarRecipes.Compare(r, o), r))
                if (carried(kv.Key) < kv.Value) return false;
            return true;
        }

        /// <summary>Lays down what a recipe still needs, as far as there is some. take removes items from the player, all of them or none.</summary>
        internal int Fill(Device altar, AltarRecipe r, Func<int, int, bool> take)
        {
            int absent, moved = 0;
            Offering o = Look(altar, out absent);
            Missing m = AltarRecipes.Compare(r, o);
            if (m == null) return 0;
            if (m.Center && take(r.Center, 1)) { Altar.Set(altar, r.Center, 1); moved++; }
            foreach (Pile p in m.Laid)
                for (int i = 0; i < AltarRecipes.Places; i++)
                {
                    Device d = IsVesselPlace(i) ? null : Neighbor(altar, i);
                    if (d == null || !Altar.PileOf(d).Empty) continue;
                    if (take(p.Id, p.Count)) { Altar.Set(d, p.Id, p.Count); moved++; }
                    break;
                }
            foreach (Pile p in m.Poured)
            {
                Device best = null;
                for (int i = 0; i < AltarRecipes.Places; i++)
                {
                    Device d = IsVesselPlace(i) ? Neighbor(altar, i) : null;
                    if (d != null && (d.Data[0] == p.Id || best == null && Altar.PileOf(d).Empty)) best = d;
                }
                if (best != null && best.Data[1] + p.Count <= VesselKind.Capacity && take(p.Id, p.Count)) { Altar.Set(best, p.Id, best.Data[1] + p.Count); moved++; }
            }
            return moved;
        }

        public override bool RightClick(InGameHUD hud, Device altar) { return Altar.Later(hud, altar, delegate { Click(hud, altar); }); }

        bool Click(InGameHUD hud, Device altar)
        {
            State s = StateOf(altar);
            if (!Altar.MayAct(hud)) return true;
            if (!Altar.IsWand(hud.ActiveInventoryItem))
            {
                Altar.PutOrTake(hud, altar);
                if (s.Work != null) Stop(altar);
                return true;
            }
            if (s.Work != null) return true;
            if (Start(altar)) { Gameplay.Play("Teleport"); return true; }

            int absent;
            Offering o = Look(altar, out absent);
            List<AltarRecipe> possible = AltarRecipes.Possible(_awakens, o);
            AltarRecipe plan = possible.Contains(s.Plan) ? s.Plan : possible.Count == 1 ? possible[0] : null;
            if (possible.Count == 0 && IsResult(o))
            {
                // The last result: the player gets it, and the same may be made again.
                Altar.TakeBack(hud, altar, o.Center.Count);
                s.Plan = s.Last;
            }
            else if (plan == null || Fill(altar, plan, delegate(int id, int count) { return Altar.TakeFrom(hud, id, count); }) == 0) Gameplay.Play("Error");
            else { s.Plan = plan; Gameplay.Play("Place"); }
            return true;
        }

        // ---- what it says ----

        public override string Text(Device altar)
        {
            State s = StateOf(altar);
            if (s.Work != null) return s.Work.Name + " " + Math.Min(99, (int)(100 * (Devices.Time - s.Started) / Seconds)) + "%";
            Refresh(altar, s);
            return s.Text;
        }

        /// <summary>Works out the text and the ghosts anew when something changed.</summary>
        internal void Refresh(Device altar, State s)
        {
            if (s.Version == Altar.Version && Math.Abs(Devices.Time - s.LookedAt) < LookAgain) return;
            s.Version = Altar.Version;
            s.LookedAt = Devices.Time;
            int absent;
            Offering o = Look(altar, out absent);
            List<AltarRecipe> possible = AltarRecipes.Possible(_awakens, o);
            if (!possible.Contains(s.Plan)) s.Plan = null;
            AltarRecipe ready = absent > 0 ? null : AltarRecipes.Complete(_awakens, o), show = s.Plan ?? (possible.Count == 1 && !Bare(o) ? possible[0] : null);

            for (int i = 0; i < s.Ghosts.Length; i++) s.Ghosts[i] = new Pile();
            Missing m = show == null ? null : AltarRecipes.Compare(show, o);
            if (m != null)
            {
                if (m.Center) s.Ghosts[AltarRecipes.Places] = new Pile(show.Center, 1);
                int next = 0;
                for (int i = 0; i < AltarRecipes.Places && next < m.Laid.Count; i++)
                {
                    Device d = IsVesselPlace(i) ? null : Neighbor(altar, i);
                    if (d != null && Altar.PileOf(d).Empty) s.Ghosts[i] = m.Laid[next++];
                }
            }
            s.Text = Name + "\n" + Say(o, absent, possible, ready, show, m);
        }

        static bool NothingLaid(Offering o) { return Array.TrueForAll(o.Laid, delegate(Pile p) { return p.Empty; }); }
        static bool Bare(Offering o) { return o.Center.Empty && NothingLaid(o); }
        static bool IsResult(Offering o) { return !o.Center.Empty && NothingLaid(o); }

        string Say(Offering o, int absent, List<AltarRecipe> possible, AltarRecipe ready, AltarRecipe show, Missing m)
        {
            if (absent > 0)
                return _awakens ? "Build pedestals and vessels on the marks: " + absent + " missing" : "Build pedestals on the glowing marks: " + absent + " missing";
            if (ready != null && (show == null || show == ready)) return "Makes " + ready.Name + ": right click with the wand";
            if (show != null) return show.Name + ": still needs " + AltarRecipes.Text(AltarRecipes.Sum(m, show));
            if (possible.Count == 0)
                return IsResult(o) ? "Right click to take " + o.Center.Text : "These things make nothing together";
            if (Bare(o)) return "Left click with the wand to choose what to make";
            return "Can become " + possible.Count + " things: left click with the wand to choose";
        }

        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            State s = StateOf(d);
            if (s.Work == null) Refresh(d, s);
            return AltarScene.Altar(this, d, s, time);
        }
    }
}

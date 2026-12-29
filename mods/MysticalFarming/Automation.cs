using System;
using System.Collections.Generic;
using System.Globalization;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>
    /// Machines that work on one long thing at a time, which was chosen by hand: the Altarnator and the Essence Garden.
    /// How far it is gets saved. It stands still while something is missing, and is only over in the moment in which the result has its place.
    /// </summary>
    abstract class AutoMachine : Machine
    {
        public const int AltarnatorId = 1534, GardenId = 1535;
        /// <summary>For one infusion or harvest: eight from a coal.</summary>
        public const int FuelEach = 5;

        // Places in Device.Data, which is saved: never change them.
        const int DoneAt = OwnAt;               // milliseconds of work without an upgrade
        protected const int MoreAt = OwnAt + 1;

        internal static void AddRecipes()
        {
            int ingot = Farm.FirstIngotId;
            FarmRecipes.AddTo("Machines", "Automation", AltarnatorId, 1, FarmRecipes.Of(Altar.AltarId, 1), FarmRecipes.Of(Altar.PedestalId, 8), FarmRecipes.Of(Altar.VesselId, 4), FarmRecipes.Of(ingot + 4, 4));
            FarmRecipes.AddTo("Machines", "Automation", GardenId, 1, FarmRecipes.Of(Machines.PlanterId, 1), FarmRecipes.Of(Machines.HarvesterId, 1), FarmRecipes.Of(ingot + 2, 4), FarmRecipes.Of(InventoryItemIDs.GlassWindowIron, 4));
        }

        protected override bool HasArea { get { return false; } }
        protected override bool MakesItems { get { return true; } }

        /// <summary>For one result without an upgrade.</summary>
        internal abstract double SecondsOf(Device d);
        /// <summary>Working if it can go on, and otherwise why not.</summary>
        protected abstract MachineState Check(Device d);
        /// <summary>Whether the crates matter before the result is there.</summary>
        protected virtual bool NeedsCrates { get { return false; } }

        static readonly List<Crate> NoCrates = new List<Crate>();

        int Total(Device d) { return (int)(SecondsOf(d) * 1000); }
        internal static int Done(Device d) { return Math.Max(0, d.Data[DoneAt]); }
        internal static void SetDone(Device d, int milliseconds) { d.Data[DoneAt] = milliseconds; }
        internal double Share(Device d) { return Math.Min(1, Done(d) / (double)Math.Max(1, Total(d))); }
        protected string Percent(Device d) { return Math.Min(99, (int)(100 * Share(d))) + "%"; }

        public sealed override void Tick(Device d, double seconds)
        {
            Run r = RunOf(d);
            List<Crate> crates = NeedsCrates || !IsEmpty(d) ? Crates.Beside(d.At) : NoCrates;
            Pour(d, crates);
            r.State = Fuel(d) < FuelEach ? MachineState.NoFuel : Check(d);
            if (r.State != MachineState.Working) return;

            int total = Total(d);
            double done = Done(d) + Math.Round(seconds * 1000 * Machines.Speed[Upgrade(d)]);
            while (done >= total)
            {
                if (ReferenceEquals(crates, NoCrates)) crates = Crates.Beside(d.At);
                r.State = Fuel(d) < FuelEach ? MachineState.NoFuel : Work(d, crates);
                if (r.State != MachineState.Working) { done = total; break; }
                Burn(d, FuelEach);
                done -= total;
                Devices.Changed();
                Pour(d, crates);
            }
            // Not a change worth saving at once: like the growth of crops it is written once a minute.
            SetDone(d, (int)done);
        }
    }

    /// <summary>
    /// Does what the Infusion Altar and the Awakening Altar do, with the ingredients in the crates beside it. Until the result is made
    /// everything stays in the crates. Then all of it is taken in one step, and only if the result has room.
    /// </summary>
    sealed class Altarnator : AutoMachine
    {
        public const double Slower = 2;         // than the altars, without an upgrade
        const int MadeAt = MoreAt;              // the item it makes, or 0. The recipe itself may change in later versions

        public override int Number { get { return 46; } }
        public override int ItemId { get { return AltarnatorId; } }
        public override string Name { get { return "Altarnator"; } }
        public override string Description { get { return "Left click a metal wall. Does infusions with what is in a crate beside it. Right click it with what to make. Burns coal."; } }
        public override Color Color { get { return new Color(72, 78, 140); } }
        public override int DataSize { get { return MoreAt + 1; } }
        protected override double WorkSeconds { get { return Altar.Infusion.Seconds * Slower; } }
        protected override bool NeedsCrates { get { return true; } }

        internal override double SecondsOf(Device d)
        {
            AltarRecipe r = Chosen(d);
            return r == null || !r.Awakens ? WorkSeconds : Altar.Awakening.Seconds * Slower;
        }

        // ---- the recipe ----

        internal static AltarRecipe Making(int id)
        {
            return id == 0 || InventoryItem.GetClass((InventoryItemIDs)id) == null ? null : AltarRecipes.All.Find(delegate(AltarRecipe r) { return r.Result.Id == id; });
        }

        internal static AltarRecipe Chosen(Device d) { return Making(d.Data[MadeAt]); }

        /// <summary>What an item in the hand stands for: itself, or the seeds of the crop that gives it or is made of it.</summary>
        internal static AltarRecipe ShownBy(int id)
        {
            AltarRecipe r = Making(id);
            if (r != null || id == 0) return r;
            CropDef crop = Array.Find(Farm.Crops, delegate(CropDef c) { return c.EssenceId == id || c.Soul != null && Souls.JarId(c.Soul.Value) == id; });
            // Guns are left out: their owner may only want to aim.
            if (crop == null && !(InventoryItem.GetClass((InventoryItemIDs)id) is GunInventoryItemClass))
                crop = Array.Find(Farm.Crops, delegate(CropDef c) { return (int)c.Resource == id && c.ResourceYield > 0; });
            return crop == null ? null : Making(crop.SeedId);
        }

        protected override bool SetsMode(int id) { return ShownBy(id) != null; }

        protected override bool Choose(InGameHUD hud, Device d, int id)
        {
            AltarRecipe r = ShownBy(id);
            int made = r == null ? 0 : r.Result.Id;
            if (d.Data[MadeAt] == made) return false;
            d.Data[MadeAt] = made;
            SetDone(d, 0);
            Devices.Changed();
            return true;
        }

        static readonly Dictionary<AltarRecipe, Dictionary<int, int>> Costs = new Dictionary<AltarRecipe, Dictionary<int, int>>();

        /// <summary>Everything that one infusion takes, by item.</summary>
        internal static Dictionary<int, int> CostOf(AltarRecipe r)
        {
            Dictionary<int, int> cost;
            if (!Costs.TryGetValue(r, out cost)) Costs[r] = cost = AltarRecipes.Sum(AltarRecipes.Compare(r, new Offering()), r);
            return cost;
        }

        /// <summary>What the crates lack, or null.</summary>
        static Dictionary<int, int> Lacking(AltarRecipe r, List<Crate> crates)
        {
            Dictionary<int, int> lacking = null;
            foreach (KeyValuePair<int, int> kv in CostOf(r))
            {
                int have = Crates.Count(crates, kv.Key);
                if (have >= kv.Value) continue;
                if (lacking == null) lacking = new Dictionary<int, int>();
                lacking[kv.Key] = kv.Value - have;
            }
            return lacking;
        }

        // ---- work ----

        protected override MachineState Check(Device d)
        {
            AltarRecipe r = Chosen(d);
            return r == null ? MachineState.Waiting : Ready(d, r, Crates.Beside(d.At));
        }

        static MachineState Ready(Device d, AltarRecipe r, List<Crate> crates)
        {
            if (Lacking(r, crates) != null) return MachineState.NoInput;
            return HasRoom(d, new KeyValuePair<int, int>(r.Result.Id, r.Result.Count)) ? MachineState.Working : MachineState.Full;
        }

        internal override MachineState Work(Device d, List<Crate> crates)
        {
            AltarRecipe r = Chosen(d);
            MachineState state = r == null ? MachineState.Waiting : Ready(d, r, crates);
            if (state != MachineState.Working) return state;
            Put(d, r.Result.Id, r.Result.Count);
            foreach (KeyValuePair<int, int> kv in CostOf(r)) Crates.Take(crates, kv.Key, kv.Value);
            return state;
        }

        // ---- text ----

        protected override string Choice(Device d)
        {
            AltarRecipe r = Chosen(d);
            return r == null ? null : r.Name;
        }

        protected override string Why(MachineState state) { return "infusing"; }

        protected override string Why(Device d, MachineState state)
        {
            AltarRecipe r = Chosen(d);
            if (r == null) return "right-click with what it should make";
            if (state == MachineState.Working) return Percent(d);
            Dictionary<int, int> lacking = Lacking(r, Crates.Beside(d.At));
            return lacking == null ? "starting" : "waits\nIt still needs " + AltarRecipes.Text(lacking) + " in a crate beside it";
        }

        internal override string Guide(Device d)
        {
            AltarRecipe r = Chosen(d);
            if (r == null) return "Right click it with the seeds, augment or essence that it should make. The essence of a crop, or what the crop makes, stands for its seeds. An empty hand clears the choice.";
            return AltarRecipes.Text(CostOf(r)) + " make " + r.Result.Count + " " + AltarRecipes.NameOf(r.Result.Id) + " in "
                + (SecondsOf(d) / Machines.Speed[Upgrade(d)]).ToString("0.#", CultureInfo.InvariantCulture) + " seconds. An empty hand clears the choice.";
        }

        // ---- looks ----

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.AltarnatorBody, MachineModels.AltarnatorBodyFar),
            MachinePart.Of("accent", MachineModels.AltarnatorAccent, MachineModels.AltarnatorAccentFar, true),
            MachinePart.Of("lamp", MachineModels.AltarnatorLamp, MachineModels.AltarnatorLampFar, true, true),
            MachinePart.Of("fire", MachineModels.AltarnatorFire, MachineModels.AltarnatorFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.AltarnatorAsh, MachineModels.AltarnatorAshFar, false, false, false),
            MachinePart.Of("orbs", MachineModels.AltarnatorOrbs, MachineModels.AltarnatorOrbsFar, true, true),
            MachinePart.Of("ring", MachineModels.AltarnatorRing, MachineModels.AltarnatorRingFar)
        };
        static readonly MachinePart[] IconShapes = With(Shapes, MachinePart.Of("gem", MachineModels.AltarnatorGem, MachineModels.AltarnatorGemFar, true, true));
        internal override MachinePart[] Look { get { return Shapes; } }
        internal override MachinePart[] IconLook { get { return IconShapes; } }

        internal static MachinePart[] With(MachinePart[] some, MachinePart last)
        {
            MachinePart[] all = new MachinePart[some.Length + 1];
            some.CopyTo(all, 0);
            all[some.Length] = last;
            return all;
        }

        const float Middle = 1.72f;

        internal override Matrix Move(string part, float angle, float power)
        {
            if (part == "ring") return Matrix.CreateRotationY(angle * 0.8f) * Matrix.CreateTranslation(0, Middle, 0);
            if (part == "gem") return Matrix.CreateTranslation(0, Middle, 0);
            if (part == "orbs") return Matrix.CreateTranslation(0, 1.43f + 0.03f * power * (float)Math.Sin(angle * 2), 0);
            return Matrix.Identity;
        }

        /// <summary>What it makes floats in the ring.</summary>
        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            IEnumerable<DevicePart> parts = base.Parts(d, time);
            Texture2D picture = Chosen(d) == null ? null : AltarArt.PictureOf(d.Data[MadeAt]);
            if (picture == null) return parts;
            Run run = RunOf(d);
            if (run.Extra == null) run.Extra = new[] { new DevicePart { Key = AltarScene.Picture.Key, Build = AltarScene.Picture.Build, Glows = true } };
            run.Extra[0].Texture = picture;
            run.Extra[0].Place = Matrix.CreateScale(0.36f) * Matrix.CreateRotationY((float)(time * 0.8 % MathHelper.TwoPi)) * Matrix.CreateTranslation(0, Middle, 0);
            return And(parts, run.Extra);
        }

        internal static IEnumerable<DevicePart> And(IEnumerable<DevicePart> parts, DevicePart[] more)
        {
            foreach (DevicePart p in parts) yield return p;
            foreach (DevicePart p in more) yield return p;
        }
    }

    /// <summary>
    /// One crop in a box, with the rules of the fields: its essence for farmland changes the harvest, the highest crops need the essence of their own tier,
    /// star crops need their crux and take no fertilizer. Seed, essence and crux are never used up.
    /// </summary>
    sealed class EssenceGarden : AutoMachine
    {
        public const double Slower = 2;         // than a crop on the field, without an upgrade
        const int SeedAt = MoreAt, SoilAt = MoreAt + 1, CruxAt = MoreAt + 2;        // item IDs, or 0

        public override int Number { get { return 47; } }
        public override int ItemId { get { return GardenId; } }
        public override string Name { get { return "Essence Garden"; } }
        public override string Description { get { return "Left click a metal wall. Grows the crop whose seed you put in, on the essence of a tier. Harvests into a crate. Burns coal."; } }
        public override Color Color { get { return new Color(112, 172, 146); } }
        public override int DataSize { get { return MoreAt + 3; } }
        protected override double WorkSeconds { get { return Farm.GrowMinutes[0] * 60 * Slower; } }
        internal override double SecondsOf(Device d) { CropDef c = CropOf(d); return c == null ? WorkSeconds : c.GrowSeconds * Slower; }

        internal static CropDef CropOf(Device d) { return Farm.CropAt(d.Data[SeedAt] - Farm.FirstSeedId); }
        /// <summary>The tier index of its soil, or -1.</summary>
        internal static int SoilOf(Device d) { return IsSoil(d.Data[SoilAt]) ? d.Data[SoilAt] - Farm.FirstTierEssenceId : -1; }
        static bool IsSoil(int id) { return id >= Farm.FirstTierEssenceId && id < Farm.FirstTierEssenceId + Farm.AllTiers; }
        static bool IsSeed(int id) { return Farm.CropAt(id - Farm.FirstSeedId) != null; }
        static bool IsCrux(int id) { return id != 0 && Array.Exists(Farm.Crops, delegate(CropDef c) { return c.Crux == id; }); }
        static bool IsFertilizer(int id) { return id == Farm.FertilizerId || id == Farm.FertilizedEssenceId; }

        int StageOf(Device d) { return Crop.StageAt(Share(d), 1); }
        bool Ripe(Device d) { return CropOf(d) != null && Share(d) >= 1; }

        public override IEnumerable<KeyValuePair<int, int>> Contents(Device d)
        {
            List<KeyValuePair<int, int>> all = new List<KeyValuePair<int, int>>(base.Contents(d));
            for (int i = SeedAt; i <= CruxAt; i++) if (d.Data[i] != 0) all.Add(new KeyValuePair<int, int>(d.Data[i], 1));
            // A ripe crop that is dug up gives its essence, as on a field.
            if (Ripe(d)) all.Add(new KeyValuePair<int, int>(CropOf(d).EssenceId, Farm.HarvestAmount(CropOf(d), -1)));
            return all;
        }

        // ---- work ----

        /// <summary>What it needs before the crop grows, or null.</summary>
        internal static string Missing(Device d)
        {
            CropDef c = CropOf(d);
            if (c == null) return "right-click with seeds";
            if (c.NeedsFarmland && SoilOf(d) != c.Tier - 1) return "right-click with " + Farm.TierNames[c.Tier - 1] + " Essence, it grows on nothing else";
            if (SoilOf(d) < 0) return "right-click with the essence of a tier for its soil";
            return c.Crux != 0 && d.Data[CruxAt] != c.Crux ? "right-click with " + Insanium.NameWithArticle(c.Crux) + ", it does not grow without one" : null;
        }

        protected override MachineState Check(Device d) { return Missing(d) == null ? MachineState.Working : MachineState.Waiting; }

        internal override MachineState Work(Device d, List<Crate> crates)
        {
            if (Missing(d) != null) return MachineState.Waiting;
            Crop crop = new Crop { Def = CropOf(d) };
            if (!HasRoom(d, Gameplay.MostOf(crop, SoilOf(d)))) return MachineState.Full;
            Dictionary<int, int> found = new Dictionary<int, int>();
            Gameplay.Roll(crop, SoilOf(d), found);
            foreach (KeyValuePair<int, int> kv in found) Put(d, kv.Key, kv.Value);
            return MachineState.Working;
        }

        // ---- clicks ----

        protected override bool SetsMode(int id) { return IsSeed(id) || IsSoil(id) || IsCrux(id) || IsFertilizer(id); }

        protected override bool Choose(InGameHUD hud, Device d, int id)
        {
            if (IsFertilizer(id)) return Fertilize(hud, d, id == Farm.FertilizerId);
            if (id != (int)InventoryItemIDs.BareHands) return Swap(hud, d, IsSeed(id) ? SeedAt : IsSoil(id) ? SoilAt : CruxAt, id);
            // The seed last: without the others the crop only waits, but a new seed starts from the beginning.
            int at = d.Data[SoilAt] != 0 ? SoilAt : d.Data[CruxAt] != 0 ? CruxAt : SeedAt;
            return d.Data[at] != 0 && Swap(hud, d, at, 0);
        }

        /// <summary>Puts one of the held items in, or nothing for ID 0, and gives back what was there.</summary>
        bool Swap(InGameHUD hud, Device d, int at, int id)
        {
            int old = d.Data[at];
            if (old == id) return false;
            if (at == SeedAt && Ripe(d))
            {
                Console.WriteLine("The crop is ripe. Make room for the harvest first.");
                return false;
            }
            // Make the old one first: if that fails, nothing has changed.
            InventoryItem back = old == 0 ? null : Gameplay.Make(old, 1);
            // Really taken away even where the game gives endless items, because it can be taken out again.
            if (id != 0 && !hud.PlayerInventory.Consume(hud.ActiveInventoryItem, 1, true)) return false;
            d.Data[at] = id;
            if (at == SeedAt) SetDone(d, 0);
            Devices.Changed();
            if (back != null) hud.PlayerInventory.AddInventoryItem(back, false);        // drops it at the player's feet if there is no room
            return true;
        }

        bool Fertilize(InGameHUD hud, Device d, bool fully)
        {
            CropDef c = CropOf(d);
            if (c != null && c.Crux != 0) Console.WriteLine("Fertilizer does nothing for a crop of this kind.");
            if (c == null || c.Crux != 0 || Missing(d) != null || Ripe(d) || !hud.PlayerInventory.Consume(hud.ActiveInventoryItem, 1, false)) return false;
            // One stage, or all of them, as on a field. Rounded up, so that the stage is surely reached.
            SetDone(d, (int)Math.Ceiling(SecondsOf(d) * 1000 * (fully ? Farm.Stages - 1 : StageOf(d) + 1) / (Farm.Stages - 1)));
            Devices.Changed();
            return true;
        }

        // ---- text ----

        protected override string Choice(Device d)
        {
            CropDef c = CropOf(d);
            int soil = SoilOf(d);
            return c == null && soil < 0 ? null : (c == null ? "" : c.Name) + (c != null && soil >= 0 ? " on " : "") + (soil < 0 ? "" : Farm.TierNames[soil]);
        }

        protected override string Why(MachineState state) { return "growing"; }
        protected override string Why(Device d, MachineState state) { return Missing(d) ?? Percent(d) + " grown"; }

        internal override string Guide(Device d)
        {
            if (Missing(d) != null) return "It needs a seed and the essence of a tier for its soil, star crops also their crux. None of them is used up. An empty hand takes them out: first the soil, the seed last.";
            CropDef c = CropOf(d);
            string text = "A harvest every " + Analyzer.Clock(SecondsOf(d) / Machines.Speed[Upgrade(d)]) + " gives " + Farm.HarvestAmount(c, SoilOf(d)) + " " + AltarRecipes.NameOf(c.EssenceId);
            return c.Crux != 0 ? text + ", never a seed. No fertilizer works on it."
                : text + " and a seed in " + ProcessWork.Percent(Farm.SeedChance(c, SoilOf(d))) + " of cases. Right click with fertilizer makes it faster.";
        }

        // ---- looks ----

        static readonly MachinePart[] Shapes =
        {
            MachinePart.Of("body", MachineModels.GardenBody, MachineModels.GardenBodyFar),
            MachinePart.Of("accent", MachineModels.GardenAccent, MachineModels.GardenAccentFar, true),
            MachinePart.Of("lamp", MachineModels.GardenLamp, MachineModels.GardenLampFar, true, true),
            MachinePart.Of("fire", MachineModels.GardenFire, MachineModels.GardenFireFar, false, true, true),
            MachinePart.Of("ash", MachineModels.GardenAsh, MachineModels.GardenAshFar, false, false, false),
            MachinePart.Of("sun", MachineModels.GardenSun, MachineModels.GardenSunFar, false, true, true),
            MachinePart.Of("dim", MachineModels.GardenDim, MachineModels.GardenDimFar, false, false, false)
        };
        static readonly MachinePart[] IconShapes = Altarnator.With(Shapes, MachinePart.Of("plant", MachineModels.GardenPlant, MachineModels.GardenPlantFar));
        internal override MachinePart[] Look { get { return Shapes; } }
        internal override MachinePart[] IconLook { get { return IconShapes; } }

        const float SoilHeight = 1.125f;
        static readonly Matrix OnTray = Matrix.CreateScale(0.66f, 0.6f, 0.66f) * Matrix.CreateTranslation(0, SoilHeight, 0), InTray = Matrix.CreateScale(0.72f) * Matrix.CreateTranslation(0, SoilHeight + 0.02f, 0);
        static readonly Func<bool, VertexPositionColorTexture[]> Bed = Plants.Bed;

        /// <summary>The same soil and the same plant as on a field.</summary>
        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            Run r = RunOf(d);
            int soil = SoilOf(d), stage = StageOf(d);
            CropDef c = CropOf(d);
            int look = ((c == null ? 0 : c.Index + 1) * Farm.Stages + stage) * (Farm.AllTiers + 1) + soil + 1;
            if (r.Extra == null || r.ExtraOf != look)
            {
                List<DevicePart> more = new List<DevicePart>();
                if (soil >= 0) more.Add(new DevicePart { Key = "garden soil", Build = Bed, Texture = Art.Farmland[soil], Place = OnTray });
                if (c != null) more.Add(new DevicePart { Key = "garden plant/" + c.Index + "/" + stage, Build = delegate(bool far) { return Plants.Crop(c, stage, far); }, Texture = Art.PlantSkin, Place = InTray });
                r.Extra = more.ToArray();
                r.ExtraOf = look;
            }
            return Altarnator.And(base.Parts(d, time), r.Extra);
        }
    }
}

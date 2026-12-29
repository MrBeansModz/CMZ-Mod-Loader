using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;

namespace MysticalFarming
{
    /// <summary>Some pieces of one item, lying on a pedestal or in a vessel. ID 0 = nothing.</summary>
    public struct Pile : IEquatable<Pile>
    {
        public readonly int Id, Count;
        public Pile(int id, int count) { Id = id; Count = count; }
        public bool Equals(Pile other) { return Id == other.Id && Count == other.Count; }
        public override bool Equals(object other) { return other is Pile && Equals((Pile)other); }
        public override int GetHashCode() { return Id * 397 ^ Count; }
        public bool Empty { get { return Id == 0 || Count <= 0; } }
        public string Text { get { return (Count == 1 ? "" : Count + " ") + AltarRecipes.NameOf(Id); } }
    }

    /// <summary>What one infusion takes and makes.</summary>
    public sealed class AltarRecipe
    {
        public bool Awakens;            // for the Awakening Altar
        public int Center;              // one of this item on the altar
        public Pile[] Laid;             // one entry for each pedestal that is needed, in the order they are filled
        public Pile[] Poured = new Pile[0];     // taken out of the vessels
        public Pile Result;
        public string Name { get { return Result.Text; } }

        internal string Key()
        {
            List<string> parts = new List<string>();
            foreach (Pile p in Laid) parts.Add(p.Id + "x" + p.Count);
            parts.Sort(StringComparer.Ordinal);
            return (Awakens ? "a" : "i") + Center + ":" + string.Join(",", parts.ToArray());
        }
    }

    /// <summary>What lies on an altar and around it.</summary>
    public sealed class Offering
    {
        public Pile Center;
        public Pile[] Laid = new Pile[0];       // by place, also the empty ones
        public Pile[] Vessels = new Pile[0];
    }

    /// <summary>What an offering still needs for a recipe.</summary>
    public sealed class Missing
    {
        public bool Center;
        public readonly List<Pile> Laid = new List<Pile>(), Poured = new List<Pile>();
        public bool Nothing { get { return !Center && Laid.Count == 0 && Poured.Count == 0; } }
    }

    /// <summary>
    /// The infusions are worked out from the recipes of the crafting screen, so new crops and augments get theirs by themselves:
    /// a seed recipe gives two seeds, an augment takes half of everything, and nine essences make three of the next tier.
    /// Needs no graphics and no world.
    /// </summary>
    public static class AltarRecipes
    {
        public const int Places = 8;                // around an altar
        public const int SeedsMade = 2, EssenceMade = 3;
        public const int AmmoPortion = 25;          // ammo and casings are laid down by the handful
        public const int DustPlaces = 4, AwakenedBonus = 2;

        static List<AltarRecipe> _all;

        /// <summary>Built at the first use, when every part of the mod has added its recipes.</summary>
        public static List<AltarRecipe> All { get { return _all ?? (_all = Build(Recipe.CookBook)); } }

        /// <summary>How many of an item one pedestal holds.</summary>
        public static int Portion(int id)
        {
            return id >= (int)InventoryItemIDs.BrassCasing && id <= (int)InventoryItemIDs.BloodStoneBullets || id == (int)InventoryItemIDs.LaserBullets ? AmmoPortion : 1;
        }

        internal static string NameOf(int id)
        {
            InventoryItem.InventoryItemClass c = InventoryItem.GetClass((InventoryItemIDs)id);
            return c == null ? "Unknown item " + id : c.Name;
        }

        static bool IsBase(int id) { return id == Farm.SeedBaseId || id == Farm.SouliumSeedBaseId; }
        static bool IsTier(int id) { return id >= Farm.FirstTierEssenceId && id <= Farm.FirstTierEssenceId + Farm.AwakenedTier; }
        static bool IsIngot(int id) { return id >= Farm.FirstIngotId && id <= Farm.FirstIngotId + Farm.AwakenedTier; }

        internal static List<AltarRecipe> Build(IEnumerable<Recipe> book)
        {
            HashSet<int> seeds = new HashSet<int>();
            foreach (CropDef c in Farm.Crops) seeds.Add(c.SeedId);
            List<AltarRecipe> all = new List<AltarRecipe>();
            HashSet<string> keys = new HashSet<string>();
            const int awakened = Farm.FirstTierEssenceId + Farm.AwakenedTier;
            foreach (Recipe from in book)
            {
                int made = (int)from.Result.ItemClass.ID;
                List<Pile> cost = new List<Pile>();
                foreach (InventoryItem i in from.Ingredients) cost.Add(new Pile((int)i.ItemClass.ID, i.StackCount));
                AltarRecipe r = null;
                if (seeds.Contains(made)) r = Seed(made, from.Result.StackCount, cost);
                else if (Augments.IsAugment(made)) r = Augment(made, cost);
                else if (IsTier(made) && cost.Count == 1 && cost[0].Id == made - 1 && made != awakened)
                    r = Lay(cost[0].Id, new[] { new Pile(cost[0].Id, Places) }, new Pile(made, EssenceMade));
                else if (made == Insanium.EssenceId) r = Insanium.Infusion(cost);
                else if (made == awakened) r = Awaken(made, from.Result.StackCount, cost);
                if (r == null) continue;
                // Two things made from the same items would never be told apart, so one of them swaps an item for another.
                for (int i = 0; keys.Contains(r.Key()) && i < r.Laid.Length; i++)
                    if (!r.Laid[i].Equals(r.Laid[r.Laid.Length - 1])) r.Laid[i] = r.Laid[r.Laid.Length - 1];
                if (keys.Add(r.Key())) all.Add(r);
                else Log.Warn("[MysticalFarming] No infusion for " + from.Result.Name + ": its items already make something else.");
            }
            return all;
        }

        static AltarRecipe Seed(int made, int count, List<Pile> cost)
        {
            int at = cost.FindIndex(delegate(Pile p) { return IsBase(p.Id) && p.Count == 1; });
            if (at < 0) return null;
            int center = cost[at].Id;
            cost.RemoveAt(at);
            return Lay(center, cost, new Pile(made, count * SeedsMade));
        }

        static AltarRecipe Augment(int made, List<Pile> cost)
        {
            for (int i = 0; i < cost.Count; i++) cost[i] = new Pile(cost[i].Id, (cost[i].Count + 1) / 2);
            // The level before, or an ingot, lies in the middle.
            int at = cost.FindIndex(delegate(Pile p) { return Augments.IsAugment(p.Id); });
            if (at < 0) at = cost.FindIndex(delegate(Pile p) { return IsIngot(p.Id); });
            if (at < 0) return null;
            int center = cost[at].Id;
            cost[at] = new Pile(center, cost[at].Count - 1);
            return Lay(center, cost, new Pile(made, 1));
        }

        /// <summary>By hand all of the essence comes from Supremium. Here the lower tiers do half of the work, and the same dust makes twice as much.</summary>
        static AltarRecipe Awaken(int made, int count, List<Pile> cost)
        {
            int essence = cost.FindIndex(delegate(Pile p) { return p.Id == made - 1; });
            if (cost.Count != 2 || essence < 0) return null;
            Pile top = cost[essence], dust = cost[1 - essence];
            AltarRecipe r = Lay(top.Id, new[] { new Pile(dust.Id, DustPlaces) }, new Pile(made, Math.Max(1, count * DustPlaces * AwakenedBonus / dust.Count)));
            r.Awakens = true;
            int each = Math.Max(1, top.Count * DustPlaces / dust.Count / 2);
            r.Poured = new Pile[4];
            for (int i = 0; i < 4; i++) r.Poured[i] = new Pile(top.Id - 3 + i, each);
            return r;
        }

        /// <summary>Spreads items over the pedestals. If there are too many, the most common one is cut down first.</summary>
        internal static AltarRecipe Lay(int center, IList<Pile> cost, Pile result)
        {
            int[] places = new int[cost.Count];
            int sum = 0;
            for (int i = 0; i < places.Length; i++) sum += places[i] = (cost[i].Count + Portion(cost[i].Id) - 1) / Portion(cost[i].Id);
            for (; sum > Places; sum--)
            {
                int most = 0;
                for (int i = 1; i < places.Length; i++) if (places[i] >= places[most]) most = i;
                places[most]--;
            }
            List<Pile> laid = new List<Pile>();
            for (int i = 0; i < places.Length; i++)
                for (int k = 0; k < places[i]; k++) laid.Add(new Pile(cost[i].Id, Portion(cost[i].Id)));
            return new AltarRecipe { Center = center, Laid = laid.ToArray(), Result = result };
        }

        // ---- matching ----

        /// <summary>What is still missing, or null if something lies there that the recipe has no use for.</summary>
        public static Missing Compare(AltarRecipe r, Offering o)
        {
            Missing missing = new Missing();
            if (o.Center.Empty) missing.Center = true;
            else if (o.Center.Id != r.Center || o.Center.Count != 1) return null;
            missing.Laid.AddRange(r.Laid);
            foreach (Pile p in o.Laid)
                if (!p.Empty && !missing.Laid.Remove(p)) return null;
            foreach (Pile p in r.Poured)
            {
                int most = 0;
                foreach (Pile v in o.Vessels) if (v.Id == p.Id) most = Math.Max(most, v.Count);
                if (most < p.Count) missing.Poured.Add(new Pile(p.Id, p.Count - most));
            }
            return missing;
        }

        /// <summary>Everything that the offering is, or can still become.</summary>
        public static List<AltarRecipe> Possible(bool awakens, Offering o)
        {
            return All.FindAll(delegate(AltarRecipe r) { return r.Awakens == awakens && Compare(r, o) != null; });
        }

        /// <summary>The one that has all it needs, or null.</summary>
        public static AltarRecipe Complete(bool awakens, Offering o)
        {
            return All.Find(delegate(AltarRecipe r)
            {
                Missing m = r.Awakens == awakens && !o.Center.Empty ? Compare(r, o) : null;
                return m != null && m.Nothing;
            });
        }

        internal static Dictionary<int, int> Sum(Missing m, AltarRecipe r)
        {
            Dictionary<int, int> sum = new Dictionary<int, int>();
            List<Pile> all = new List<Pile>(m.Laid);
            all.AddRange(m.Poured);
            if (m.Center) all.Insert(0, new Pile(r.Center, 1));
            foreach (Pile p in all)
            {
                int before;
                sum.TryGetValue(p.Id, out before);
                sum[p.Id] = before + p.Count;
            }
            return sum;
        }

        internal static string Text(Dictionary<int, int> sum)
        {
            List<string> parts = new List<string>();
            foreach (KeyValuePair<int, int> kv in sum) parts.Add(kv.Value + " " + NameOf(kv.Key));
            return string.Join(", ", parts.ToArray());
        }
    }
}

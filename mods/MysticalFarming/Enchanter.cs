using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>The device where essence turns into enchantments. It holds nothing: tools stay in the hand, and what they get is in Enchanting.</summary>
    public static class Enchanter
    {
        public const int ItemId = 1660;
        static readonly Color Violet = new Color(150, 110, 235);
        static Texture2D _icon;
        internal static readonly EnchanterKind Kind = new EnchanterKind();

        internal static void Paint() { Art.Paint(DrawIcon, delegate(Texture2D t) { _icon = t; }); }

        internal static void Register(CastleMinerZGame game)
        {
            Devices.Add(Kind);
            FarmItems.Add(game.Content.Load<Model>(@"Props\Items\Ore\Model"), ItemId, Kind.Name,
                "Enchants all your essence tools of one kind, for essence. They stay when you lose or upgrade a tool.", Violet, _icon, delegate(InGameHUD hud)
                {
                    if (Gameplay.FarmingIsOff() || !Altar.MayAct(hud) || !Devices.TryPlace(hud, Kind)) return false;
                    Gameplay.Play("Place");
                    return true;
                });
        }

        internal static void AddRecipes()
        {
            FarmRecipes.AddTo("Altar", "Enchanting", ItemId, 1, FarmRecipes.Of(InventoryItemIDs.LogBlock, 12), FarmRecipes.Of(Farm.FirstIngotId + 2, 4),
                FarmRecipes.Of(Farm.SouliumDustId, 4), FarmRecipes.Of(InventoryItemIDs.Diamond, 2));
        }

        /// <summary>Drawn from its model, as the machines are.</summary>
        internal static Color[] DrawIcon()
        {
            const int big = MachineIcons.Big;
            Color[] px = new Color[big * big];
            float[] depth = new float[px.Length];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;
            Matrix view = Matrix.CreateLookAt(new Vector3(1.9f, 3.0f, 3.4f), new Vector3(0, 0.70f, 0), Vector3.Up) * Matrix.CreateOrthographic(1.95f, 1.95f, 0.1f, 10);
            MachineIcons.Fill(EnchantModels.Enchanter.Corners, view, px, depth);
            MachineIcons.Fill(EnchantModels.EnchanterGlow.Corners, view, px, depth);
            MachineIcons.Outline(px, 9);
            for (int size = big; size > 64; size /= 2) px = IconPainter.Halve(px, size);
            return px;
        }
    }

    /// <summary>Data: which way it faces. What is chosen is only for the moment and is not saved.</summary>
    sealed class EnchanterKind : DeviceKind
    {
        const int FacingAt = 0;
        const double AskSeconds = 4;        // for the second click that takes an enchantment off
        const float PictureAt = 1.86f;

        sealed class State
        {
            public EnchantGear Gear;
            public int Tool, Index;         // the item that was held, and the place in Enchanting.For
            public double Asked = -99, Done = -99;
            public string Text;
            public int Version = -1;
            public readonly AltarScene.Set Scene = new AltarScene.Set();

            public EnchantDef Chosen { get { return Enchanting.For(Gear)[Index]; } }
        }

        static readonly AltarScene.Shape Body = Shape("enchanter", EnchantModels.Enchanter, EnchantModels.EnchanterFar), Glow = Shape("enchanter glow", EnchantModels.EnchanterGlow, EnchantModels.EnchanterGlowFar);

        static AltarScene.Shape Shape(string key, Mesh near, Mesh far) { return new AltarScene.Shape { Key = key, Build = delegate(bool distant) { return (distant ? far : near).Corners; } }; }

        public override int Number { get { return 40; } }
        public override int ItemId { get { return Enchanter.ItemId; } }
        public override string Name { get { return "Enchanter"; } }
        public override int DataSize { get { return 1; } }
        public override float Above { get { return 0.6f; } }
        public override float Reach { get { return 2.2f; } }
        public override bool CanSitOn(BlockTypeEnum block) { return Altar.IsBase(block); }

        public override void Placed(InGameHUD hud, Device d)
        {
            // The front turns to the player.
            Vector3 way = hud.ConstructionProbe._end - hud.ConstructionProbe._start;
            d.Data[FacingAt] = (int)Math.Round(Math.Atan2(-way.X, -way.Z) / MathHelper.PiOver2) & 3;
        }

        static State Of(Device d) { return (State)(d.Memo ?? (d.Memo = new State())); }

        // ---- clicks ----

        public override bool RightClick(InGameHUD hud, Device d) { return Altar.Later(hud, d, delegate { if (Altar.MayAct(hud)) Click(hud, d); }); }

        static void Click(InGameHUD hud, Device d)
        {
            State s = Of(d);
            InventoryItem held = hud.ActiveInventoryItem;
            int id = held == null ? 0 : (int)held.ItemClass.ID;
            EnchantGear gear = Enchanting.GearOf(id);
            bool ok = false;
            if (!Enchanting.Active) Console.WriteLine("Enchantments are off in this world.");
            else if (gear != EnchantGear.None) ok = Choose(s, gear, id);
            else if (s.Gear == EnchantGear.None) Console.WriteLine("Right click it with an essence tool or weapon first.");
            else if (id >= Farm.FirstTierEssenceId && id <= Farm.FirstTierEssenceId + Farm.AwakenedTier) ok = Buy(hud, s, id);
            else if (id == 0) ok = TakeOff(hud, s);
            s.Version = -1;
            Gameplay.Play(ok ? s.Done == Devices.Time ? "Award" : "Click" : "Error");
        }

        /// <summary>Another kind of tool starts with its first enchantment, the same kind goes on to the next one.</summary>
        static bool Choose(State s, EnchantGear gear, int tool)
        {
            s.Index = s.Gear == gear ? (s.Index + 1) % Enchanting.For(gear).Count : 0;
            s.Gear = gear;
            s.Tool = tool;
            s.Asked = -99;
            return true;
        }

        static bool Buy(InGameHUD hud, State s, int essence)
        {
            EnchantDef d = s.Chosen;
            int level = Enchanting.Level(s.Gear, d.Kind);
            Func<int, int> have = delegate(int id) { return Altar.CountOf(hud, id); };
            string refusal = Enchanting.Refusal(s.Gear, d, have);
            // Only the kind of essence in the hand is ever spent.
            if (refusal == null && d.Price(level + 1).Id != essence) refusal = d.NameOf(level + 1) + " costs " + d.Price(level + 1).Text + ".";
            s.Asked = -99;
            if (refusal != null) { Console.WriteLine(refusal); return false; }
            if (!Enchanting.Buy(s.Gear, d, have, delegate(int id, int count) { return Altar.TakeFrom(hud, id, count); })) return false;
            s.Done = Devices.Time;
            Console.WriteLine("All your " + Enchanting.Many(s.Gear) + " in this world now have " + d.NameOf(level + 1) + ".");
            return true;
        }

        static bool TakeOff(InGameHUD hud, State s)
        {
            EnchantDef d = s.Chosen;
            int level = Enchanting.Level(s.Gear, d.Kind);
            if (level == 0) return false;
            if (Devices.Time - s.Asked > AskSeconds)
            {
                s.Asked = Devices.Time;
                return true;
            }
            s.Asked = -99;
            // Where essence is never used up, it does not come back either.
            if (!Enchanting.TakeOff(s.Gear, d, !CastleMinerZGame.Instance.InfiniteResourceMode, delegate(InventoryItem item) { hud.PlayerInventory.AddInventoryItem(item, false); })) return false;
            Console.WriteLine(d.NameOf(level) + " is gone from your " + Enchanting.Many(s.Gear) + ".");
            return true;
        }

        // ---- what it says ----

        public override string Text(Device d)
        {
            State s = Of(d);
            bool asks = Devices.Time - s.Asked <= AskSeconds;
            if (!asks && s.Asked >= 0) { s.Asked = -99; s.Version = -1; }
            if (s.Version == Enchanting.Version && s.Text != null) return s.Text;
            s.Version = Enchanting.Version;
            return s.Text = !Enchanting.Active ? "Enchanter\nEnchantments are off in this world"
                : s.Gear == EnchantGear.None ? "Enchanter\nRight click with an essence tool or weapon to choose what to enchant"
                : Say(s.Gear, s.Chosen, asks);
        }

        internal static string Say(EnchantGear gear, EnchantDef d, bool asks)
        {
            List<string> has = new List<string>();
            foreach (EnchantDef one in Enchanting.For(gear))
            {
                int l = Enchanting.Level(gear, one.Kind);
                if (l > 0) has.Add(one.NameOf(l));
            }
            string many = Enchanting.Many(gear), text = "All your " + many + ": " + (has.Count == 0 ? "no enchantments yet" : string.Join(", ", has.ToArray())) + " (" + has.Count + " of " + Enchanting.MostPerGear + ")\n";
            int level = Enchanting.Level(gear, d.Kind);
            if (asks) return text + "Right click again to take off " + d.NameOf(level) + ". Half of its essence comes back.";
            bool best = level == d.Levels, full = level == 0 && has.Count >= Enchanting.MostPerGear;
            text += d.NameOf(best ? level : level + 1) + ": " + d.TextOf(best ? level : level + 1) + "\n";
            text += best ? "This is its best level." : full ? "No room: take one off first." : "Right click with " + d.Price(level + 1).Text + " to get it.";
            return text + " With the tool: next one." + (level > 0 ? " With an empty hand: take it off." : "");
        }

        // ---- what it looks like ----

        static float Wave(double time, double speed) { return 0.5f + 0.5f * (float)Math.Sin(time * speed); }

        static Texture2D PictureOf(int id)
        {
            ICustomItemClass item = InventoryItem.GetClass((InventoryItemIDs)id) as ICustomItemClass;
            return item == null || item.Icon == null || item.Icon.IsDisposed ? null : item.Icon;
        }

        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            State s = Of(d);
            AltarScene.Set set = s.Scene;
            set.Clear();
            Matrix turn = Matrix.CreateRotationY(d.Data[FacingAt] * MathHelper.PiOver2);
            float after = (float)(time - s.Done);
            bool burst = after >= 0 && after < 1.2f;
            set.Add(Body, Machine.White, turn, Vector3.One, false, false);
            set.Add(Glow, Machine.White, turn, new Vector3(0.80f + 0.20f * Wave(time, 1.6) + (burst ? 0.5f * (1 - after / 1.2f) : 0)), true, false);
            Texture2D tool = s.Gear == EnchantGear.None ? null : PictureOf(s.Tool);
            if (tool == null) return set.Now;

            Vector3 at = new Vector3(0, PictureAt + 0.03f * (float)Math.Sin(time * 1.5), 0), violet = new Vector3(0.70f, 0.48f, 1f);
            set.Add(AltarScene.Picture, tool, Matrix.CreateScale(0.42f) * Matrix.CreateRotationY((float)(time * 0.8)) * Matrix.CreateTranslation(at), Vector3.One, true, false);
            set.Add(AltarScene.Star, AltarArt.Star, Matrix.CreateScale(burst ? 2.2f - after : 1.0f) * Matrix.CreateTranslation(at), violet * (burst ? 1.1f - 0.7f * after / 1.2f : 0.25f), true, true);
            // One spark goes around it for each enchantment.
            int count = Enchanting.Count(s.Gear);
            for (int i = 0; i < count; i++)
            {
                double a = time * 1.4 + i * MathHelper.TwoPi / count;
                set.Add(AltarScene.Star, AltarArt.Star, Matrix.CreateScale(0.20f) * Matrix.CreateTranslation(at + new Vector3(0.34f * (float)Math.Cos(a), 0.06f * (float)Math.Sin(a * 2), 0.34f * (float)Math.Sin(a))), violet, true, true);
            }
            if (burst) set.Add(AltarScene.Disc, AltarArt.Circle, Matrix.CreateScale(0.6f + 1.8f * after) * Matrix.CreateTranslation(0, 1.12f, 0), violet * (1 - after / 1.2f), true, true);
            return set.Now;
        }
    }
}

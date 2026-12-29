using System;
using System.Collections.Generic;
using System.Globalization;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing.UI;
using DNA.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace MysticalFarming
{
    /// <summary>
    /// All essence in the vaults of a world: one entry of the device file that is no block. So it is always saved in the same moment as the
    /// machines, and digging up, blowing up or losing a vault never touches what is inside: any other vault opens it again.
    /// </summary>
    public sealed class VaultStore : DeviceKind
    {
        public const int Kinds = 160, Most = 10000;     // of each
        static readonly IntVector3 Nowhere = new IntVector3(1000000000, 0, 1000000000);

        public override int Number { get { return 43; } }
        public override int ItemId { get { return Blocks.VaultId; } }
        public override string Name { get { return "Essence Vault"; } }
        public override int DataSize { get { return Kinds * 2; } }      // pairs of item ID and count, without gaps
        public override bool CanSitOn(BlockTypeEnum block) { return true; }
        public override bool DrawnElsewhere { get { return true; } }

        static HashSet<int> _known;
        static List<int> _order;

        /// <summary>Every essence, in the order of the vault's screen: tiers, Fertilized Essence, crops.</summary>
        public static List<int> Order
        {
            get
            {
                if (_order != null) return _order;
                List<int> all = new List<int>();
                for (int t = 0; t < Farm.AllTiers; t++) all.Add(Extra.Essence(t));
                all.Add(Insanium.EssenceId);
                all.Add(Farm.FertilizedEssenceId);
                foreach (CropDef c in Farm.Crops) if (!all.Contains(c.EssenceId)) all.Add(c.EssenceId);
                _known = new HashSet<int>(all);
                return _order = all;
            }
        }

        public static bool Takes(int id) { return Order != null && _known.Contains(id); }

        static Device Entry(bool make) { return Devices.Shared(Blocks.Store, Nowhere, make); }

        static int Place(Device d, int id)
        {
            for (int i = 0; i < Kinds && d.Data[i * 2] != 0; i++) if (d.Data[i * 2] == id) return i * 2;
            return -1;
        }

        public static int Count(int id)
        {
            Device d = Entry(false);
            int at = d == null ? -1 : Place(d, id);
            return at < 0 ? 0 : Math.Max(0, d.Data[at + 1]);
        }

        public static void Sum(out long pieces, out int kinds)
        {
            pieces = kinds = 0;
            Device d = Entry(false);
            for (int i = 0; d != null && i < Kinds && d.Data[i * 2] != 0; i++) { pieces += d.Data[i * 2 + 1]; kinds++; }
        }

        /// <summary>How many more of it fit in, and where.</summary>
        static int Room(int id, out Device d, out int at)
        {
            d = Takes(id) ? Entry(true) : null;
            at = -1;
            if (d == null) return 0;
            at = Place(d, id);
            for (int i = 0; at < 0 && i < Kinds; i++) if (d.Data[i * 2] == 0) at = i * 2;
            return at < 0 ? 0 : Math.Max(0, Most - Math.Max(0, d.Data[at + 1]));
        }

        /// <summary>Puts in as many as fit and returns how many.</summary>
        public static int Put(int id, int count)
        {
            Device d;
            int at, n = Math.Min(count, Room(id, out d, out at));
            if (n <= 0) return 0;
            d.Data[at] = id;
            d.Data[at + 1] = Math.Max(0, d.Data[at + 1]) + n;
            Devices.Changed();
            return n;
        }

        /// <summary>Takes out as many as there are, up to count. Returns how many.</summary>
        public static int Take(int id, int count)
        {
            Device d = Entry(false);
            int at = d == null ? -1 : Place(d, id), n = at < 0 ? 0 : Math.Min(count, d.Data[at + 1]);
            if (n <= 0) return 0;
            d.Data[at + 1] -= n;
            if (d.Data[at + 1] == 0)
            {
                // The last one fills the gap.
                int last = at;
                while (last + 2 < d.Data.Length && d.Data[last + 2] != 0) last += 2;
                d.Data[at] = d.Data[last];
                d.Data[at + 1] = d.Data[last + 1];
                d.Data[last] = d.Data[last + 1] = 0;
            }
            Devices.Changed();
            return n;
        }

        public static int First(Predicate<int> fits)
        {
            Device d = Entry(false);
            for (int i = 0; d != null && i < Kinds && d.Data[i * 2] != 0; i++) if (d.Data[i * 2 + 1] > 0 && fits(d.Data[i * 2])) return d.Data[i * 2];
            return 0;
        }

        // ---- between the vault and the inventory ----

        /// <summary>From one stack of the player. Returns how many went in.</summary>
        internal static int PutStack(PlayerInventory inventory, InventoryItem item)
        {
            Device d;
            int at, id = (int)item.ItemClass.ID, n = Math.Min(item.StackCount, Room(id, out d, out at));
            // Really taken away even where the game gives endless items, because they can be taken out again.
            if (n <= 0 || !inventory.Consume(item, n, true)) return 0;
            return Put(id, n);
        }

        /// <summary>Everything of one essence that the player carries, or of all for id 0.</summary>
        internal static int PutAll(PlayerInventory inventory, int id)
        {
            List<InventoryItem> stacks = new List<InventoryItem>();
            foreach (InventoryItem item in inventory.TrayManager.Trays) stacks.Add(item);
            stacks.AddRange(inventory.Inventory);
            int all = 0;
            foreach (InventoryItem item in stacks)
                if (item != null && item.StackCount > 0 && (id == 0 || (int)item.ItemClass.ID == id)) all += PutStack(inventory, item);
            return all;
        }

        /// <summary>Only as much as the player can carry. Returns how many.</summary>
        internal static int TakeStack(PlayerInventory inventory, int id, int count)
        {
            InventoryItem.InventoryItemClass kind = InventoryItem.GetClass((InventoryItemIDs)id);
            int n = kind == null ? 0 : Math.Min(Math.Min(count, kind.MaxStackCount), Math.Min(Count(id), Machine.RoomFor(inventory, id)));
            if (n <= 0) return 0;
            // Make the item first: if that fails, all of it stays inside.
            InventoryItem item = Gameplay.Make(id, n);
            if (Take(id, n) != n) return 0;
            inventory.AddInventoryItem(item, false);
            return n;
        }
    }

    /// <summary>A door to the essence of this world. Machines beside it use it like a crate, but only for essence.</summary>
    public sealed class EssenceVault : DeviceKind
    {
        const int FacingAt = 0;

        public override int Number { get { return 42; } }
        public override int ItemId { get { return Blocks.VaultId; } }
        public override string Name { get { return "Essence Vault"; } }
        public override int DataSize { get { return 1; } }
        public override bool CanSitOn(BlockTypeEnum block) { return SoulGear.CanSitOn(block); }
        public override float Above { get { return 0.95f; } }

        public override void Placed(InGameHUD hud, Device d)
        {
            // The door turns to the player.
            Vector3 way = hud.ConstructionProbe._end - hud.ConstructionProbe._start;
            d.Data[FacingAt] = (int)Math.Round(Math.Atan2(-way.X, -way.Z) / MathHelper.PiOver2) & 3;
        }

        internal static string Digits(long n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        public override string Text(Device d)
        {
            long pieces;
            int kinds;
            VaultStore.Sum(out pieces, out kinds);
            InGameHUD hud = InGameHUD.Instance;
            return Name + ": " + (kinds == 0 ? "empty" : Digits(pieces) + " essence of " + kinds + (kinds == 1 ? " kind" : " kinds"))
                + (hud != null && VaultStore.Takes(SoulGear.Held(hud)) ? " (right-click: put in)" : " (right-click: open)");
        }

        public override string Help
        {
            get
            {
                return "All vaults of this world open the same store: up to " + Digits(VaultStore.Most) + " of each essence. Machines beside a vault put essence in and take it out, like a crate. "
                    + "Digging it up drops only the vault. The essence stays safe inside, and the next vault you place opens it again.";
            }
        }

        public override bool RightClick(InGameHUD hud, Device d)
        {
            if (VaultStore.Takes(SoulGear.Held(hud)))
            {
                SoulGear.WhenSaved(hud, d, delegate
                {
                    InventoryItem held = hud.ActiveInventoryItem;
                    if (held == null || !VaultStore.Takes((int)held.ItemClass.ID)) return;
                    if (VaultStore.PutStack(hud.PlayerInventory, held) == 0) { Console.WriteLine("The vault is full of this essence."); return; }
                    Gameplay.Play("Place");
                });
                return true;
            }
            CastleMinerZGame.Instance.GameScreen._uiGroup.PushScreen(new VaultScreen(CastleMinerZGame.Instance, hud, d));
            Gameplay.Play("Click");
            return true;
        }

        // ---- as a crate ----

        static Crate _asCrate;

        /// <summary>Stands for the vault in a list of crates. It has no slots, so that nothing treats it as a real one.</summary>
        static Crate AsCrate { get { return _asCrate ?? (_asCrate = new Crate(new IntVector3(1000000000, 0, 1000000000)) { Inventory = new InventoryItem[0] }); } }

        internal static void AddBeside(IntVector3 at, IntVector3[] sides, List<Crate> crates)
        {
            foreach (IntVector3 side in sides)
            {
                Device d = Devices.At(new IntVector3(at.X + side.X, at.Y + side.Y, at.Z + side.Z));
                if (d == null || d.Kind != Blocks.Vault || d.BadChecks > 0) continue;
                crates.Add(AsCrate);        // once: all vaults are the same
                return;
            }
        }

        static bool Has(List<Crate> crates) { return _asCrate != null && crates.Count > 0 && ReferenceEquals(crates[crates.Count - 1], _asCrate); }
        internal static int CountIn(List<Crate> crates, int id) { return Has(crates) ? VaultStore.Count(id) : 0; }
        internal static int FindIn(List<Crate> crates, Predicate<int> fits) { return Has(crates) ? VaultStore.First(fits) : 0; }
        internal static int PutIn(List<Crate> crates, int id, int count) { return Has(crates) ? VaultStore.Put(id, count) : 0; }
        internal static int TakeFrom(List<Crate> crates, int id, int count) { return Has(crates) ? VaultStore.Take(id, count) : 0; }

        // ---- looks ----

        static readonly GearShape Body = new GearShape("vault", BlockModels.Vault, BlockModels.VaultFar, null, false), Gems = new GearShape("vault gems", BlockModels.VaultGlow, BlockModels.VaultGlowFar, null, true);

        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            Matrix turn = Matrix.CreateRotationY((d.Data[FacingAt] & 3) * MathHelper.PiOver2);
            yield return Body.At(turn);
            DevicePart gems = Gems.At(turn);
            gems.Tint = new Vector3(0.90f + 0.10f * (float)Math.Sin(time * 1.7));
            yield return gems;
        }
    }

    /// <summary>All essences with their counts. Left click takes a stack, right click puts in what the player carries of it.</summary>
    sealed class VaultScreen : Screen
    {
        const int Columns = 11, Rows = 6;
        static readonly Color Panel = new Color(18, 20, 24) * 0.94f, Cell = new Color(38, 41, 48), CellOver = new Color(70, 76, 90), Muted = new Color(150, 154, 164);

        readonly CastleMinerZGame _game;
        readonly InGameHUD _hud;
        readonly Device _vault;
        readonly List<int> _items = new List<int>();
        int _selected, _top;
        float _s;
        Rectangle _panel, _list, _putAll, _close;

        public VaultScreen(CastleMinerZGame game, InGameHUD hud, Device vault) : base(true, false)
        {
            _game = game;
            _hud = hud;
            _vault = vault;
            foreach (int id in VaultStore.Order) if (InventoryItem.GetClass((InventoryItemIDs)id) != null) _items.Add(id);
        }

        int Px(float units) { return (int)Math.Round(units * _s); }

        void Arrange()
        {
            Rectangle screen = Adjuster.ScreenRect;
            _s = Math.Min(Adjuster.ScaleFactor.X, Adjuster.ScaleFactor.Y);
            int width = Px(84 * Columns + 48), height = Px(84 * Rows + 150);
            _panel = new Rectangle(screen.X + (screen.Width - width) / 2, screen.Y + (screen.Height - height) / 2, width, height);
            _list = new Rectangle(_panel.X + Px(24), _panel.Y + Px(68), Px(84) * Columns, Px(84) * Rows);
            _putAll = new Rectangle(_list.X, _panel.Bottom - Px(60), Px(290), Px(42));
            _close = new Rectangle(_putAll.Right + Px(12), _putAll.Y, Px(130), Px(42));
            _top = Math.Max(0, Math.Min(_top, (_items.Count + Columns - 1) / Columns - Rows));
        }

        Rectangle Box(int index) { return new Rectangle(_list.X + index % Columns * Px(84), _list.Y + (index / Columns - _top) * Px(84), Px(80), Px(80)); }

        int Under(Point p)
        {
            for (int i = _top * Columns; i < Math.Min(_items.Count, (_top + Rows) * Columns); i++) if (Box(i).Contains(p)) return i;
            return -1;
        }

        bool MayStay { get { return Devices.Active && Devices.At(_vault.At) == _vault && !_hud.LocalPlayer.Dead && !_hud.LocalPlayer.FinalSaveRegistered; } }

        public override void Update(DNAGame game, GameTime gameTime)
        {
            if (!MayStay) PopMe();
            base.Update(game, gameTime);
        }

        /// <summary>While the game writes its files, a click waits, as everywhere.</summary>
        void Move(Func<int> move)
        {
            SoulGear.WhenSaved(_hud, _vault, delegate { Gameplay.Play(move() > 0 ? "Click" : "Error"); });
        }

        void Take(int index) { int id = _items[index]; Move(delegate { return VaultStore.TakeStack(_hud.PlayerInventory, id, int.MaxValue); }); }
        void Put(int index) { int id = _items[index]; Move(delegate { return VaultStore.PutAll(_hud.PlayerInventory, id); }); }
        void PutAll() { Move(delegate { return VaultStore.PutAll(_hud.PlayerInventory, 0); }); }

        protected override bool OnPlayerInput(InputManager input, GameController controller, KeyboardInput chatPad, GameTime time)
        {
            Farm.Guard("Essence Vault input", delegate { Input(input, controller); });
            return base.OnPlayerInput(input, controller, chatPad, time);
        }

        void Input(InputManager input, GameController controller)
        {
            Arrange();
            MouseInput mouse = input.Mouse;
            KeyboardInput keys = input.Keyboard;
            if (mouse.DeltaWheel != 0) { _top -= Math.Sign(mouse.DeltaWheel); Arrange(); }
            int under = Under(mouse.Position);
            if (under >= 0 && mouse.DeltaPosition != Vector2.Zero) _selected = under;

            if (keys.WasKeyPressed(Keys.Escape) || keys.WasKeyPressed(Keys.E) || controller.PressedButtons.B || controller.PressedButtons.Back) { Gameplay.Play("Click"); PopMe(); }
            else if (mouse.LeftButtonPressed)
            {
                if (under >= 0) Take(under);
                else if (_putAll.Contains(mouse.Position)) PutAll();
                else if (_close.Contains(mouse.Position)) { Gameplay.Play("Click"); PopMe(); }
            }
            else if (mouse.RightButtonPressed) { if (under >= 0) Put(under); }
            else if (keys.WasKeyPressed(Keys.Enter) || controller.PressedButtons.A) Take(_selected);
            else if (controller.PressedButtons.X) Put(_selected);
            else if (controller.PressedButtons.Y) PutAll();
            else if (keys.WasKeyPressed(Keys.Right) || controller.PressedDPad.Right) Select(1);
            else if (keys.WasKeyPressed(Keys.Left) || controller.PressedDPad.Left) Select(-1);
            else if (keys.WasKeyPressed(Keys.Down) || controller.PressedDPad.Down) Select(Columns);
            else if (keys.WasKeyPressed(Keys.Up) || controller.PressedDPad.Up) Select(-Columns);
        }

        void Select(int by)
        {
            _selected = Math.Max(0, Math.Min(_items.Count - 1, _selected + by));
            _top = Math.Max(_selected / Columns - Rows + 1, Math.Min(_selected / Columns, _top));
        }

        protected override void OnDraw(GraphicsDevice device, SpriteBatch batch, GameTime time)
        {
            batch.Begin();
            try { Farm.Guard("Drawing the Essence Vault", delegate { DrawAll(batch); }); }
            finally { batch.End(); }
            base.OnDraw(device, batch, time);
        }

        void DrawAll(SpriteBatch batch)
        {
            Arrange();
            batch.Draw(_game.DummyTexture, _panel, Panel);
            Write(batch, _game._medFont, "Essence Vault", _list.X, _panel.Y + Px(16), 1, Color.White);
            long pieces;
            int kinds;
            VaultStore.Sum(out pieces, out kinds);
            string sum = EssenceVault.Digits(pieces) + " essence, up to " + EssenceVault.Digits(VaultStore.Most) + " of each";
            Write(batch, _game._smallFont, sum, _list.Right - Width(_game._smallFont, sum, 1), _panel.Y + Px(26), 1, Muted);

            for (int i = _top * Columns; i < Math.Min(_items.Count, (_top + Rows) * Columns); i++)
            {
                Rectangle box = Box(i);
                int count = VaultStore.Count(_items[i]);
                batch.Draw(_game.DummyTexture, box, i == _selected ? CellOver : Cell);
                InventoryItem.InventoryItemClass kind = InventoryItem.GetClass((InventoryItemIDs)_items[i]);
                kind.Draw2D(batch, new Rectangle(box.X + Px(13), box.Y + Px(3), Px(54), Px(54)), count > 0 ? Color.White : Color.White * 0.22f);
                if (count == 0) continue;
                string text = EssenceVault.Digits(count);
                Write(batch, _game._smallFont, text, box.Center.X - Width(_game._smallFont, text, 0.85f) / 2, box.Y + Px(56), 0.85f, count >= VaultStore.Most ? new Color(255, 200, 90) : Color.White);
            }

            Button(batch, _putAll, "Put in all essence");
            Button(batch, _close, "Close");
            if (_selected >= _items.Count) return;
            InventoryItem.InventoryItemClass chosen = InventoryItem.GetClass((InventoryItemIDs)_items[_selected]);
            int x = _close.Right + Px(18);
            Write(batch, _game._smallFont, chosen.Name + ", you carry " + EssenceVault.Digits(_hud.PlayerInventory.CountItems(chosen)), x, _putAll.Y - Px(2), 0.9f, Color.White);
            Write(batch, _game._smallFont, "Left click: take a stack. Right click: put in all of it.", x, _putAll.Y + Px(21), 0.8f, Muted);
        }

        void Button(SpriteBatch batch, Rectangle r, string text)
        {
            batch.Draw(_game.DummyTexture, r, Cell);
            Write(batch, _game._smallFont, text, r.Center.X - Width(_game._smallFont, text, 1) / 2, r.Y + (r.Height - Px(_game._smallFont.LineSpacing)) / 2, 1, Color.White);
        }

        int Width(SpriteFont font, string text, float scale) { return (int)Math.Ceiling(font.MeasureString(text).X * scale * _s); }

        void Write(SpriteBatch batch, SpriteFont font, string text, int x, int y, float scale, Color color)
        {
            batch.DrawString(font, text, new Vector2(x, y), color, 0, Vector2.Zero, scale * _s, SpriteEffects.None, 0);
        }
    }
}

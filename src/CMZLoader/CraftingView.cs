using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DNA.Audio;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing.UI;
using DNA.Input;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CMZLoader
{
    /// <summary>
    /// The crafting menu, for the game's recipes and those of every mod. It draws everything and handles tabs, recipes and
    /// search. Moving items between slots stays with the game: it only needs to know where the slots are.
    /// All positions are on a 1280 x 720 canvas that is scaled to the screen.
    /// </summary>
    static class CraftingView
    {
        internal sealed class Group { public string Name; public readonly List<Recipe> Recipes = new List<Recipe>(); }


        internal sealed class Tab
        {
            public string Name;
            public InventoryItem.InventoryItemClass Icon;
            public readonly List<Group> Groups = new List<Group>();
            public IEnumerable<Recipe> Recipes { get { return Groups.SelectMany(delegate(Group g) { return g.Recipes; }); } }
        }

        const int PanelX = 20, PanelY = 20, PanelW = 1240, PanelH = 580;
        const int GridX = 196, GridW = 596, GridBottom = 590, Columns = 5, TileW = 110, TileH = 110, Pitch = 118;
        const int DetailX = 824, DetailW = 408, BagY = 378, BagPitch = 51, BagSlot = 47;
        const int TrayY = 612, TrayPitch = 60, TraySlot = 56;

        static readonly Color Panel = CraftingPaint.Ink(24, 25, 28, 0.95f), Raised = CraftingPaint.Ink(255, 255, 255, 0.05f), Cell = CraftingPaint.Ink(255, 255, 255, 0.085f),
            Slot = CraftingPaint.Ink(46, 48, 54, 1), SlotHover = CraftingPaint.Ink(78, 81, 90, 1), White = CraftingPaint.Ink(243, 241, 236, 1), Soft = CraftingPaint.Ink(201, 198, 191, 1),
            Dim = CraftingPaint.Ink(160, 157, 150, 1), Dark = CraftingPaint.Ink(24, 25, 28, 1), Gold = CraftingPaint.Ink(242, 184, 75, 1), OnGold = CraftingPaint.Ink(36, 26, 5, 1), Bad = CraftingPaint.Ink(255, 154, 134, 1);

        static readonly RasterizerState Clip = new RasterizerState { CullMode = CullMode.None, ScissorTestEnable = true };

        static List<Tab> _tabs = new List<Tab>();
        static int _tab, _group;            // group 0 = all
        static Recipe _recipe;
        static bool _picked;                // the player clicked it. One that the menu chose by itself is not crafted by a click on its tile
        static float _scroll, _scrollTo;
        static int _firstTab, _firstRow;    // the first tab, and the first row of filter buttons, that is in view
        static List<Recipe> _shown;         // null = work it out again
        static readonly Dictionary<Recipe, string> Owners = new Dictionary<Recipe, string>();
        static readonly HashSet<InventoryItem.InventoryItemClass> Broken = new HashSet<InventoryItem.InventoryItemClass>();
        static bool _dragging;
        static float _dragFrom, _dragScroll;
        static Point _mouse;
        static bool _shift, _swallow;
        static float _scale = 1;
        static Point _origin;

        internal static string Query = "";
        internal static bool Typing;

        // ---- opening ----

        public static void Open(CraftingScreen screen)
        {
            Query = ""; Typing = false; _dragging = false; _picked = false; _shown = null;
            string tab = _tab < _tabs.Count ? _tabs[_tab].Name : null;
            _tabs = BuildTabs(screen);
            int same = _tabs.FindIndex(delegate(Tab t) { return t.Name == tab; });
            if (same < 0) { _tab = 0; _group = 0; _scroll = _scrollTo = 0; }
            else _tab = same;
            if (_group > _tabs[_tab].Groups.Count) _group = 0;
            ShowTab();
            if (_recipe == null || !Shown().Contains(_recipe)) _recipe = Shown().FirstOrDefault();
        }

        static List<Tab> BuildTabs(CraftingScreen screen)
        {
            List<Tab> tabs = new List<Tab>();
            HashSet<Recipe> known = new HashSet<Recipe>(Recipe.CookBook.Where(ModCrafting.Whole)), taken = new HashSet<Recipe>();
            Owners.Clear();
            foreach (CraftingTabs.Entry entry in CraftingTabs.All)
            {
                CraftingTabs.Entry e = entry;
                if (!known.Contains(e.Recipe) || !taken.Add(e.Recipe)) continue;
                Tab tab = tabs.Find(delegate(Tab t) { return t.Name == e.Tab; });
                if (tab == null) tabs.Add(tab = new Tab { Name = e.Tab });
                Group group = tab.Groups.Find(delegate(Group g) { return g.Name == e.Group; });
                if (group == null) tab.Groups.Add(group = new Group { Name = e.Group });
                group.Recipes.Add(e.Recipe);
                if (e.Mod != null) Owners[e.Recipe] = e.Mod;
            }
            // The game's own categories, with the names it uses in the player's language.
            foreach (object tier1 in (IEnumerable)Field(screen, "_tier1Items"))
            {
                Tab tab = new Tab { Name = (string)Field(tier1, "_title") };
                foreach (object tier2 in (IEnumerable)Field(tier1, "_items"))
                {
                    Group group = new Group { Name = (string)Field(tier2, "_title") };
                    group.Recipes.AddRange(((List<Recipe>)Field(tier2, "_items")).Where(delegate(Recipe r) { return known.Contains(r) && taken.Add(r); }));
                    if (group.Recipes.Count > 0) tab.Groups.Add(group);
                }
                // A mod that names a tab like one of the game's adds to that one.
                Tab mods = tabs.Find(delegate(Tab t) { return t.Name == tab.Name; });
                if (mods != null) { tab.Groups.AddRange(mods.Groups); tabs.Remove(mods); }
                if (tab.Groups.Count > 0) tabs.Add(tab);
            }
            if (tabs.Count == 0) throw new InvalidOperationException("The game has no crafting categories.");
            foreach (Tab t in tabs) t.Icon = CraftingTabs.IconOf(t.Name) ?? t.Groups[0].Recipes[0].Result.ItemClass;
            return tabs;
        }

        static string NameOf(InventoryItem item) { return string.IsNullOrWhiteSpace(item.Name) ? "?" : item.Name; }

        static object Field(object o, string name) { return AccessTools.Field(o.GetType(), name).GetValue(o); }

        /// <summary>The recipes in the grid. Kept until the tab, group or search changes, because there can be thousands.</summary>
        internal static List<Recipe> Shown()
        {
            if (_shown != null) return _shown;
            string q = Query.Trim();
            Tab tab = _tabs[_tab];
            if (q.Length == 0) return _shown = _group == 0 ? tab.Recipes.ToList() : tab.Groups[_group - 1].Recipes;
            // "@farm" finds what comes from mods with "farm" in their name.
            bool byMod = q[0] == '@';
            if (byMod) q = q.Substring(1).Trim();
            return _shown = _tabs.SelectMany(delegate(Tab t) { return t.Recipes; }).Where(delegate(Recipe r)
            {
                string mod;
                string text = !byMod ? NameOf(r.Result) : Owners.TryGetValue(r, out mod) ? mod : "";
                return text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
            }).ToList();
        }

        // ---- layout ----

        static void Measure()
        {
            Rectangle s = Screen.Adjuster.ScreenRect;
            _scale = Math.Min(s.Width / 1280f, s.Height / 720f);
            _origin = new Point(s.X + (int)((s.Width - 1280 * _scale) / 2), s.Y + (int)((s.Height - 720 * _scale) / 2));
        }

        static int Px(float v) { return (int)Math.Round(v * _scale); }
        static Rectangle At(float x, float y, float w, float h) { return new Rectangle(_origin.X + Px(x), _origin.Y + Px(y), Px(w), Px(h)); }

        /// <summary>The game's slot order: 32 in the bag, then two trays of 8.</summary>
        static void PlaceSlots(Rectangle[] slots)
        {
            for (int i = 0; i < 32; i++) slots[i] = At(DetailX + i % 8 * BagPitch, BagY + i / 8 * BagPitch, BagSlot, BagSlot);
            for (int i = 0; i < 16; i++) slots[32 + i] = At(TrayX(i / 8) + 7 + i % 8 * TrayPitch, TrayY + 7, TraySlot, TraySlot);
        }

        static int TrayX(int tray) { return 142 + tray * 506; }

        static InventoryItem ItemIn(PlayerInventory inventory, int slot)
        {
            return slot < 32 ? inventory.Inventory[slot] : inventory.TrayManager.GetTrayItem((slot - 32) / 8, (slot - 32) % 8);
        }

        const int TabY = 86, TabSpace = 260, TabsInView = 9, ChipRows = 3;

        /// <summary>Six tabs fit at full height above the side area. More of them move closer together, and from ten on they scroll.</summary>
        static float TabPitch { get { return Math.Min(42, (float)TabSpace / Math.Min(_tabs.Count, TabsInView)); } }
        internal static Rectangle TabBox(int i) { return At(32, TabY + (i - _firstTab) * TabPitch, 150, TabPitch - 3); }
        static bool TabInView(int i) { return i >= _firstTab && i < _firstTab + TabsInView; }

        static void ScrollTabs(int by) { _firstTab = Math.Max(0, Math.Min(_firstTab + by, _tabs.Count - TabsInView)); }

        /// <summary>Brings the open tab into view.</summary>
        static void ShowTab()
        {
            if (_tab < _firstTab) _firstTab = _tab;
            if (_tab >= _firstTab + TabsInView) _firstTab = _tab - TabsInView + 1;
            ScrollTabs(0);
        }
        internal static Rectangle SearchBox { get { return At(GridX, 38, GridW, 38); } }
        /// <summary>Back to the game's own screen, for players who chose that one.</summary>
        internal static Rectangle BackBox { get { return At(32, 40, 150, 34); } }
        internal static Rectangle CraftBox { get { return At(DetailX, 298, DetailW, 42); } }

        /// <summary>
        /// The filter buttons wrap onto more rows for tabs with many groups, and scroll if there are more than three. Those out of
        /// view get an empty box. Returns where the grid starts.
        /// </summary>
        internal static int Chips(List<Rectangle> boxes)
        {
            if (Query.Trim().Length > 0) return 122;
            float x = GridX;
            int row = 0;
            List<int> rows = new List<int>();
            for (int i = 0; i <= _tabs[_tab].Groups.Count; i++)
            {
                float w = CraftingPaint.Width(ChipName(i), Px(14), false) / _scale + 26;
                if (x > GridX && x + w > GridX + GridW) { x = GridX; row++; }
                boxes.Add(At(x, 88, w, 30));
                rows.Add(row);
                x += w + 6;
            }
            _rows = row + 1;
            _firstRow = Math.Max(0, Math.Min(_firstRow, _rows - ChipRows));
            for (int i = 0; i < boxes.Count; i++)
            {
                int at = rows[i] - _firstRow;
                Rectangle r = boxes[i];
                r.Y += Px(at * 36);
                boxes[i] = at < 0 || at >= ChipRows ? Rectangle.Empty : r;
            }
            return 88 + (Math.Min(_rows, ChipRows) - 1) * 36 + 42;
        }

        static int _rows;

        static string ChipName(int i)
        {
            return i == 0 ? "All" : CraftingPaint.Wrap(_tabs[_tab].Groups[i - 1].Name, Px(14), false, Px(240), 1).FirstOrDefault() ?? "?";
        }

        internal static Rectangle Tile(int i, int top) { return At(GridX + i % Columns * Pitch, top + i / Columns * Pitch - _scroll, TileW, TileH); }

        static float MaxScroll(int count, int top) { return Math.Max(0, (count + Columns - 1) / Columns * Pitch - (Pitch - TileH) - (GridBottom - top)); }

        static bool Bar(int count, int top, out Rectangle track, out Rectangle thumb)
        {
            float max = MaxScroll(count, top), view = GridBottom - top, h = Math.Max(30, view * view / (view + max));
            track = At(GridX + GridW - 10, top, 10, view);
            thumb = At(GridX + GridW - 7, top + (max > 0 ? _scroll / max * (view - h) : 0), 6, h);
            return max > 0;
        }

        // ---- input ----

        /// <summary>Runs before the game's own handling, which then deals with the slots.</summary>
        public static void Input(InputManager input, Rectangle[] slots, bool holding, PlayerInventory inventory, ref Rectangle background)
        {
            Measure();
            PlaceSlots(slots);
            CraftingSide.Area = At(44, 354, 150, 164);
            // Clicking outside this drops a held item on the ground.
            background = At(PanelX, PanelY, PanelW, TrayY + TraySlot + 14 - PanelY);
            _mouse = input.Mouse.Position;
            _shift = input.Keyboard.IsKeyDown(Keys.LeftShift) || input.Keyboard.IsKeyDown(Keys.RightShift);

            List<Rectangle> chips = new List<Rectangle>();
            int top = Chips(chips);
            List<Recipe> shown = Shown();
            Rectangle view = At(GridX, top, GridW, GridBottom - top), track, thumb;
            bool bar = Bar(shown.Count, top, out track, out thumb);

            int wheel = Math.Sign(input.Mouse.DeltaWheel);
            if (wheel != 0 && view.Contains(_mouse)) _scrollTo -= wheel * Pitch;
            else if (wheel != 0 && At(PanelX, TabY - 10, GridX - PanelX - 6, TabSpace + 14).Contains(_mouse)) ScrollTabs(-wheel);
            else if (wheel != 0 && At(GridX, 84, GridW, top - 84).Contains(_mouse)) _firstRow -= wheel;
            if (!input.Mouse.LeftButtonDown) _dragging = false;
            if (_dragging)
                _scroll = _scrollTo = _dragScroll + (_mouse.Y - _dragFrom) / Math.Max(1f, track.Height - thumb.Height) * MaxScroll(shown.Count, top);
            _scrollTo = MathHelper.Clamp(_scrollTo, 0, MaxScroll(shown.Count, top));
            _scroll = MathHelper.Clamp(_scroll, 0, MaxScroll(shown.Count, top));

            if (Typing && (input.Keyboard.WasKeyPressed(Keys.Enter) || input.Keyboard.WasKeyPressed(Keys.Escape)))
            {
                if (input.Keyboard.WasKeyPressed(Keys.Escape)) SetQuery("");
                Typing = false;
                _swallow = true;
                return;
            }
            if (!input.Mouse.LeftButtonPressed) return;
            Typing = !holding && SearchBox.Contains(_mouse);
            if (Typing) { Click(); return; }
            if (holding) return;

            for (int i = 0; i < _tabs.Count; i++)
                if (TabInView(i) && TabBox(i).Contains(_mouse)) { Query = ""; _tab = i; _group = 0; _firstRow = 0; Refresh(); return; }
            if (CraftingMenu.CanGoBack && BackBox.Contains(_mouse)) { Click(); CraftingMenu.Swap(); return; }
            for (int i = 0; i < chips.Count; i++)
                if (chips[i].Contains(_mouse)) { _group = i; Refresh(); return; }
            if (bar && track.Contains(_mouse)) { _dragging = true; _dragFrom = _mouse.Y; _dragScroll = _scroll; return; }
            if (view.Contains(_mouse))
                for (int i = 0; i < shown.Count; i++)
                {
                    if (!Tile(i, top).Contains(_mouse)) continue;
                    if (_picked && _recipe == shown[i]) Craft(inventory);
                    else { _recipe = shown[i]; _picked = true; Click(); }
                    return;
                }
            if (_recipe != null && CraftBox.Contains(_mouse)) Craft(inventory);
        }

        /// <summary>True while the game must not see the keyboard: E and Q are letters in a search, not commands.</summary>
        public static bool HideKeys()
        {
            bool hide = Typing || _swallow;
            _swallow = false;
            return hide;
        }

        static void Refresh()
        {
            _shown = null;
            _picked = false;
            _scroll = _scrollTo = 0;
            List<Recipe> shown = Shown();
            if (!shown.Contains(_recipe)) _recipe = shown.FirstOrDefault();
            Click();
        }

        static void SetQuery(string q)
        {
            if (q == Query) return;
            Query = q;
            _shown = null;
            _picked = false;
            _scroll = _scrollTo = 0;
            List<Recipe> shown = Shown();
            if (shown.Count > 0 && !shown.Contains(_recipe)) _recipe = shown[0];
        }

        public static void Type(char c)
        {
            if (c == '\b') { if (Query.Length > 0) SetQuery(Query.Substring(0, Query.Length - 1)); }
            else if (!char.IsControl(c) && Query.Length < 30) SetQuery(Query + c);
        }

        static void Click() { SoundManager.Instance.PlayInstance("Click"); }

        /// <summary>The same steps and statistics as the game's own crafting click. Shift crafts until something runs out.</summary>
        static void Craft(PlayerInventory inventory)
        {
            if (!inventory.CanCraft(_recipe)) { SoundManager.Instance.PlayInstance("Error"); return; }
            SoundManager.Instance.PlayInstance("craft");
            CastleMinerZGame game = CastleMinerZGame.Instance;
            // A recipe that gives back as much as it takes would never run out.
            int left = _shift && CanRunOut ? 1000 : 1;
            do
            {
                try { inventory.Craft(_recipe); }
                catch (Exception ex)
                {
                    // A mod's code that runs along with crafting. The menu itself still works.
                    Log.Error("Crafting " + NameOf(_recipe.Result) + " failed", ex);
                    SoundManager.Instance.PlayInstance("Error");
                    return;
                }
                game.PlayerStats.GetItemStats(_recipe.Result.ItemClass.ID).Crafted++;
                if (game.GameMode == GameModeTypes.Endurance) game.PlayerStats.TotalItemsCrafted++;
            }
            while (--left > 0 && inventory.CanCraft(_recipe));
        }

        /// <summary>False when crafting is free, where crafting "as many as possible" would never end.</summary>
        static bool CanRunOut { get { return CastleMinerZGame.Instance.GameMode != GameModeTypes.Creative && !CastleMinerZGame.Instance.InfiniteResourceMode; } }

        // ---- drawing ----

        public static void Draw(GraphicsDevice device, SpriteBatch batch, GameTime time, InGameHUD hud, Rectangle[] slots, InventoryItem held, bool tipReady)
        {
            Measure();
            PlaceSlots(slots);
            CraftingSide.Area = At(44, 354, 150, 164);
            CraftingPaint.Frame(device, batch);
            float ease = 1 - (float)Math.Exp(-18 * time.ElapsedGameTime.TotalSeconds);
            _scroll = Math.Abs(_scrollTo - _scroll) < 0.5f ? _scrollTo : MathHelper.Lerp(_scroll, _scrollTo, ease);

            PlayerInventory inventory = hud.PlayerInventory;
            List<Rectangle> chips = new List<Rectangle>();
            int top = Chips(chips);
            List<Recipe> shown = Shown();
            bool searching = Query.Trim().Length > 0;

            Begin(batch, RasterizerState.CullNone);
            CraftingPaint.Box(At(PanelX, PanelY, PanelW, PanelH), Px(16), Panel);
            CraftingPaint.Box(At(808, 32, 440, 556), Px(12), Raised);
            if (!CraftingMenu.CanGoBack) Write("Crafting", 44, 36, 24, true, White);
            else
            {
                CraftingPaint.Box(BackBox, Px(8), BackBox.Contains(_mouse) ? Paint(0.16f) : Cell);
                Centered("Game's own screen", BackBox, 14, false, White);
            }
            for (int i = _firstTab; i < _tabs.Count && TabInView(i); i++)
            {
                Rectangle r = TabBox(i);
                bool on = i == _tab && !searching;
                if (on || r.Contains(_mouse)) CraftingPaint.Box(r, Px(8), on ? Cell : Raised);
                int side = Px(Math.Min(26, TabPitch - 6)), text = Px(15);
                DrawClass(batch, _tabs[i].Icon, new Rectangle(r.X + Px(7), r.Center.Y - side / 2, side, side), Color.White * (on ? 1 : 0.8f));
                foreach (string name in CraftingPaint.Wrap(_tabs[i].Name, text, on, Px(106), 1))
                    CraftingPaint.Text(name, r.X + Px(40), r.Center.Y - CraftingPaint.LineHeight(text) / 2 - 1, text, on, on ? White : Soft);
            }
            if (_tabs.Count > TabsInView)
            {
                float part = (float)TabSpace / _tabs.Count;
                CraftingPaint.Box(At(25, TabY + _firstTab * part, 4, TabsInView * part), Px(2), Paint(0.28f));
            }
            Vital("Health", hud.PlayerHealth, 526, CraftingPaint.Ink(232, 96, 76, 1));
            Vital("Stamina", hud.PlayerStamina, 554, Gold);

            CraftingPaint.Box(SearchBox, Px(8), Cell);
            if (Typing) CraftingPaint.Outline(SearchBox, Px(8), Math.Max(1, Px(2)), Gold);
            bool empty = Query.Length == 0;
            Write(empty && !Typing ? "Search recipes" : Query, GridX + 14, 46, 16, false, empty ? Dim : White);
            if (Typing && time.TotalGameTime.TotalSeconds % 1 < 0.55) CraftingPaint.Box(At(GridX + 15 + CraftingPaint.Width(Query, Px(16), false) / _scale, 47, 2, 21), 1, White);

            if (searching) Write(shown.Count == 1 ? "1 recipe found" : shown.Count + " recipes found", GridX + 2, 90, 15, false, Soft);
            for (int i = 0; i < chips.Count; i++)
            {
                if (chips[i].IsEmpty) continue;
                CraftingPaint.Box(chips[i], chips[i].Height / 2, i == _group ? White : chips[i].Contains(_mouse) ? CraftingPaint.Ink(255, 255, 255, 0.16f) : Cell);
                Centered(ChipName(i), chips[i], 14, false, i == _group ? Dark : White);
            }
            if (chips.Count > 0 && _rows > ChipRows)
            {
                float part = (ChipRows * 36f - 6) / _rows;
                CraftingPaint.Box(At(GridX + GridW + 2, 88 + _firstRow * part, 4, ChipRows * part), Px(2), Paint(0.28f));
            }
            if (_recipe != null) Details(batch, inventory);
            Write("Inventory", DetailX, 352, 14, true, Soft);
            for (int i = 0; i < 2; i++) CraftingPaint.Box(At(TrayX(i), TrayY, 490, 70), Px(12), Panel);
            for (int i = 0; i < slots.Length; i++)
            {
                CraftingPaint.Box(slots[i], Px(7), slots[i].Contains(_mouse) ? SlotHover : Slot);
                InventoryItem item = ItemIn(inventory, i);
                if (item == null || item == held) continue;
                Icon(batch, item, slots[i], 1, 13);
                Wear(item, slots[i]);
            }
            batch.End();

            Rectangle old = device.ScissorRectangle, view = Rectangle.Intersect(At(GridX - 2, top - 2, GridW + 4, GridBottom - top + 2), device.Viewport.Bounds);
            if (view.Width > 0 && view.Height > 0)
            {
                device.ScissorRectangle = view;
                Begin(batch, Clip);
                for (int i = 0; i < shown.Count; i++)
                {
                    Rectangle r = Tile(i, top);
                    if (r.Intersects(view)) RecipeTile(batch, shown[i], r, inventory.CanCraft(shown[i]), held == null && view.Contains(_mouse) && r.Contains(_mouse));
                }
                Rectangle track, thumb;
                if (Bar(shown.Count, top, out track, out thumb)) CraftingPaint.Box(thumb, thumb.Width / 2, _dragging || track.Contains(_mouse) ? Soft : CraftingPaint.Ink(255, 255, 255, 0.28f));
                batch.End();
                device.ScissorRectangle = old;
            }

            Begin(batch, RasterizerState.CullNone);
            int size = Px(TraySlot);
            if (held != null)
            {
                Rectangle at = new Rectangle(_mouse.X - size / 2, _mouse.Y - size / 2, size, size);
                Icon(batch, held, at, 1, 14);
                Wear(held, at);
            }
            else if (tipReady) Tip(slots, inventory);
            batch.End();
        }

        static void Begin(SpriteBatch batch, RasterizerState raster)
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, raster);
        }

        static Color Paint(float alpha) { return CraftingPaint.Ink(255, 255, 255, alpha); }

        /// <summary>Draws the picture of an item. If a mod's item cannot be drawn, it is left out from then on, and the menu goes on.</summary>
        static void DrawClass(SpriteBatch batch, InventoryItem.InventoryItemClass c, Rectangle box, Color color)
        {
            if (c == null || Broken.Contains(c)) return;
            try { c.Draw2D(batch, box, color); }
            catch (Exception ex)
            {
                Broken.Add(c);
                Log.Error("The picture of " + c.Name + " cannot be drawn", ex);
            }
        }

        static void Write(string s, float x, float y, float size, bool bold, Color c) { CraftingPaint.Text(s, _origin.X + Px(x), _origin.Y + Px(y), Px(size), bold, c); }

        static void Centered(string s, Rectangle box, float size, bool bold, Color c)
        {
            int px = Px(size);
            CraftingPaint.Text(s, box.Center.X - CraftingPaint.Width(s, px, bold) / 2, box.Center.Y - CraftingPaint.LineHeight(px) / 2 - 1, px, bold, c);
        }

        static void Vital(string name, float value, int y, Color c)
        {
            Write(name, 46, y, 13, false, Soft);
            Rectangle track = At(102, y + 6, 74, 7), fill = track;
            CraftingPaint.Box(track, track.Height / 2, CraftingPaint.Ink(255, 255, 255, 0.14f));
            fill.Width = (int)(track.Width * MathHelper.Clamp(value, 0, 1));
            if (fill.Width > 2) CraftingPaint.Box(fill, track.Height / 2, c);
        }

        static void Icon(SpriteBatch batch, InventoryItem item, Rectangle box, float alpha, float countSize)
        {
            int pad = box.Width / 14;
            DrawClass(batch, item.ItemClass, new Rectangle(box.X + pad, box.Y + pad, box.Width - 2 * pad, box.Height - 2 * pad), Color.White * alpha);
            if (item.StackCount < 2) return;
            string n = item.StackCount.ToString();
            int px = Px(countSize), x = box.Right - CraftingPaint.Width(n, px, true) - Px(4), y = box.Bottom - CraftingPaint.LineHeight(px) - Px(1);
            for (int i = 0; i < 9; i++)
                if (i != 4) CraftingPaint.Text(n, x + i % 3 - 1, y + i / 3 - 1, px, true, CraftingPaint.Ink(0, 0, 0, 0.45f));
            CraftingPaint.Text(n, x, y, px, true, White);
        }

        /// <summary>How much is left of a tool or weapon that wears out.</summary>
        internal static Rectangle Wear(InventoryItem item, Rectangle slot)
        {
            if (item.ItemClass.ItemSelfDamagePerUse <= 0) return Rectangle.Empty;
            int side = Math.Max(3, slot.Width / 9), h = Math.Max(3, slot.Height / 12);
            Rectangle track = new Rectangle(slot.X + side, slot.Bottom - h - Math.Max(2, slot.Height / 12), slot.Width - 2 * side, h), fill = track;
            fill.Width = (int)Math.Round(track.Width * MathHelper.Clamp(item.ItemHealthLevel, 0, 1));
            CraftingPaint.Box(track, 1, CraftingPaint.Ink(0, 0, 0, 0.75f));
            if (fill.Width > 1) CraftingPaint.Box(fill, 1, CraftingPaint.Ink(108, 204, 74, 1));
            return fill;
        }

        static void RecipeTile(SpriteBatch batch, Recipe recipe, Rectangle r, bool can, bool hover)
        {
            CraftingPaint.Box(r, Px(10), CraftingPaint.Ink(255, 255, 255, hover ? 0.17f : can ? 0.11f : 0.05f));
            if (recipe == _recipe) CraftingPaint.Outline(r, Px(10), Math.Max(1, Px(2)), Gold);
            int size = Px(62), px = Px(13), y = r.Y + Px(70);
            Icon(batch, recipe.Result, new Rectangle(r.Center.X - size / 2, r.Y + Px(6), size, size), can ? 1 : 0.42f, 13);
            foreach (string line in CraftingPaint.Wrap(NameOf(recipe.Result), px, false, r.Width - Px(8), 2))
            {
                CraftingPaint.Text(line, r.Center.X - CraftingPaint.Width(line, px, false) / 2, y, px, false, can ? White : Dim);
                y += Px(17);
            }
        }

        static void Details(SpriteBatch batch, PlayerInventory inventory)
        {
            bool can = inventory.CanCraft(_recipe);
            Rectangle big = At(DetailX, 46, 84, 84);
            CraftingPaint.Box(big, Px(10), Slot);
            Icon(batch, _recipe.Result, big, 1, 16);
            string[] name = CraftingPaint.Wrap(NameOf(_recipe.Result), Px(22), true, Px(DetailW - 100), 2);
            string mod;
            Owners.TryGetValue(_recipe, out mod);
            float y = (mod == null ? 86 : 76) - name.Length * 14;
            foreach (string line in name) { Write(line, DetailX + 100, y, 22, true, White); y += 28; }
            if (mod != null) foreach (string line in CraftingPaint.Wrap(mod, Px(13), false, Px(DetailW - 100), 1)) Write(line, DetailX + 101, y + 2, 13, false, Dim);
            y = 138;
            foreach (string line in CraftingPaint.Wrap(_recipe.Result.Description ?? "", Px(14), false, Px(DetailW), 3)) { Write(line, DetailX, y, 14, false, Soft); y += 19; }

            // Two columns, so that long recipes fit as well.
            List<InventoryItem> need = _recipe.Ingredients;
            int rows = Math.Max(2, (need.Count + 1) / 2);
            float pitch = 92f / rows, slot = Math.Min(40, pitch - 4);
            for (int i = 0; i < need.Count; i++)
            {
                float x = DetailX + i % 2 * 206, top = 201 + i / 2 * pitch, text = x + slot + 9;
                Rectangle box = At(x, top, slot, slot);
                CraftingPaint.Box(box, Px(6), Slot);
                DrawClass(batch, need[i].ItemClass, box, Color.White);
                int have = inventory.CountItems(need[i].ItemClass);
                bool roomy = slot > 34;
                if (roomy) Write(CraftingPaint.Wrap(NameOf(need[i]), Px(14), false, Px(196 - slot), 1)[0], text, top, 14, false, White);
                Write(have + " / " + need[i].StackCount, text, roomy ? top + 20 : top + slot / 2 - 9, 13, true, have >= need[i].StackCount ? Soft : Bad);
            }

            CraftingPaint.Box(CraftBox, Px(9), !can ? Cell : CraftBox.Contains(_mouse) ? CraftingPaint.Ink(255, 205, 110, 1) : Gold);
            Centered(!can ? "Not enough materials" : _shift && CanRunOut ? "Craft as many as possible" : "Craft", CraftBox, 16, true, can ? OnGold : Dim);
        }

        /// <summary>The name of the item under the mouse.</summary>
        static void Tip(Rectangle[] slots, PlayerInventory inventory)
        {
            int i = Array.FindIndex(slots, delegate(Rectangle r) { return r.Contains(_mouse); });
            InventoryItem item = i < 0 ? null : ItemIn(inventory, i);
            if (item == null) return;
            int w = CraftingPaint.Width(NameOf(item), Px(14), false) + Px(20), h = Px(30);
            Rectangle box = new Rectangle(Math.Min(slots[i].X, Screen.Adjuster.ScreenRect.Right - w - 4), slots[i].Y - h - Px(5), w, h);
            CraftingPaint.Box(box, Px(7), White);
            Centered(NameOf(item), box, 14, false, Dark);
        }
    }
}

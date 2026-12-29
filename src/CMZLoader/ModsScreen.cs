using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using DNA;
using DNA.Audio;
using DNA.CastleMinerZ;
using DNA.Drawing.UI;
using DNA.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CMZLoader
{
    /// <summary>
    /// The Mods screen in the main menu: switch mods on and off, then reload the game to apply it. Opened for one mod, it does the
    /// same for the parts of that mod.
    /// </summary>
    class ModsScreen : Screen
    {
        static readonly Color Panel = new Color(18, 20, 24) * 0.94f;
        static readonly Color RowColor = new Color(38, 41, 48);
        static readonly Color RowSelected = new Color(58, 63, 74);
        static readonly Color Muted = new Color(170, 174, 182);
        static readonly Color Green = new Color(98, 200, 80);
        static readonly Color Gold = new Color(240, 186, 70);
        static readonly Color Red = new Color(240, 120, 90);

        const int ReloadButton = 0, FolderButton = 1, BackButton = 2, ButtonCount = 3;
        static readonly string[] ButtonText = { "Reload mods", "Open mods folder", "Back" };

        readonly CastleMinerZGame _game;
        readonly string _parent;                // the mod whose parts are shown, or null
        List<ModInfo> _all = new List<ModInfo>();
        /// <summary>The rows. Old copies of mods that are parts now are not among them.</summary>
        List<ModInfo> _mods = new List<ModInfo>();
        string _title = "Mods", _oldCopies = "";
        bool _needsReload, _waiting;
        string _error;
        ModInfo _asked;                         // has to be clicked again to be switched off

        // Selected: 0 to _mods.Count - 1 are mods, then come the buttons.
        int _selected;
        int _top;
        bool _follow;

        // Where things are on screen. Worked out once a frame, before input or drawing uses it.
        float _s;
        Rectangle _panel, _list;
        int _rowHeight, _rowStep, _visible;
        readonly Rectangle[] _buttons = new Rectangle[ButtonCount];

        public ModsScreen(CastleMinerZGame game) : this(game, null) { }

        ModsScreen(CastleMinerZGame game, string parent) : base(true, false)
        {
            _game = game;
            _parent = parent;
            Rescan();
            if (_mods.Count == 0) _selected = FolderButton;
        }

        void Rescan()
        {
            try
            {
                _all = ModInfo.Scan(ModSession.ModsDir);
                _mods = _all.FindAll(delegate(ModInfo m) { return m.ReplacedBy == null && (m.Parent == null ? _parent == null : m.Parent.Id == _parent); });
                ModInfo parent = _all.Find(delegate(ModInfo m) { return m.Id == _parent && m.Parts.Count > 0; });
                if (parent != null) _title = parent.Name;
                List<string> old = new List<string>();
                foreach (ModInfo m in _all) if (m.ReplacedBy != null) old.Add(m.Id);
                _oldCopies = old.Count == 0 || _parent != null ? "" : "Old copies, not used: " + string.Join(", ", old.ToArray());
                _waiting = Incoming.Waiting(ModSession.ModsDir);
                _needsReload = _waiting || ModSession.NeedsReload(_all);
                _error = null;
            }
            catch (Exception ex) { Fail("The mods could not be read", ex); }
        }

        void Fail(string what, Exception ex)
        {
            _error = what + ". See loader.log.";
            Log.Error(what, ex);
        }

        // ---- actions ----

        void Activate(int index)
        {
            SoundManager.Instance.PlayInstance("Click");
            if (index < _mods.Count)
            {
                ModInfo mod = _mods[index];
                // Worlds may need it, so one stray click is not enough.
                if (mod.Enabled && mod.Parent == null && mod.WhenOff.Length > 0 && _asked != mod) { _asked = mod; return; }
                _asked = null;
                Toggle(mod);
                return;
            }
            switch (index - _mods.Count)
            {
                case ReloadButton: Restart(); break;
                case FolderButton: OpenFolder(); break;
                case BackButton: PopMe(); break;
            }
        }

        void Toggle(ModInfo mod)
        {
            mod.Enabled = !mod.Enabled;
            try
            {
                ModInfo.SaveEnabled(ModSession.ModsDir, _all);
                _needsReload = _waiting || ModSession.NeedsReload(_all);
                _error = null;
            }
            catch (Exception ex)
            {
                mod.Enabled = !mod.Enabled;
                Fail("Your change could not be saved", ex);
            }
        }

        static bool HasMore(ModInfo mod) { return mod.Parts.Count > 0 || ModSettings.Has(mod); }

        /// <summary>The button at the end of a row: the parts of the mod, or else its settings.</summary>
        void More(ModInfo mod)
        {
            SoundManager.Instance.PlayInstance("Click");
            try
            {
                if (mod.Parts.Count > 0)
                {
                    ModsScreen parts = new ModsScreen(_game, mod.Id);
                    parts.Poped += delegate { Rescan(); };
                    _game.FrontEnd._uiGroup.PushScreen(parts);
                }
                else _game.FrontEnd._uiGroup.PushScreen(new SettingsScreen(_game, mod));
            }
            catch (Exception ex) { Fail("That page could not be opened", ex); }
        }

        void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(ModSession.ModsDir);
                Process.Start(ModSession.ModsDir);
            }
            catch (Exception ex) { Fail("The mods folder could not be opened", ex); }
        }

        /// <summary>The launcher sees this mark after the game has closed normally, and starts it again.</summary>
        void Restart()
        {
            Log.Info("Restarting to reload the mods");
            AppDomain.CurrentDomain.SetData(LoaderInfo.RestartKey, true);
            _game.Exit();
        }

        // ---- layout ----

        void Arrange()
        {
            Rectangle screen = Adjuster.ScreenRect;
            _s = Math.Min(Adjuster.ScaleFactor.X, Adjuster.ScaleFactor.Y);
            int width = Px(1000), height = Px(610);
            _panel = new Rectangle((screen.Width - width) / 2, (screen.Height - height) / 2 - Px(12), width, height);
            _rowHeight = Px(80);
            _rowStep = Px(86);
            _list = new Rectangle(_panel.X + Px(24), _panel.Y + Px(78), width - Px(48), _rowStep * 5);
            _visible = 5;

            int x = _list.X, y = _panel.Bottom - Px(58);
            int[] widths = { 210, 260, 130 };
            for (int i = 0; i < ButtonCount; i++)
            {
                _buttons[i] = new Rectangle(x, y, Px(widths[i]), Px(42));
                x += Px(widths[i] + 12);
            }

            if (_follow && _selected < _mods.Count)
                _top = Math.Max(_selected - _visible + 1, Math.Min(_selected, _top));
            _follow = false;
            _top = Math.Max(0, Math.Min(_top, _mods.Count - _visible));
        }

        int Px(float units) { return (int)Math.Round(units * _s); }

        Rectangle Row(int index)
        {
            bool bar = _mods.Count > _visible;
            return new Rectangle(_list.X, _list.Y + (index - _top) * _rowStep, _list.Width - (bar ? Px(16) : 0), _rowHeight);
        }

        Rectangle MoreButton(Rectangle row) { return new Rectangle(row.Right - Px(128), row.Y + Px(37), Px(114), Px(35)); }

        int HitTest(Point p)
        {
            for (int i = _top; i < Math.Min(_mods.Count, _top + _visible); i++)
                if (Row(i).Contains(p)) return i;
            for (int i = 0; i < ButtonCount; i++)
                if (_buttons[i].Contains(p)) return _mods.Count + i;
            return -1;
        }

        // ---- input ----

        protected override bool OnPlayerInput(InputManager input, GameController controller, KeyboardInput chatPad, GameTime time)
        {
            Arrange();
            MouseInput mouse = input.Mouse;
            KeyboardInput keys = input.Keyboard;

            if (mouse.DeltaWheel != 0) { _top -= Math.Sign(mouse.DeltaWheel); Arrange(); }
            int under = HitTest(mouse.Position);
            if (under >= 0 && mouse.DeltaPosition != Vector2.Zero) _selected = under;

            if (keys.WasKeyPressed(Keys.Escape) || controller.PressedButtons.B || controller.PressedButtons.Back)
                Activate(_mods.Count + BackButton);
            else if (mouse.LeftButtonPressed)
            {
                if (under >= 0)
                {
                    _selected = under;
                    if (under < _mods.Count && HasMore(_mods[under]) && MoreButton(Row(under)).Contains(mouse.Position)) More(_mods[under]);
                    else Activate(under);
                }
            }
            else if (keys.WasKeyPressed(Keys.Enter) || keys.WasKeyPressed(Keys.Space) || controller.PressedButtons.A)
                Activate(_selected);
            else if (keys.WasKeyPressed(Keys.Down) || controller.PressedDPad.Down) Move(1);
            else if (keys.WasKeyPressed(Keys.Up) || controller.PressedDPad.Up) Move(-1);
            else if (_selected < _mods.Count && (keys.WasKeyPressed(Keys.Right) || controller.PressedDPad.Right))
            {
                if (HasMore(_mods[_selected])) More(_mods[_selected]);
            }
            else if (_selected >= _mods.Count && (keys.WasKeyPressed(Keys.Right) || controller.PressedDPad.Right)) Move(1);
            else if (_selected > _mods.Count && (keys.WasKeyPressed(Keys.Left) || controller.PressedDPad.Left)) Move(-1);
            return base.OnPlayerInput(input, controller, chatPad, time);
        }

        void Move(int by)
        {
            int count = _mods.Count + ButtonCount;
            _selected = (_selected + by + count) % count;
            _follow = true;
        }

        // ---- drawing ----

        protected override void OnDraw(GraphicsDevice device, SpriteBatch batch, GameTime time)
        {
            Arrange();
            if (_asked != null && (_selected >= _mods.Count || _mods[_selected] != _asked)) _asked = null;
            batch.Begin();
            Fill(batch, _panel, Panel);

            Write(batch, _game._largeFont, _title, _list.X, _panel.Y + Px(10), 0.8f, Color.White);
            int on = 0;
            foreach (ModInfo m in _mods) if (m.Enabled) on++;
            WriteRight(batch, _game._medFont, on + " of " + _mods.Count + " on", _list.Right, _panel.Y + Px(28), 0.8f, Muted);

            if (_mods.Count == 0)
                Write(batch, _game._medFont, "No mods yet. Drop mods into the mods folder, as folders or zips.", _list.X, _list.Y + Px(20), 0.8f, Muted);
            for (int i = _top; i < Math.Min(_mods.Count, _top + _visible); i++) DrawRow(batch, _mods[i], Row(i), i == _selected);
            if (_mods.Count > _visible) DrawScrollBar(batch);

            string note = _error ?? (_waiting ? "New mods found. Reload adds them" : _needsReload ? "Reload restarts the game" : _oldCopies);
            int noteX = _buttons[BackButton].Right + Px(16);
            WriteRight(batch, _game._myriadSmall, Fit(_game._myriadSmall, note, 1, _list.Right - noteX), _list.Right, _buttons[0].Y + Px(11), 1, _error != null ? Red : Gold);

            for (int i = 0; i < ButtonCount; i++) DrawButton(batch, i);
            batch.End();
            base.OnDraw(device, batch, time);
        }

        void DrawRow(SpriteBatch batch, ModInfo mod, Rectangle row, bool selected)
        {
            Fill(batch, row, selected ? RowSelected : RowColor);

            Rectangle box = new Rectangle(row.X + Px(18), row.Y + (row.Height - Px(30)) / 2, Px(30), Px(30));
            Fill(batch, box, mod.Enabled ? Green : Muted);
            if (!mod.Enabled) Fill(batch, Shrink(box, Px(3)), RowColor);
            else Fill(batch, Shrink(box, Px(8)), Color.White);

            Color color;
            string status = Status(mod, out color);
            if (mod == _asked) { status = "Click again to switch it off"; color = Gold; }
            int x = box.Right + Px(18), right = row.Right - Px(16);
            int statusWidth = Width(_game._myriadSmall, status, 1);
            WriteRight(batch, _game._myriadSmall, status, right, row.Y + Px(14), 1, color);

            string name = Fit(_game._medFont, mod.Name, 0.85f, right - statusWidth - Px(150) - x);
            Write(batch, _game._medFont, name, x, row.Y + Px(9), 0.85f, mod.Enabled ? Color.White : Muted);
            string by = mod.Version + (mod.Author.Length > 0 ? "  by " + mod.Author : "");
            int byX = x + Width(_game._medFont, name, 0.85f) + Px(14);
            Write(batch, _game._myriadSmall, Fit(_game._myriadSmall, by, 1, right - statusWidth - Px(14) - byX), byX, row.Y + Px(14), 1, Muted);

            bool warn = (!mod.Enabled || mod == _asked) && mod.WhenOff.Length > 0;
            string text = warn ? mod.WhenOff : mod.Description;
            if (HasMore(mod))
            {
                Rectangle more = MoreButton(row);
                Fill(batch, more, selected ? Muted : RowSelected);
                string label = mod.Parts.Count > 0 ? "Parts" : "Settings";
                Write(batch, _game._myriadSmall, label, more.X + (more.Width - Width(_game._myriadSmall, label, 1)) / 2,
                    more.Y + (more.Height - Px(_game._myriadSmall.LineSpacing)) / 2, 1, selected ? Color.Black : Color.White);
                right = more.X - Px(12);
            }
            Write(batch, _game._myriadSmall, Fit(_game._myriadSmall, text, 1, right - x), x, row.Y + Px(46), 1, warn ? Gold : Muted);
        }

        static string Status(ModInfo mod, out Color color)
        {
            bool was = ModSession.WasOn(mod);
            color = Gold;
            if (mod.Parent != null && mod.Parent.Enabled != ModSession.WasOn(mod.Parent) && mod.Enabled) return mod.Parent.Enabled ? "Turns on after reload" : "Turns off after reload";
            if (mod.Enabled && !was) return "Turns on after reload";
            if (!mod.Enabled && was) return "Turns off after reload";
            if (ModSession.Updated(mod)) return "Updated, needs a reload";
            if (mod.Enabled && ModSession.Failed(mod)) { color = Red; return ModSession.Problem(mod) ?? "Error, see loader.log"; }
            if (mod.Active)
                foreach (ModInfo part in mod.Parts)
                    if (part.Active && ModSession.Failed(part)) { color = Red; return "A part has an error"; }
            if (mod.Enabled && !mod.Active) { color = Muted; return "Off with " + mod.Parent.Name; }
            color = mod.Enabled ? Green : Muted;
            return mod.Enabled ? "On" : "Off";
        }

        void DrawButton(SpriteBatch batch, int i)
        {
            Rectangle r = _buttons[i];
            bool selected = _selected == _mods.Count + i, gold = i == ReloadButton && _needsReload;
            if (selected) Fill(batch, Shrink(r, -Math.Max(2, Px(2))), Color.White);
            Fill(batch, r, gold ? Gold : selected ? RowSelected : RowColor);
            float scale = 0.75f;
            int x = r.X + (r.Width - Width(_game._medFont, ButtonText[i], scale)) / 2;
            int y = r.Y + (r.Height - Px(_game._medFont.LineSpacing * scale)) / 2;
            Write(batch, _game._medFont, ButtonText[i], x, y, scale, gold ? Color.Black : Color.White);
        }

        void DrawScrollBar(SpriteBatch batch)
        {
            int height = _list.Height - (_rowStep - _rowHeight);
            Rectangle track = new Rectangle(_list.Right - Px(8), _list.Y, Px(8), height);
            Fill(batch, track, RowColor);
            Fill(batch, new Rectangle(track.X, track.Y + height * _top / _mods.Count, track.Width, height * _visible / _mods.Count), Muted);
        }

        void Fill(SpriteBatch batch, Rectangle r, Color c) { batch.Draw(_game.DummyTexture, r, c); }

        static Rectangle Shrink(Rectangle r, int by) { return new Rectangle(r.X + by, r.Y + by, r.Width - 2 * by, r.Height - 2 * by); }

        int Width(SpriteFont font, string text, float scale) { return (int)Math.Ceiling(font.MeasureString(text).X * scale * _s); }

        void Write(SpriteBatch batch, SpriteFont font, string text, int x, int y, float scale, Color c)
        {
            if (text.Length > 0) batch.DrawString(font, text, new Vector2(x, y), c, 0, Vector2.Zero, scale * _s, SpriteEffects.None, 0);
        }

        void WriteRight(SpriteBatch batch, SpriteFont font, string text, int right, int y, float scale, Color c)
        {
            Write(batch, font, text, right - Width(font, text, scale), y, scale, c);
        }

        /// <summary>Shortens text that is wider than the space for it.</summary>
        string Fit(SpriteFont font, string text, float scale, int width)
        {
            if (Width(font, text, scale) <= width) return text;
            while (text.Length > 0 && Width(font, text + "...", scale) > width) text = text.Substring(0, text.Length - 1);
            return text.Length == 0 ? "" : text.TrimEnd() + "...";
        }
    }
}

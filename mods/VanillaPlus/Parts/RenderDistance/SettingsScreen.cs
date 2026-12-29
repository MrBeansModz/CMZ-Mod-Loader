using System;
using System.Collections.Generic;
using DNA.Audio;
using DNA.CastleMinerZ;
using DNA.Drawing.UI;
using DNA.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace RenderDistance
{
    /// <summary>The Graphics screen, in the main menu and in the world. It looks like the Mods screen of the loader.</summary>
    class SettingsScreen : Screen
    {
        static readonly Color Panel = new Color(18, 20, 24) * 0.94f;
        static readonly Color RowColor = new Color(38, 41, 48);
        static readonly Color RowSelected = new Color(58, 63, 74);
        static readonly Color Muted = new Color(170, 174, 182);
        static readonly Color Green = new Color(98, 200, 80);
        static readonly Color Gold = new Color(240, 186, 70);

        const int Visible = 8;
        static readonly string[] Presets = { "Fast", "Normal", "Best" };

        readonly CastleMinerZGame _game;
        readonly Options _options;
        readonly List<int> _tabs = new List<int>();         // those with something in them
        List<Option> _rows = new List<Option>();
        int _tab, _selected, _top;
        Option _dragged;

        // Where things are on screen. Worked out once a frame, before input or drawing uses it.
        float _s;
        Rectangle _panel, _list, _back;
        Rectangle[] _tabPlaces;
        readonly Rectangle[] _presetPlaces = new Rectangle[Presets.Length];

        public SettingsScreen(CastleMinerZGame game, Options options) : base(true, false)
        {
            _game = game;
            _options = options;
            for (int i = 0; i < Options.Tabs.Length; i++)
                if (options.All.Exists(delegate(Option o) { return o.Tab == i; })) _tabs.Add(i);
            _tabPlaces = new Rectangle[_tabs.Count];
            Show(0);
        }

        void Show(int tab)
        {
            _tab = _tabs.Count == 0 ? 0 : (tab + _tabs.Count) % _tabs.Count;
            _rows = _tabs.Count == 0 ? new List<Option>() : _options.All.FindAll(delegate(Option o) { return o.Tab == _tabs[_tab]; });
            _selected = _top = 0;
            _dragged = null;
        }

        public override void OnPoped()
        {
            _options.Close();
            base.OnPoped();
        }

        // ---- layout ----

        int Px(float units) { return (int)Math.Round(units * _s); }

        void Arrange()
        {
            Rectangle screen = Adjuster.ScreenRect;
            _s = Math.Min(Adjuster.ScaleFactor.X, Adjuster.ScaleFactor.Y);
            int width = Px(1000), height = Px(610);
            _panel = new Rectangle((screen.Width - width) / 2, (screen.Height - height) / 2 - Px(12), width, height);
            _list = new Rectangle(_panel.X + Px(24), _panel.Y + Px(130), width - Px(48), Px(50) * Visible);
            for (int i = 0; i < _tabPlaces.Length; i++) _tabPlaces[i] = new Rectangle(_list.X + Px(162) * i, _panel.Y + Px(78), Px(154), Px(40));
            for (int i = 0; i < _presetPlaces.Length; i++)
                _presetPlaces[i] = new Rectangle(_list.Right - Px(118) * (_presetPlaces.Length - i) + Px(8), _panel.Y + Px(20), Px(110), Px(40));
            _back = new Rectangle(_list.X, _panel.Bottom - Px(58), Px(130), Px(42));
            _top = Math.Max(0, Math.Min(_top, _rows.Count - Visible));
        }

        Rectangle Row(int index)
        {
            return new Rectangle(_list.X, _list.Y + (index - _top) * Px(50), _list.Width - (_rows.Count > Visible ? Px(16) : 0), Px(44));
        }

        /// <summary>The right part of a row, where its value is.</summary>
        Rectangle Control(Rectangle row) { return new Rectangle(row.Right - Px(400), row.Y, Px(384), row.Height); }

        Rectangle Track(Rectangle row)
        {
            Rectangle control = Control(row);
            return new Rectangle(control.X, row.Y + row.Height / 2 - Px(4), Px(250), Px(8));
        }

        static int Hit(Rectangle[] places, Point p)
        {
            for (int i = 0; i < places.Length; i++) if (places[i].Contains(p)) return i;
            return -1;
        }

        // ---- input ----

        void Click() { SoundManager.Instance.PlayInstance("Click"); }

        protected override bool OnPlayerInput(InputManager input, GameController controller, KeyboardInput chatPad, GameTime time)
        {
            Arrange();
            MouseInput mouse = input.Mouse;
            KeyboardInput keys = input.Keyboard;
            Point at = mouse.Position;

            if (_dragged != null)
            {
                if (mouse.LeftButtonDown) Drag(_dragged, at.X);
                else _dragged = null;
                return base.OnPlayerInput(input, controller, chatPad, time);
            }
            if (mouse.DeltaWheel != 0) { _top -= Math.Sign(mouse.DeltaWheel); Arrange(); }
            int under = -1;
            for (int i = _top; i < Math.Min(_rows.Count, _top + Visible); i++) if (Row(i).Contains(at)) under = i;
            if (under >= 0 && mouse.DeltaPosition != Vector2.Zero) _selected = under;

            if (keys.WasKeyPressed(Keys.Escape) || controller.PressedButtons.B || controller.PressedButtons.Back) { Click(); PopMe(); }
            else if (mouse.LeftButtonPressed)
            {
                int tab = Hit(_tabPlaces, at), preset = Hit(_presetPlaces, at);
                if (_back.Contains(at)) { Click(); PopMe(); }
                else if (tab >= 0) { Click(); Show(tab); }
                else if (preset >= 0) { Click(); _options.UsePreset(preset); }
                else if (under >= 0) Press(under, at.X);
            }
            else if (keys.WasKeyPressed(Keys.Tab) || controller.PressedButtons.RightShoulder) { Click(); Show(_tab + 1); }
            else if (controller.PressedButtons.LeftShoulder) { Click(); Show(_tab - 1); }
            else if (_rows.Count > 0)
            {
                Option o = _rows[_selected];
                if (keys.WasKeyPressed(Keys.Down) || controller.PressedDPad.Down) Move(1);
                else if (keys.WasKeyPressed(Keys.Up) || controller.PressedDPad.Up) Move(-1);
                else if (keys.WasKeyPressed(Keys.Right) || controller.PressedDPad.Right) Step(o, 1);
                else if (keys.WasKeyPressed(Keys.Left) || controller.PressedDPad.Left) Step(o, -1);
                else if (o.Kind != Kind.Slider && (keys.WasKeyPressed(Keys.Enter) || keys.WasKeyPressed(Keys.Space) || controller.PressedButtons.A)) Next(o);
            }
            return base.OnPlayerInput(input, controller, chatPad, time);
        }

        void Move(int by)
        {
            _selected = (_selected + by + _rows.Count) % _rows.Count;
            _top = Math.Max(_selected - Visible + 1, Math.Min(_selected, _top));
        }

        void Step(Option o, int by) { Click(); o.Pick(o.Index + by); }

        void Next(Option o) { Click(); o.Pick((o.Index + 1) % o.Values.Length); }

        void Press(int row, int x)
        {
            Option o = _rows[row];
            Rectangle control = Control(Row(row));
            _selected = row;
            if (o.Kind == Kind.Switch) Next(o);
            else if (x < control.X - Px(12)) return;
            else if (o.Kind == Kind.Choice) Step(o, x < control.Center.X ? -1 : 1);
            else if (x <= Track(Row(row)).Right + Px(12)) { _dragged = o; Drag(o, x); }
        }

        void Drag(Option o, int x)
        {
            Rectangle track = Track(Row(_selected));
            o.Pick((int)Math.Round(MathHelper.Clamp((x - track.X) / (float)track.Width, 0, 1) * (o.Values.Length - 1)));
        }

        // ---- drawing ----

        protected override void OnDraw(GraphicsDevice device, SpriteBatch batch, GameTime time)
        {
            Arrange();
            batch.Begin();
            Fill(batch, _panel, Panel);
            Write(batch, _game._largeFont, "Graphics", _list.X, _panel.Y + Px(10), 0.8f, Color.White);
            for (int i = 0; i < Presets.Length; i++) Button(batch, _presetPlaces[i], Presets[i], false);
            for (int i = 0; i < _tabs.Count; i++) Button(batch, _tabPlaces[i], Options.Tabs[_tabs[i]], i == _tab);
            for (int i = _top; i < Math.Min(_rows.Count, _top + Visible); i++) DrawRow(batch, _rows[i], Row(i), i == _selected);
            if (_rows.Count > Visible)
            {
                Rectangle track = new Rectangle(_list.Right - Px(8), _list.Y, Px(8), _list.Height - Px(6));
                Fill(batch, track, RowColor);
                Fill(batch, new Rectangle(track.X, track.Y + track.Height * _top / _rows.Count, track.Width, track.Height * Visible / _rows.Count), Muted);
            }
            Button(batch, _back, "Back", false);
            string hint = _options.Note ?? (_rows.Count > 0 ? _rows[_selected].Hint : "None of your mods has graphics settings.");
            Write(batch, _game._myriadSmall, hint, _back.Right + Px(20), _back.Y + Px(11), 1, _options.Note != null ? Gold : Muted);
            batch.End();
            base.OnDraw(device, batch, time);
        }

        void DrawRow(SpriteBatch batch, Option o, Rectangle row, bool selected)
        {
            Fill(batch, row, selected ? RowSelected : RowColor);
            Rectangle control = Control(row);
            int y = row.Y + (row.Height - Px(_game._medFont.LineSpacing * 0.75f)) / 2;
            Write(batch, _game._medFont, o.Name, row.X + Px(16), y, 0.75f, Color.White);
            if (o.Kind == Kind.Slider)
            {
                Rectangle track = Track(row);
                int at = track.Width * o.Index / Math.Max(o.Values.Length - 1, 1);
                Fill(batch, track, Muted * 0.5f);
                Fill(batch, new Rectangle(track.X, track.Y, at, track.Height), Green);
                Fill(batch, new Rectangle(track.X + at - Px(6), row.Y + row.Height / 2 - Px(12), Px(12), Px(24)), Color.White);
                WriteRight(batch, _game._medFont, o.Label, control.Right, y, 0.75f, Color.White);
            }
            else if (o.Kind == Kind.Choice)
            {
                Write(batch, _game._medFont, "<", control.X, y, 0.75f, o.Index > 0 ? Color.White : RowColor);
                WriteRight(batch, _game._medFont, ">", control.Right, y, 0.75f, o.Index < o.Values.Length - 1 ? Color.White : RowColor);
                Write(batch, _game._medFont, o.Label, control.Center.X - Width(_game._medFont, o.Label, 0.75f) / 2, y, 0.75f, Color.White);
            }
            else
            {
                bool on = o.Index == 1;
                Rectangle box = new Rectangle(control.Right - Px(28), row.Y + (row.Height - Px(28)) / 2, Px(28), Px(28));
                Fill(batch, box, on ? Green : Muted);
                Fill(batch, Shrink(box, Px(on ? 8 : 3)), on ? Color.White : RowColor);
                WriteRight(batch, _game._medFont, o.Label, box.X - Px(14), y, 0.75f, on ? Color.White : Muted);
            }
        }

        void Button(SpriteBatch batch, Rectangle r, string text, bool lit)
        {
            bool over = r.Contains(new Point(Mouse.GetState().X, Mouse.GetState().Y));
            Fill(batch, r, over || lit ? RowSelected : RowColor);
            if (lit) Fill(batch, new Rectangle(r.X, r.Bottom - Px(3), r.Width, Px(3)), Green);
            Write(batch, _game._medFont, text, r.X + (r.Width - Width(_game._medFont, text, 0.7f)) / 2, r.Y + (r.Height - Px(_game._medFont.LineSpacing * 0.7f)) / 2, 0.7f, Color.White);
        }

        void Fill(SpriteBatch batch, Rectangle r, Color c) { batch.Draw(_game.DummyTexture, r, c); }

        static Rectangle Shrink(Rectangle r, int by) { return new Rectangle(r.X + by, r.Y + by, r.Width - 2 * by, r.Height - 2 * by); }

        /// <summary>Names of other mods can hold letters that the game's fonts do not have. Drawing those would be an error.</summary>
        static string Clean(SpriteFont font, string text)
        {
            foreach (char c in text)
                if (c > 126 || c < 32) return new string(Array.ConvertAll(text.ToCharArray(), delegate(char x) { return font.Characters.Contains(x) ? x : '-'; }));
            return text;
        }

        int Width(SpriteFont font, string text, float scale) { text = Clean(font, text); return (int)Math.Ceiling(font.MeasureString(text).X * scale * _s); }

        void Write(SpriteBatch batch, SpriteFont font, string text, int x, int y, float scale, Color c)
        {
            if (!string.IsNullOrEmpty(text)) batch.DrawString(font, Clean(font, text), new Vector2(x, y), c, 0, Vector2.Zero, scale * _s, SpriteEffects.None, 0);
        }

        void WriteRight(SpriteBatch batch, SpriteFont font, string text, int right, int y, float scale, Color c)
        {
            Write(batch, font, text, right - Width(font, text, scale), y, scale, c);
        }
    }
}

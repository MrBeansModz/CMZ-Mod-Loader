using System;
using System.Collections.Generic;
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
    /// <summary>The settings of one mod. Every change is saved at once.</summary>
    class SettingsScreen : Screen
    {
        const int Visible = 6;

        static readonly Color Panel = new Color(18, 20, 24) * 0.94f, RowColor = new Color(38, 41, 48), RowSelected = new Color(58, 63, 74),
            Muted = new Color(170, 174, 182), Green = new Color(98, 200, 80), Gold = new Color(240, 186, 70), Red = new Color(240, 120, 90);

        readonly CastleMinerZGame _game;
        readonly ModInfo _mod;
        readonly ModSettings _settings;
        readonly IList<ModSetting> _all;
        int _selected, _top;        // the row after the last setting is the Back button
        string _error, _note = "";

        float _s;
        Rectangle _panel, _back;

        public SettingsScreen(CastleMinerZGame game, ModInfo mod) : base(true, false)
        {
            _game = game;
            _mod = mod;
            _settings = ModSettings.Of(mod);
            _all = _settings == null ? new List<ModSetting>() : _settings.All;
        }

        // ---- actions ----

        void Change(int index, int by)
        {
            ModSetting s = _all[index];
            string before = s.Text;
            s.Step(by);
            if (s.Text == before) return;
            SoundManager.Instance.PlayInstance("Click");
            try
            {
                _settings.Save();
                _error = null;
            }
            catch (Exception ex)
            {
                _error = "Your change could not be saved. See loader.log.";
                Log.Error("Saving the settings of " + _mod.Name, ex);
            }
            _note = s.NeedsReload ? "Changes after Mods > Reload mods" : "";
            s.TellChanged();
        }

        void Leave()
        {
            SoundManager.Instance.PlayInstance("Click");
            PopMe();
        }

        // ---- layout ----

        int Px(float units) { return (int)Math.Round(units * _s); }

        void Arrange()
        {
            Rectangle screen = Adjuster.ScreenRect;
            _s = Math.Min(Adjuster.ScaleFactor.X, Adjuster.ScaleFactor.Y);
            int width = Px(1000), height = Px(610);
            _panel = new Rectangle((screen.Width - width) / 2, (screen.Height - height) / 2 - Px(12), width, height);
            _back = new Rectangle(_panel.X + Px(24), _panel.Bottom - Px(58), Px(130), Px(42));
            _top = Math.Max(0, Math.Min(_top, _all.Count - Visible));
        }

        Rectangle Row(int i) { return new Rectangle(_panel.X + Px(24), _panel.Y + Px(78) + (i - _top) * Px(76), _panel.Width - Px(48), Px(70)); }
        Rectangle Less(int i) { Rectangle r = Row(i); return new Rectangle(r.Right - Px(300), r.Y + Px(15), Px(40), Px(40)); }
        Rectangle More(int i) { Rectangle r = Row(i); return new Rectangle(r.Right - Px(56), r.Y + Px(15), Px(40), Px(40)); }

        int HitTest(Point p)
        {
            for (int i = _top; i < Math.Min(_all.Count, _top + Visible); i++)
                if (Row(i).Contains(p)) return i;
            return _back.Contains(p) ? _all.Count : -1;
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

            if (keys.WasKeyPressed(Keys.Escape) || controller.PressedButtons.B || controller.PressedButtons.Back) Leave();
            else if (mouse.LeftButtonPressed && under >= 0)
            {
                _selected = under;
                if (under == _all.Count) Leave();
                else if (Less(under).Contains(mouse.Position)) Change(under, -1);
                else if (_all[under] is SwitchSetting || More(under).Contains(mouse.Position)) Change(under, 1);
            }
            else if (keys.WasKeyPressed(Keys.Down) || controller.PressedDPad.Down) Move(1);
            else if (keys.WasKeyPressed(Keys.Up) || controller.PressedDPad.Up) Move(-1);
            else if (_selected == _all.Count) { if (keys.WasKeyPressed(Keys.Enter) || controller.PressedButtons.A) Leave(); }
            else if (keys.WasKeyPressed(Keys.Left) || controller.PressedDPad.Left) Change(_selected, -1);
            else if (keys.WasKeyPressed(Keys.Right) || keys.WasKeyPressed(Keys.Enter) || controller.PressedDPad.Right || controller.PressedButtons.A) Change(_selected, 1);
            return base.OnPlayerInput(input, controller, chatPad, time);
        }

        void Move(int by)
        {
            _selected = (_selected + by + _all.Count + 1) % (_all.Count + 1);
            if (_selected < _all.Count) _top = Math.Max(_selected - Visible + 1, Math.Min(_selected, _top));
        }

        // ---- drawing ----

        protected override void OnDraw(GraphicsDevice device, SpriteBatch batch, GameTime time)
        {
            Arrange();
            batch.Begin();
            Fill(batch, _panel, Panel);
            Write(batch, _game._largeFont, Fit(_game._largeFont, _mod.Name, 0.8f, _panel.Width - Px(48)), _panel.X + Px(24), _panel.Y + Px(10), 0.8f, Color.White);
            for (int i = _top; i < Math.Min(_all.Count, _top + Visible); i++) DrawRow(batch, i);
            if (_all.Count > Visible)
            {
                int height = Px(76) * Visible;
                Fill(batch, new Rectangle(_panel.Right - Px(16), _panel.Y + Px(78) + height * _top / _all.Count, Px(6), height * Visible / _all.Count), Muted);
            }
            Fill(batch, _back, _selected == _all.Count ? Green : RowSelected);
            Centered(batch, _game._medFont, "Back", _back, 0.75f, Color.White);
            string note = _error ?? _note;
            Write(batch, _game._myriadSmall, note, _panel.Right - Px(24) - Width(_game._myriadSmall, note, 1), _back.Y + Px(11), 1, _error != null ? Red : Gold);
            batch.End();
            base.OnDraw(device, batch, time);
        }

        void DrawRow(SpriteBatch batch, int i)
        {
            ModSetting s = _all[i];
            Rectangle r = Row(i);
            Fill(batch, r, i == _selected ? RowSelected : RowColor);
            int room = Px(600);
            Write(batch, _game._medFont, Fit(_game._medFont, s.Name, 0.8f, room), r.X + Px(18), r.Y + Px(6), 0.8f, Color.White);
            Write(batch, _game._myriadSmall, Fit(_game._myriadSmall, s.Help, 1, room), r.X + Px(18), r.Y + Px(40), 1, Muted);

            Rectangle less = Less(i), more = More(i), middle = new Rectangle(less.Right, less.Y, more.X - less.Right, less.Height);
            SwitchSetting on = s as SwitchSetting;
            if (on != null) { Centered(batch, _game._medFont, on.On ? "On" : "Off", middle, 0.8f, on.On ? Green : Muted); return; }
            Fill(batch, less, Panel);
            Centered(batch, _game._medFont, "<", less, 0.8f, Color.White);
            Fill(batch, more, Panel);
            Centered(batch, _game._medFont, ">", more, 0.8f, Color.White);
            Centered(batch, _game._medFont, Fit(_game._medFont, s.Text, 0.75f, middle.Width - Px(8)), middle, 0.75f, Color.White);
        }

        void Fill(SpriteBatch batch, Rectangle r, Color c) { batch.Draw(_game.DummyTexture, r, c); }

        int Width(SpriteFont font, string s, float scale) { return (int)(font.MeasureString(ModMessages.Printable(s, font)).X * scale * _s); }

        void Write(SpriteBatch batch, SpriteFont font, string s, int x, int y, float scale, Color c)
        {
            batch.DrawString(font, ModMessages.Printable(s, font), new Vector2(x, y), c, 0, Vector2.Zero, scale * _s, SpriteEffects.None, 0);
        }

        void Centered(SpriteBatch batch, SpriteFont font, string s, Rectangle r, float scale, Color c)
        {
            Write(batch, font, s, r.Center.X - Width(font, s, scale) / 2, r.Center.Y - (int)(font.LineSpacing * scale * _s / 2), scale, c);
        }

        string Fit(SpriteFont font, string s, float scale, int room)
        {
            if (Width(font, s, scale) <= room) return s;
            while (s.Length > 1 && Width(font, s + "...", scale) > room) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd() + "...";
        }
    }
}

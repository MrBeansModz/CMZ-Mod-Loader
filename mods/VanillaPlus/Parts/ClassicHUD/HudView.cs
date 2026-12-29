using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicHUD
{
    /// <summary>What the HUD shows in one frame. Shares go from 0 to 1.</summary>
    class HudState
    {
        public float Health, Stamina, Armor, ShieldSize, ShieldLeft;
        public bool ShowStamina, Tired, Underwater;
        public float Oxygen;
        public int Selected, Row;               // the row is 0 or 1
        public bool RowNews;                    // something new is in the row that is not shown
        public float Hurt;                      // 1 right after damage, then down to 0
        public double Time;                     // seconds, for things that move
    }

    /// <summary>
    /// Draws the hotbar and everything above it. All sizes are in units of 2 pixels at 720p and
    /// 3 at 1080p, so that every edge is on a whole pixel.
    /// </summary>
    class HudView
    {
        public const int Slots = 8, SlotSize = 26, Pitch = 28, Width = Slots * Pitch + 2, Height = 30, Margin = 2;
        const int RowHeight = 12;

        static readonly Color White = new Color(243, 241, 236), Dark = new Color(24, 25, 28), Dim = new Color(160, 157, 150), News = new Color(242, 184, 75);

        readonly Letters _letters = new Letters();
        SpriteBatch _batch;
        Texture2D _sheet, _white;
        int _unit, _x, _y;                       // the hotbar's top left corner in pixels

        public int Unit { get { return _unit; } }

        /// <summary>The lowest pixel that is free above the hearts and what is over them.</summary>
        public int Top { get; private set; }

        public static int UnitFor(int width, int height)
        {
            return Math.Max(1, Math.Min((int)Math.Round(height / 360f, MidpointRounding.AwayFromZero), width / (Width + 30)));
        }

        public void Begin(SpriteBatch batch, int width, int height)
        {
            GraphicsDevice device = batch.GraphicsDevice;
            int unit = UnitFor(width, height);
            if (_sheet == null || _sheet.IsDisposed || _sheet.GraphicsDevice != device || unit != _unit)
            {
                // The old sheet may still wait in the open batch, so it is left to the garbage collector.
                _sheet = HudArt.Paint(device, unit);
                _white = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
                _white.SetData(new Color[] { Color.White });
            }
            _batch = batch;
            _unit = unit;
            _x = (width - Width * unit) / 2;
            _y = height - (Height + Margin) * unit;
        }

        /// <summary>The space for an item's picture. The game's icons are 64 pixels, so that size is the sharpest.</summary>
        public Rectangle Picture(int slot)
        {
            int all = SlotSize * _unit, size = all - 2 * (all / 14);
            if (Math.Abs(size - 64) < 8) size = 64;
            int off = (all - size) / 2;
            return new Rectangle(_x + (2 + slot * Pitch) * _unit + off, _y + 2 * _unit + off, size, size);
        }

        public void Hotbar(HudState s)
        {
            // The panel's ends keep their shape, and its middle is stretched.
            Rectangle p = HudArt.Panel;
            Sprite(new Rectangle(p.X, p.Y, 10, p.Height), 0, 0);
            _batch.Draw(_sheet, Box(10, 0, Width - 20, Height), new Rectangle((p.X + 10) * _unit, p.Y * _unit, _unit, p.Height * _unit), Color.White);
            Sprite(new Rectangle(p.X + 11, p.Y, 10, p.Height), Width - 10, 0);
            for (int i = 0; i < Slots; i++) Sprite(HudArt.Slot, 2 + i * Pitch, 2);

            for (int row = 0; row < 2; row++)
            {
                bool on = row == s.Row, news = !on && s.RowNews;
                int y = row * 16, size = 9 * _unit;
                Rectangle box = Box(Width + 3, y, 11, 14);
                Sprite(HudArt.Tab, Width + 3, y, on ? White : news ? News : Dark * 0.8f);
                string n = row == 0 ? "1" : "2";
                _letters.Plain(_batch, n, box.Center.X - _letters.Width(_batch.GraphicsDevice, n, size) / 2, box.Center.Y - Letters.Height(size) / 2, size, on || news ? Dark : Dim);
            }
        }

        /// <summary>Drawn behind an item.</summary>
        public void Light(int slot) { Sprite(HudArt.Lit, 2 + slot * Pitch, 2); }

        /// <summary>Drawn over the items, because the frame is a little larger than a slot.</summary>
        public void Selection(int slot) { Sprite(HudArt.Pick, slot * Pitch, 0); }

        public void Count(int slot, int count)
        {
            if (count < 2) return;
            string n = count.ToString();
            Rectangle box = Box(2 + slot * Pitch, 2, SlotSize, SlotSize);
            int size = 7 * _unit;
            _letters.Draw(_batch, n, box.Right - 2 * _unit - _letters.Width(_batch.GraphicsDevice, n, size), box.Bottom - Letters.Height(size) - _unit / 2, size, White, 1);
        }

        /// <summary>The name of the item in hand, centered above everything else.</summary>
        public void Name(string text, float alpha)
        {
            int size = 9 * _unit;
            _letters.Draw(_batch, text, _x + Width * _unit / 2 - _letters.Width(_batch.GraphicsDevice, text, size) / 2, Top - Letters.Height(size) - 2 * _unit, size, White, alpha);
        }

        /// <summary>How much is left of a tool: green, then yellow, then red.</summary>
        public void Wear(int slot, float left)
        {
            left = MathHelper.Clamp(left, 0, 1);
            int x = 2 + slot * Pitch + 3;
            Fill(x, 23, 20, 2, Color.Black * 0.75f);
            Color c = left > 0.5f ? Color.Lerp(new Color(236, 190, 50), new Color(96, 200, 72), left * 2 - 1) : Color.Lerp(new Color(214, 50, 44), new Color(236, 190, 50), left * 2);
            Fill(x, 23, Math.Max(1, (int)Math.Round(20 * left)), 2, c);
        }

        public void Vitals(HudState s)
        {
            int y = -3 - 11;
            int hearts = Halves(s.Health);
            for (int i = 0; i < 10; i++)
            {
                // Hearts tremble when there are only two left.
                int shake = hearts <= 4 ? (int)(s.Time * 9 + i * 5) % 7 == 0 ? 1 : (int)(s.Time * 9 + i * 3) % 5 == 0 ? -1 : 0 : 0;
                Half(HudArt.HeartFull, s.Hurt > 0 && (int)(s.Hurt * 5) % 2 == 0 ? HudArt.HeartHurt : HudArt.HeartEmpty, i * 11, y + shake, hearts - 2 * i, false);
            }
            if (s.ShowStamina)
            {
                int bolts = Halves(s.Stamina);
                for (int i = 0; i < 10; i++) Half(s.Tired ? HudArt.BoltTired : HudArt.BoltFull, HudArt.BoltEmpty, Width - 11 - i * 10, y, bolts - 2 * i, true);
            }

            int left = y - RowHeight, right = y - RowHeight;
            if (s.ShieldSize > 0)
            {
                int size = Halves(s.ShieldSize), full = Halves(s.ShieldLeft);
                for (int i = 0; i * 2 < size; i++) Half(HudArt.HeartGold, HudArt.HeartEmpty, i * 11, left, full - 2 * i, false);
                left -= RowHeight;
            }
            if (s.Armor > 0)
            {
                int shields = Halves(s.Armor);
                for (int i = 0; i < 10; i++) Half(HudArt.ShieldFull, HudArt.ShieldEmpty, i * 10, left, shields - 2 * i, false);
                left -= RowHeight;
            }
            if (s.Underwater)
            {
                int bubbles = (int)Math.Ceiling(MathHelper.Clamp(s.Oxygen, 0, 1) * 10 - 0.01f);
                for (int i = 0; i < bubbles; i++) Sprite(HudArt.BubbleFull, Width - 11 - i * 10, right);
                right -= RowHeight;
            }
            Top = _y + (Math.Min(left, right) + RowHeight - 1) * _unit;
        }

        /// <summary>From 0 to 20. A little health is never shown as none.</summary>
        internal static int Halves(float share) { return (int)Math.Ceiling(MathHelper.Clamp(share, 0, 1) * 20 - 0.01f); }

        /// <summary>One of ten: full, half or empty. A half shows its left side, or its right side when the row empties from the left.</summary>
        void Half(Rectangle full, Rectangle empty, int x, int y, int halves, bool right)
        {
            if (halves < 2) Sprite(empty, x, y);
            if (halves <= 0) return;
            if (halves == 1)
            {
                int w = full.Width / 2, from = right ? full.Width - w : 0;
                full = new Rectangle(full.X + from, full.Y, w, full.Height);
                x += from;
            }
            Sprite(full, x, y);
        }

        void Sprite(Rectangle from, int x, int y) { Sprite(from, x, y, Color.White); }

        void Sprite(Rectangle from, int x, int y, Color c)
        {
            _batch.Draw(_sheet, Box(x, y, from.Width, from.Height), new Rectangle(from.X * _unit, from.Y * _unit, from.Width * _unit, from.Height * _unit), c);
        }

        Rectangle Box(int x, int y, int w, int h) { return new Rectangle(_x + x * _unit, _y + y * _unit, w * _unit, h * _unit); }
        void Fill(int x, int y, int w, int h, Color c) { _batch.Draw(_white, Box(x, y, w, h), c); }
    }
}

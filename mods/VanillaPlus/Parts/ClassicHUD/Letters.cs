using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Gdi = System.Drawing;

namespace ClassicHUD
{
    /// <summary>
    /// Text in the font of the Slate crafting screen. Each letter is painted once for each size, so that a text
    /// that changes all the time, such as ammo, costs nothing.
    /// </summary>
    class Letters
    {
        struct Letter { public Texture2D Picture; public float Advance; }

        readonly Dictionary<int, Letter> _letters = new Dictionary<int, Letter>();
        readonly Dictionary<int, Gdi.Font> _fonts = new Dictionary<int, Gdi.Font>();
        readonly Gdi.StringFormat _format;
        GraphicsDevice _device;

        public Letters()
        {
            _format = new Gdi.StringFormat(Gdi.StringFormat.GenericTypographic);
            _format.FormatFlags |= Gdi.StringFormatFlags.MeasureTrailingSpaces | Gdi.StringFormatFlags.NoWrap;
        }

        public static int Height(int size) { return (int)Math.Ceiling(size * 1.33f); }

        public int Width(GraphicsDevice device, string s, int size)
        {
            float w = 0;
            for (int i = 0; i < s.Length; i++) w += Get(device, s[i], size).Advance;
            return (int)Math.Ceiling(w);
        }

        /// <summary>One line with a soft dark edge, so that it can be read on anything.</summary>
        public void Draw(SpriteBatch batch, string s, int x, int y, int size, Color color, float alpha)
        {
            int edge = Math.Max(1, size / 14);
            for (int i = 0; i < 9; i++)
                if (i != 4) Line(batch, s, x + (i % 3 - 1) * edge, y + (i / 3 - 1) * edge, size, Color.Black * (0.45f * alpha));
            Line(batch, s, x, y, size, color * alpha);
        }

        public void Plain(SpriteBatch batch, string s, int x, int y, int size, Color color) { Line(batch, s, x, y, size, color); }

        void Line(SpriteBatch batch, string s, float x, int y, int size, Color color)
        {
            for (int i = 0; i < s.Length; i++)
            {
                Letter l = Get(batch.GraphicsDevice, s[i], size);
                batch.Draw(l.Picture, new Vector2((int)Math.Round(x), y), color);
                x += l.Advance;
            }
        }

        Letter Get(GraphicsDevice device, char c, int size)
        {
            if (_device != device) { _letters.Clear(); _device = device; }
            int key = size << 16 | c;
            Letter l;
            if (_letters.TryGetValue(key, out l)) return l;
            Gdi.Font font;
            // Windows picks another font by itself if this one is missing.
            if (!_fonts.TryGetValue(size, out font)) _fonts[size] = font = new Gdi.Font("Segoe UI Semibold", size, Gdi.FontStyle.Regular, Gdi.GraphicsUnit.Pixel);
            string s = c.ToString();
            using (Gdi.Bitmap ruler = new Gdi.Bitmap(1, 1))
            using (Gdi.Graphics measure = Gdi.Graphics.FromImage(ruler))
            {
                measure.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                l.Advance = measure.MeasureString(s, font, int.MaxValue, _format).Width;
            }
            int w = (int)Math.Ceiling(l.Advance) + 2, h = Height(size) + 1;
            Color[] px = new Color[w * h];
            using (Gdi.Bitmap b = new Gdi.Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Gdi.Graphics g = Gdi.Graphics.FromImage(b))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(s, font, Gdi.Brushes.White, 0, 0, _format);
                }
                BitmapData d = b.LockBits(new Gdi.Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] raw = new byte[d.Stride * h];
                Marshal.Copy(d.Scan0, raw, 0, raw.Length);
                b.UnlockBits(d);
                for (int i = 0; i < px.Length; i++) px[i] = Color.White * (raw[i / w * d.Stride + i % w * 4 + 3] / 255f);
            }
            l.Picture = new Texture2D(device, w, h, false, SurfaceFormat.Color);
            l.Picture.SetData(px);
            return _letters[key] = l;
        }
    }
}

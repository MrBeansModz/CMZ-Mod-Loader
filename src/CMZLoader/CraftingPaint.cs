using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Gdi = System.Drawing;

namespace CMZLoader
{
    /// <summary>
    /// Rounded boxes and text, drawn at the exact pixel size they are shown at, so they stay sharp on
    /// any screen. Colors are premultiplied.
    /// </summary>
    static class CraftingPaint
    {
        const int MaxLines = 1500;
        static readonly Dictionary<string, Texture2D> Lines = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, string[]> Wrapped = new Dictionary<string, string[]>();
        static readonly Dictionary<string, int> Widths = new Dictionary<string, int>();
        static readonly Dictionary<int, Texture2D> Corners = new Dictionary<int, Texture2D>();
        static readonly Dictionary<string, Gdi.Font> Fonts = new Dictionary<string, Gdi.Font>();
        static readonly Gdi.Bitmap Scratch = new Gdi.Bitmap(1, 1);
        static readonly Gdi.Graphics Ruler = MakeRuler();
        static readonly Gdi.StringFormat Format = MakeFormat();

        static GraphicsDevice _device;
        static SpriteBatch _batch;

        /// <summary>Call before each frame. The cache may only be emptied here, while nothing is waiting to be drawn.</summary>
        public static void Frame(GraphicsDevice device, SpriteBatch batch)
        {
            _device = device; _batch = batch;
            if (Lines.Count <= MaxLines) return;
            foreach (Texture2D t in Lines.Values) t.Dispose();
            Lines.Clear();
            Wrapped.Clear();
            Widths.Clear();
        }

        public static Color Ink(int r, int g, int b, float alpha) { return new Color(r, g, b) * alpha; }

        // ---- boxes ----

        public static void Box(Rectangle r, int radius, Color c) { Slice(r, radius, 0, c); }
        public static void Outline(Rectangle r, int radius, int thickness, Color c) { Slice(r, radius, thickness, c); }

        /// <summary>Stretches the middle of a small rounded square, and keeps its corners.</summary>
        static void Slice(Rectangle r, int radius, int thickness, Color c)
        {
            radius = Math.Max(1, Math.Min(radius, Math.Min(r.Width, r.Height) / 2));
            int e = Math.Max(radius, thickness), w = r.Width - 2 * e, h = r.Height - 2 * e;
            if (w < 0 || h < 0) return;
            Texture2D t = Corner(radius, thickness, 2 * e + 1);
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    if (thickness > 0 && row == 1 && col == 1) continue;
                    Rectangle from = new Rectangle(col == 0 ? 0 : col == 1 ? e : e + 1, row == 0 ? 0 : row == 1 ? e : e + 1, col == 1 ? 1 : e, row == 1 ? 1 : e);
                    Rectangle to = new Rectangle(r.X + (col == 0 ? 0 : col == 1 ? e : e + w), r.Y + (row == 0 ? 0 : row == 1 ? e : e + h), col == 1 ? w : e, row == 1 ? h : e);
                    if (to.Width > 0 && to.Height > 0) _batch.Draw(t, to, from, c);
                }
        }

        static Texture2D Corner(int radius, int thickness, int size)
        {
            int key = radius * 100 + thickness;
            Texture2D t;
            if (Corners.TryGetValue(key, out t)) return t;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float half = size / 2f, dx = Math.Abs(x + 0.5f - half) - half + radius, dy = Math.Abs(y + 0.5f - half) - half + radius;
                    float outX = Math.Max(dx, 0), outY = Math.Max(dy, 0);
                    float d = (float)Math.Sqrt(outX * outX + outY * outY) + Math.Min(Math.Max(dx, dy), 0) - radius;
                    float cover = MathHelper.Clamp(0.5f - d, 0, 1);
                    if (thickness > 0) cover *= MathHelper.Clamp(d + thickness + 0.5f, 0, 1);
                    px[y * size + x] = Color.White * cover;
                }
            t = new Texture2D(_device, size, size, false, SurfaceFormat.Color);
            t.SetData(px);
            return Corners[key] = t;
        }

        // ---- text ----

        static string Key(string s, int px, bool bold) { return px + (bold ? "b" : "r") + s; }

        public static int Width(string s, int px, bool bold)
        {
            if (s.Length == 0) return 0;
            string key = Key(s, px, bold);
            int w;
            if (!Widths.TryGetValue(key, out w))
                Widths[key] = w = (int)Math.Ceiling(Ruler.MeasureString(s, GetFont(px, bold), int.MaxValue, Format).Width);
            return w;
        }

        public static int LineHeight(int px) { return (int)Math.Ceiling(px * 1.33f); }

        /// <summary>Draws one line with its top left corner at (x, y).</summary>
        public static void Text(string s, int x, int y, int px, bool bold, Color c)
        {
            if (s.Length > 0) _batch.Draw(Get(s, px, bold), new Vector2(x, y), c);
        }

        /// <summary>Splits text into lines that fit, and shortens the last one if there is too much.</summary>
        public static string[] Wrap(string s, int px, bool bold, int width, int maxLines)
        {
            string key = width + "/" + maxLines + "|" + Key(s, px, bold);
            string[] done;
            if (Wrapped.TryGetValue(key, out done)) return done;
            List<string> lines = new List<string>();
            string line = "";
            foreach (string word in s.Replace('\r', ' ').Replace('\n', ' ').Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || Width(longer, px, bold) <= width) { line = longer; continue; }
                lines.Add(line);
                line = word;
            }
            if (line.Length > 0) lines.Add(line);
            if (lines.Count > maxLines)
            {
                lines[maxLines - 1] += " " + lines[maxLines];
                lines.RemoveRange(maxLines, lines.Count - maxLines);
            }
            for (int i = 0; i < lines.Count; i++)
            {
                string fit = lines[i];
                while (fit.Length > 2 && Width(fit, px, bold) > width) fit = fit.Substring(0, fit.Length - 2).TrimEnd() + (char)0x2026;
                lines[i] = fit;
            }
            return Wrapped[key] = lines.ToArray();
        }

        static Gdi.Font GetFont(int px, bool bold)
        {
            string key = px + (bold ? "b" : "r");
            Gdi.Font f;
            // Windows picks another font by itself if this one is missing.
            if (!Fonts.TryGetValue(key, out f))
                Fonts[key] = f = new Gdi.Font(bold ? "Segoe UI Semibold" : "Segoe UI", Math.Max(1, px), Gdi.FontStyle.Regular, Gdi.GraphicsUnit.Pixel);
            return f;
        }

        static Texture2D Get(string s, int px, bool bold)
        {
            string key = Key(s, px, bold);
            Texture2D t;
            if (Lines.TryGetValue(key, out t)) return t;
            int w = Width(s, px, bold) + 2, h = LineHeight(px) + 1;
            byte[] raw;
            int stride;
            using (Gdi.Bitmap b = new Gdi.Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Gdi.Graphics g = Gdi.Graphics.FromImage(b))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(s, GetFont(px, bold), Gdi.Brushes.White, 0, 0, Format);
                }
                BitmapData d = b.LockBits(new Gdi.Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                stride = d.Stride;
                raw = new byte[stride * h];
                Marshal.Copy(d.Scan0, raw, 0, raw.Length);
                b.UnlockBits(d);
            }
            Color[] c = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    byte a = raw[y * stride + x * 4 + 3];
                    c[y * w + x] = new Color(a, a, a, a);
                }
            t = new Texture2D(_device, w, h, false, SurfaceFormat.Color);
            t.SetData(c);
            return Lines[key] = t;
        }

        static Gdi.Graphics MakeRuler()
        {
            Gdi.Graphics g = Gdi.Graphics.FromImage(Scratch);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            return g;
        }

        static Gdi.StringFormat MakeFormat()
        {
            Gdi.StringFormat f = new Gdi.StringFormat(Gdi.StringFormat.GenericTypographic);
            f.FormatFlags |= Gdi.StringFormatFlags.MeasureTrailingSpaces | Gdi.StringFormatFlags.NoWrap;
            return f;
        }
    }
}

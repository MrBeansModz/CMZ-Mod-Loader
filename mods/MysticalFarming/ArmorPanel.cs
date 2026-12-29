using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Drawing.UI;
using DNA.Input;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Gdi = System.Drawing;

namespace MysticalFarming
{
    /// <summary>
    /// The four armor slots on the crafting screen, and the worn armor on the HUD. A mod's crafting screen
    /// can offer room with CraftingSide.Area. On the game's own screen the slots go above the inventory.
    /// </summary>
    static class ArmorPanel
    {
        /// <summary>Where everything is, in screen pixels.</summary>
        internal sealed class Layout
        {
            public Rectangle Panel;             // clicks in here never reach the game
            public readonly Rectangle[] Slots = new Rectangle[4];
            public readonly Rectangle[] Small = new Rectangle[8];   // augments: the first ones in the lower right corners, the second ones in the lower left
            public float Unit;                  // pixels per canvas unit
            public bool Own;                    // on the game's own screen
        }

        static readonly Color Back = Ink(24, 25, 28, 0.95f), Slot = Ink(46, 48, 54, 1), SlotHover = Ink(78, 81, 90, 1),
            White = Ink(243, 241, 236, 1), Soft = Ink(201, 198, 191, 1), Dark = Ink(24, 25, 28, 1), Gold = Ink(242, 184, 75, 1);

        static GraphicsDevice _device;
        static Texture2D _box, _edge;
        static readonly Texture2D[] Ghosts = new Texture2D[4];

        static Color Ink(int r, int g, int b, float alpha) { return new Color(r, g, b) * alpha; }

        internal static void Build(GraphicsDevice device) { _device = device; }

        internal static void Paint()
        {
            Art.Paint(delegate { return IconPainter.RoundBox(false); }, delegate(Texture2D t) { _box = t; });
            Art.Paint(delegate { return IconPainter.RoundBox(true); }, delegate(Texture2D t) { _edge = t; });
            for (int p = 0; p < Ghosts.Length; p++)
            {
                int piece = p;
                Art.Paint(delegate { return IconPainter.ArmorGhost(piece); }, delegate(Texture2D t) { Ghosts[piece] = t; });
            }
        }

        /// <summary>A square texture with smaller copies, so that it stays smooth when it is drawn small.</summary>
        internal static Texture2D Texture(GraphicsDevice device, Color[] px)
        {
            int size = (int)Math.Sqrt(px.Length);
            Texture2D t = new Texture2D(device, size, size, true, SurfaceFormat.Color);
            for (int level = 0; level < t.LevelCount; level++, size /= 2)
            {
                t.SetData(level, null, px, 0, px.Length);
                if (size > 1) px = IconPainter.Halve(px, size);
            }
            return t;
        }

        // ---- layout ----

        internal static Layout Measure(Rectangle side, Rectangle background, float scale)
        {
            Layout l = new Layout();
            l.Own = side.Width <= 0 || side.Height <= 0;
            float x, y, size, pitch;
            int columns;
            if (l.Own)
            {
                // The strip above the inventory grid, which starts at (646, 96) with its title at 70.
                l.Unit = scale;
                l.Panel = new Rectangle(background.X + Px(l, 642), background.Y + Px(l, 8), Px(l, 244), Px(l, 56));
                x = l.Panel.X + Px(l, 5); y = l.Panel.Y + Px(l, 5); size = 46; pitch = 48; columns = 4;
            }
            else
            {
                l.Unit = Math.Min(side.Width / 150f, side.Height / 160f);
                l.Panel = side;
                x = side.X; y = side.Y + Px(l, 28); size = 62; pitch = 67; columns = 2;
            }
            for (int i = 0; i < l.Slots.Length; i++)
                l.Slots[i] = new Rectangle((int)x + Px(l, i % columns * pitch), (int)y + Px(l, i / columns * pitch), Px(l, size), Px(l, size));
            for (int i = 0; i < l.Slots.Length; i++)
            {
                Rectangle r = l.Slots[i];
                int small = r.Width * 2 / 5;
                l.Small[i] = new Rectangle(r.Right - small, r.Bottom - small, small, small);
                l.Small[i + Armor.Pieces] = new Rectangle(r.X, r.Bottom - small, small, small);
            }
            return l;
        }

        static int Px(Layout l, float v) { return (int)Math.Round(v * l.Unit); }

        static Layout Current(Rectangle background) { return Measure(CraftingSide.Area, background, Screen.Adjuster.ScaleFactor.Y); }

        /// <summary>The slot under the mouse as Armor counts them, or -1. What the mouse holds decides between the big and the small ones.
        /// A second small one that is not shown is a part of the big one.</summary>
        internal static int SlotAt(Layout l, Point mouse, InventoryItem held)
        {
            int big = Array.FindIndex(l.Slots, delegate(Rectangle r) { return r.Contains(mouse); });
            if (big < 0) return -1;
            int id = held == null ? 0 : (int)held.ItemClass.ID;
            if (held != null && !Augments.IsAugment(id)) return big;
            if (l.Small[big].Contains(mouse)) return big + Armor.Pieces;
            if (Armor.SecondShown(big) && l.Small[big + Armor.Pieces].Contains(mouse)) return big + 2 * Armor.Pieces;
            return held == null ? big : Armor.AugmentSlotOf(big, id);
        }

        // ---- the crafting screen ----

        static void Draw(SpriteBatch batch, Layout l, InventoryItem held, Point mouse)
        {
            // Only here, before the batch holds any of them: XNA refuses to draw a texture that was disposed after it was queued.
            if (Lines.Count > 300) { foreach (Texture2D old in Lines.Values) old.Dispose(); Lines.Clear(); }
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
            try
            {
                string total = (Armor.Total() * 100).ToString("0") + "%";
                if (l.Own)
                {
                    Box(batch, _box, l.Panel, Px(l, 10), Back);
                    int middle = (l.Slots[3].Right + l.Panel.Right) / 2;
                    Text(batch, "Armor", middle - Width("Armor", Px(l, 13), false) / 2, l.Panel.Y + Px(l, 9), Px(l, 13), false, Soft);
                    Text(batch, total, middle - Width(total, Px(l, 16), true) / 2, l.Panel.Y + Px(l, 26), Px(l, 16), true, White);
                }
                else
                {
                    Text(batch, "Armor", l.Panel.X, l.Panel.Y, Px(l, 14), true, Soft);
                    Text(batch, total, l.Slots[1].Right - Width(total, Px(l, 14), true), l.Panel.Y, Px(l, 14), true, White);
                }

                for (int p = 0; p < l.Slots.Length; p++)
                {
                    Rectangle r = l.Slots[p];
                    int pad = r.Width / 14, id = Armor.Worn(p);
                    Rectangle inside = new Rectangle(r.X + pad, r.Y + pad, r.Width - 2 * pad, r.Height - 2 * pad);
                    Box(batch, _box, r, Px(l, 7), SlotAt(l, mouse, held) == p ? SlotHover : Slot);
                    if (id == 0) batch.Draw(Ghosts[p], inside, Color.White * 0.22f);
                    else InventoryItem.GetClass((InventoryItemIDs)id).Draw2D(batch, inside, Color.White);
                    // Shows where the piece on the mouse goes.
                    if (Armor.Fits(held, p)) Box(batch, _edge, r, Px(l, 7), Gold);

                    if (id != 0 || Armor.Worn(p + Armor.Pieces) != 0 || Armor.Fits(held, p + Armor.Pieces)) DrawSmall(batch, l, p + Armor.Pieces, held, mouse);
                    if (Armor.SecondShown(p)) DrawSmall(batch, l, p + 2 * Armor.Pieces, held, mouse);
                }

                if (held != null) DrawHeld(batch, l, held, mouse);
                else if (SlotAt(l, mouse, null) >= 0) Tip(batch, l, SlotAt(l, mouse, null));
            }
            finally { batch.End(); }
        }

        static void DrawSmall(SpriteBatch batch, Layout l, int slot, InventoryItem held, Point mouse)
        {
            int augment = Armor.Worn(slot);
            bool fits = Armor.Fits(held, slot);
            Rectangle r = l.Small[slot - Armor.Pieces];
            Box(batch, _box, r, Px(l, 5), SlotAt(l, mouse, held) == slot ? SlotHover : Back);
            // Faint without fitting armor, because it does nothing then.
            if (augment != 0) InventoryItem.GetClass((InventoryItemIDs)augment).Draw2D(batch, r, Color.White * (Armor.Works(slot) ? 1 : 0.4f));
            if (augment == 0 || fits) Box(batch, _edge, r, Px(l, 5), fits ? Gold : Soft * 0.5f);
        }

        /// <summary>The slots were drawn over the item on the mouse, so it is drawn again in the same place.</summary>
        static void DrawHeld(SpriteBatch batch, Layout l, InventoryItem held, Point mouse)
        {
            Rectangle screen = Screen.Adjuster.ScreenRect;
            int size = l.Own ? (int)(59 * Screen.Adjuster.ScaleFactor.Y) : (int)Math.Round(56 * Math.Min(screen.Width / 1280f, screen.Height / 720f));
            Rectangle at = new Rectangle(mouse.X - size / 2, mouse.Y - size / 2, size, size);
            if (!at.Intersects(l.Panel)) return;
            if (!l.Own) at.Inflate(-size / 14, -size / 14);
            held.Draw2D(batch, at);
        }

        static void Tip(SpriteBatch batch, Layout l, int piece)
        {
            int id = Armor.Worn(piece), big = Px(l, 14), small = Px(l, 13);
            bool augment = piece >= Armor.Pieces;
            string name = id == 0 ? augment ? "Augment slot" : Farm.ArmorPieces[piece] : InventoryItem.GetClass((InventoryItemIDs)id).Name;
            string more = augment ? AugmentTip(id, Armor.Works(piece), piece >= 2 * Armor.Pieces) : id == 0 ? "Nothing worn" : "Takes away " + Armor.Percent(Armor.Protection(id)) + " of damage";
            string set = !augment && Armor.Works(piece + 2 * Armor.Pieces) ? Armor.SetBonus : "";
            int w = Math.Max(Math.Max(Width(name, big, true), Width(more, small, false)), set == "" ? 0 : Width(set, small, false)) + Px(l, 20), h = Px(l, set == "" ? 48 : 66);
            Rectangle slot = l.Slots[piece % Armor.Pieces];
            int y = slot.Y - h - Px(l, 5);
            if (y < 0) y = slot.Bottom + Px(l, 5);
            Rectangle box = new Rectangle(Math.Max(4, Math.Min(slot.X, Screen.Adjuster.ScreenRect.Right - w - 4)), y, w, h);
            Box(batch, _box, box, Px(l, 7), White);
            Text(batch, name, box.X + Px(l, 10), box.Y + Px(l, 5), big, true, Dark);
            Text(batch, more, box.X + Px(l, 10), box.Y + Px(l, 25), small, false, Dark);
            if (set != "") Text(batch, set, box.X + Px(l, 10), box.Y + Px(l, 43), small, false, Dark);
        }

        static string AugmentTip(int id, bool works, bool second)
        {
            int level;
            AugmentDef d = Augments.Find(id, out level);
            return d == null ? "Put an augment here" : works ? string.Format(d.Text, d.Values[level - 1]) : "Works when you wear " + (second ? "awakened " : "") + "armor here";
        }

        /// <summary>Stretches the middle of a rounded square, and keeps its corners.</summary>
        static void Box(SpriteBatch batch, Texture2D t, Rectangle r, int radius, Color c)
        {
            const int Side = 32, Corner = 12;
            radius = Math.Max(1, Math.Min(radius, Math.Min(r.Width, r.Height) / 2));
            int[] from = { 0, Corner, Side - Corner, Side };
            int[] xs = { r.X, r.X + radius, r.Right - radius, r.Right }, ys = { r.Y, r.Y + radius, r.Bottom - radius, r.Bottom };
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    batch.Draw(t, new Rectangle(xs[col], ys[row], xs[col + 1] - xs[col], ys[row + 1] - ys[row]),
                        new Rectangle(from[col], from[row], from[col + 1] - from[col], from[row + 1] - from[row]), c);
        }

        // ---- text, sharp at any size, in the font of the Slate crafting screen ----

        static readonly Dictionary<string, Texture2D> Lines = new Dictionary<string, Texture2D>();

        static int Width(string s, int px, bool bold) { return Line(s, px, bold).Width; }

        static void Text(SpriteBatch batch, string s, int x, int y, int px, bool bold, Color c) { batch.Draw(Line(s, px, bold), new Vector2(x, y), c); }

        /// <summary>One line in white. They are kept until there are many, see Draw.</summary>
        static Texture2D Line(string s, int px, bool bold)
        {
            px = Math.Max(1, px);
            string key = px + (bold ? "b" : "r") + s;
            Texture2D t;
            if (Lines.TryGetValue(key, out t)) return t;
            int w, h;
            Color[] c = DrawLine(s, px, bold, out w, out h);
            t = new Texture2D(_device, w, h, false, SurfaceFormat.Color);
            t.SetData(c);
            return Lines[key] = t;
        }

        internal static Color[] DrawLine(string s, int px, bool bold, out int w, out int h)
        {
            using (Gdi.Font font = new Gdi.Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, Gdi.FontStyle.Regular, Gdi.GraphicsUnit.Pixel))
            using (Gdi.Bitmap ruler = new Gdi.Bitmap(1, 1))
            using (Gdi.Graphics measure = Gdi.Graphics.FromImage(ruler))
            {
                measure.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                w = (int)Math.Ceiling(measure.MeasureString(s, font, int.MaxValue, Gdi.StringFormat.GenericTypographic).Width) + 2;
                h = (int)Math.Ceiling(px * 1.33f) + 1;
                using (Gdi.Bitmap b = new Gdi.Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (Gdi.Graphics g = Gdi.Graphics.FromImage(b))
                    {
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        g.DrawString(s, font, Gdi.Brushes.White, 0, 0, Gdi.StringFormat.GenericTypographic);
                    }
                    BitmapData d = b.LockBits(new Gdi.Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    byte[] raw = new byte[d.Stride * h];
                    Marshal.Copy(d.Scan0, raw, 0, raw.Length);
                    b.UnlockBits(d);
                    Color[] c = new Color[w * h];
                    for (int i = 0; i < c.Length; i++)
                    {
                        byte a = raw[i / w * d.Stride + i % w * 4 + 3];
                        c[i] = new Color(a, a, a, a);
                    }
                    return c;
                }
            }
        }

        // ---- the HUD ----

        /// <summary>Where the shield of Absorption is drawn: right under the health bar and on the same scale, so half of its width stands for half of the health.</summary>
        internal static Rectangle ShieldBar(Rectangle screen, float scale, int barWidth, int barHeight, int fullWidth, float share)
        {
            return new Rectangle((int)(screen.Center.X - barWidth * 1.1f * scale) + (int)(56 * scale), (int)(screen.Top + (20.5f + barHeight) * scale), (int)(fullWidth * share * scale), Math.Max(3, (int)(5 * scale)));
        }

        /// <summary>Under the health bar: the shield, the worn pieces, then the total.</summary>
        static void DrawHud(SpriteBatch batch, Sprite bar, Sprite full)
        {
            float scale = Screen.Adjuster.ScaleFactor.Y;
            Rectangle screen = Screen.Adjuster.ScreenRect;
            int size = (int)(22 * scale), y = (int)(screen.Top + (26 + bar.Height) * scale);
            // The filled part of the bar starts 56 units into it.
            float x = (int)(screen.Center.X - bar.Width * 1.1f * scale) + 56 * scale;
            SpriteFont font = CastleMinerZGame.Instance._smallFont;
            string text = (Armor.Total() * 100).ToString("0") + "%";

            batch.Begin();
            try
            {
                MoreAugments.ShieldState shield = MoreAugments.Shield;
                if (shield.Size > 0)
                {
                    Rectangle all = ShieldBar(screen, scale, bar.Width, bar.Height, full.Width, shield.Size), left = ShieldBar(screen, scale, bar.Width, bar.Height, full.Width, shield.Left);
                    Box(batch, _box, all, all.Height / 2, Back);
                    if (left.Width > 1) Box(batch, _box, left, left.Height / 2, Gold);
                }
                for (int p = 0; p < 4; p++)
                {
                    int id = Armor.Worn(p);
                    if (id == 0) continue;
                    InventoryItem.GetClass((InventoryItemIDs)id).Draw2D(batch, new Rectangle((int)x, y, size, size), Color.White * 0.9f);
                    x += size + 2 * scale;
                }
                DrawingTools.DrawOutlinedText(batch, font, text, new Vector2((int)(x + 3 * scale), (int)(y + (size - font.LineSpacing * scale) / 2)),
                    Color.White, Color.Black, 1, scale, 0f, Vector2.Zero);
            }
            finally { batch.End(); }
        }

        // ---- patches ----

        /// <summary>Low priority: the Slate screen's own prefix must have run before a click is kept from the game.</summary>
        [HarmonyPatch(typeof(CraftingScreen), "OnPlayerInput")]
        [HarmonyPriority(Priority.Low)]
        static class InputPatch
        {
            static bool Prefix(InputManager inputManager, ref bool __result, ref InventoryItem ____holdingItem, ref bool ____hitTestTrue,
                ref Point ____mousePointerLocation, Rectangle ____backgroundRectangle, InGameHUD ____hud)
            {
                if (!Armor.Active || !(inputManager.Mouse.LeftButtonPressed || inputManager.Mouse.RightButtonPressed)) return true;
                InventoryItem held = ____holdingItem;
                bool ours = false;
                Farm.Guard("Armor slots", delegate
                {
                    Layout l = Current(____backgroundRectangle);
                    Point mouse = inputManager.Mouse.Position;
                    if (!l.Panel.Contains(mouse)) return;
                    ours = true;
                    int slot = SlotAt(l, mouse, held);
                    if (slot < 0 || !inputManager.Mouse.LeftButtonPressed) return;
                    bool shift = inputManager.Keyboard.IsKeyDown(Keys.LeftShift) || inputManager.Keyboard.IsKeyDown(Keys.RightShift);
                    held = Armor.ClickSlot(____hud.PlayerInventory, slot, held, shift);
                });
                if (!ours) return true;
                ____holdingItem = held;
                // What the game would have done for a mouse that also moved.
                ____mousePointerLocation = inputManager.Mouse.Position;
                ____hitTestTrue = false;
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(CraftingScreen), "Draw")]
        static class DrawPatch
        {
            static void Postfix(SpriteBatch spriteBatch, InventoryItem ____holdingItem, Point ____mousePointerLocation, Rectangle ____backgroundRectangle)
            {
                if (!Armor.Active) return;
                Farm.Guard("Drawing armor slots", delegate { Draw(spriteBatch, Current(____backgroundRectangle), ____holdingItem, ____mousePointerLocation); });
            }
        }

        [HarmonyPatch(typeof(InGameHUD), "OnDraw")]
        static class HudPatch
        {
            static void Postfix(SpriteBatch spriteBatch, bool ____hideUI, Sprite ____emptyHealthBar, Sprite ____fullHealthBar)
            {
                if (____hideUI) return;
                // Another mod may draw the player's bars, and shows armor and shield its own way.
                MoreAugments.ShieldState shield = MoreAugments.Shield;
                bool on = Armor.Active;
                PlayerHud.Armor = on ? Armor.Total() : 0;
                PlayerHud.ShieldSize = on ? shield.Size : 0;
                PlayerHud.ShieldLeft = on ? shield.Left : 0;
                if (PlayerHud.Replaced || Armor.Total() <= 0) return;
                Farm.Guard("Drawing worn armor", delegate { DrawHud(spriteBatch, ____emptyHealthBar, ____fullHealthBar); });
            }
        }
    }
}

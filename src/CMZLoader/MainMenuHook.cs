using System;
using System.Collections.Generic;
using System.Reflection;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Drawing.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CMZLoader
{
    /// <summary>Adds the Mods entry and the studio credit to the game's main menu.</summary>
    static class MainMenuHook
    {
        const string Credit = "CastleMiner Z by DigitalDNA Games";
        const string CreditSite = "www.DigitalDNAGames.com";

        // The game casts every tag to its own enum and ignores values it does not know.
        const MainMenuItems ModsTag = (MainMenuItems)1000;

        static bool _creditBroken;

        internal static void Install(CastleMinerZGame game)
        {
            try
            {
                FieldInfo field = AccessTools.Field(typeof(FrontEndScreen), "_mainMenu");
                MainMenu menu = field == null || game.FrontEnd == null ? null : field.GetValue(game.FrontEnd) as MainMenu;
                if (menu == null) throw new MissingFieldException("This game version builds its main menu differently.");

                List<MenuItemElement> items = menu.MenuItems;
                int at = items.FindIndex(delegate(MenuItemElement i) { return MainMenuItems.Options.Equals(i.Tag); });
                items.Insert(at < 0 ? items.Count : at, new MenuItemElement("Mods", ModsTag));

                menu.MenuItemSelected += delegate(object sender, SelectedMenuItemArgs e)
                {
                    if (ModsTag.Equals(e.MenuItem.Tag)) game.FrontEnd._uiGroup.PushScreen(new ModsScreen(game));
                };
                menu.AfterDraw += delegate(object sender, DrawEventArgs e) { DrawCredit(game, e.SpriteBatch); };
            }
            catch (Exception ex)
            {
                Log.Error("Could not add Mods to the main menu. Use the launcher to switch mods", ex);
            }
        }

        static void DrawCredit(CastleMinerZGame game, SpriteBatch batch)
        {
            if (_creditBroken) return;
            try
            {
                Rectangle screen = Screen.Adjuster.ScreenRect;
                float s = Screen.Adjuster.ScaleFactor.Y;
                batch.Begin();
                Line(batch, game._medFont, Credit, screen.Right - 20 * s, screen.Bottom - 68 * s, 0.75f * s, Color.White);
                Line(batch, game._medFont, CreditSite, screen.Right - 20 * s, screen.Bottom - 42 * s, 0.75f * s, Color.LightGray);
                batch.End();
            }
            catch (Exception ex)
            {
                _creditBroken = true;
                Log.Error("Could not draw the studio credit", ex);
            }
        }

        static void Line(SpriteBatch batch, SpriteFont font, string text, float right, float y, float scale, Color color)
        {
            Vector2 at = new Vector2((int)(right - font.MeasureString(text).X * scale), (int)y);
            batch.DrawOutlinedText(font, text, at, color, Color.Black, Math.Max(1, (int)scale), scale, 0f, Vector2.Zero);
        }
    }
}

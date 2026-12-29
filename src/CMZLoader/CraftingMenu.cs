using System;
using System.Collections.Generic;
using System.Reflection;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing.UI;
using DNA.Drawing.UI.Controls;
using DNA.Input;
using DNA.Timers;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CMZLoader
{
    /// <summary>
    /// Decides which crafting screen is shown, and puts the crafting menu in place of the game's own. The game's screen has
    /// room for few recipes and no mod tabs, so:
    /// - Slate UI is on, or it is not installed and a mod has tabs: the crafting menu.
    /// - Slate UI is there but off, and a mod has tabs: the game's own screen, with a button that leads to the crafting menu.
    /// - Otherwise nothing is changed.
    /// If the menu breaks, the game's own screen takes over, so crafting always works.
    /// </summary>
    public static class CraftingMenu
    {
        const string Slate = "SlateUI";

        static bool _wanted, _broken, _open, _button;

        /// <summary>For a mod that wants the crafting menu even if no mod has tabs. Call it from Load().</summary>
        public static void Use() { _wanted = true; }

        /// <summary>True while the player looks at the crafting menu.</summary>
        public static bool Showing
        {
            get
            {
                GameScreen gs = CastleMinerZGame.Instance.GameScreen;
                return On && gs != null && gs._blockCraftingScreen != null && gs._uiGroup.Contains(gs._blockCraftingScreen);
            }
        }

        internal static bool On { get { return _open && !_broken; } }
        internal static bool CanGoBack { get { return _button; } }

        /// <summary>From one screen to the other.</summary>
        internal static void Swap()
        {
            _open = !_open;
            CraftingSide.Area = Rectangle.Empty;
            GameScreen gs = CastleMinerZGame.Instance.GameScreen;
            if (_open && gs != null) Run("Opening", delegate { CraftingView.Open(gs._blockCraftingScreen); });
        }

        internal static void Install(List<ModInfo> found)
        {
            bool tabs = CraftingTabs.All.Count > 0;
            // Off by its own switch. If all of Vanilla + is off, that says nothing about the crafting screen.
            bool off = !_wanted && found != null && found.Exists(delegate(ModInfo m)
            {
                return m.ReplacedBy == null && string.Equals(m.Id, Slate, StringComparison.OrdinalIgnoreCase) && (m.Parent == null || m.Parent.Enabled);
            });
            _button = off && tabs;
            _open = _wanted || tabs && !off;
            if (Recipe.CookBook.Count > 200) Patch(typeof(DiscoverPatch));
            if (!_open && !_button) return;
            try
            {
                foreach (Type t in new Type[] { typeof(OpenPatch), typeof(InputPatch), typeof(OldButtonsPatch), typeof(TypingPatch), typeof(DrawPatch), typeof(HudPatch) })
                    Harmony.CreateClassProcessor(t).Patch();
                Log.Info("Crafting menu: " + (_open ? "on" : "behind a button") + ", " + Recipe.CookBook.Count + " recipes");
            }
            catch (Exception)
            {
                _broken = true;
                Harmony.UnpatchAll(Harmony.Id);
                throw;
            }
        }

        static readonly Harmony Harmony = new Harmony("cmzloader.crafting");

        static void Patch(Type t) { ModApi.Try(t.Name, delegate { new Harmony("cmzloader.discover").CreateClassProcessor(t).Patch(); }); }

        internal static bool Run(string what, Action action)
        {
            if (!On) return false;
            try { action(); return true; }
            catch (Exception ex)
            {
                _broken = true;
                CraftingSide.Area = Rectangle.Empty;
                Log.Error("The crafting menu failed (" + what + "). The game's own crafting screen is used instead.", ex);
                return false;
            }
        }

        // ---- the button on the game's own screen ----

        /// <summary>In the free strip above the screen, so that it covers nothing of the game or of another mod.</summary>
        static Rectangle ButtonBox(Rectangle background)
        {
            float s = Screen.Adjuster.ScaleFactor.Y;
            return new Rectangle(background.X + (int)(14 * s), background.Y - (int)(40 * s), (int)(190 * s), (int)(32 * s));
        }

        static Point _mouse;

        static void DrawButton(GraphicsDevice device, SpriteBatch batch, Rectangle background)
        {
            Rectangle box = ButtonBox(background);
            int size = Math.Max(8, (int)(15 * Screen.Adjuster.ScaleFactor.Y));
            const string text = "Recipes of all mods";
            CraftingPaint.Frame(device, batch);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
            try
            {
                CraftingPaint.Box(box, box.Height / 4, box.Contains(_mouse) ? CraftingPaint.Ink(70, 73, 82, 1) : CraftingPaint.Ink(24, 25, 28, 0.95f));
                CraftingPaint.Text(text, box.Center.X - CraftingPaint.Width(text, size, false) / 2, box.Center.Y - CraftingPaint.LineHeight(size) / 2, size, false, Color.White);
            }
            finally { batch.End(); }
        }

        // ---- patches ----

        [HarmonyPatch(typeof(CraftingScreen), "OnPushed")]
        static class OpenPatch
        {
            static void Postfix(CraftingScreen __instance)
            {
                if (_button) _open = false;     // starts with the screen that the player chose
                Run("Opening", delegate { CraftingView.Open(__instance); });
            }
        }

        [HarmonyPatch(typeof(CraftingScreen), "OnPlayerInput")]
        static class InputPatch
        {
            static readonly FieldInfo Now = AccessTools.Field(typeof(KeyboardInput), "_currentState"), Before = AccessTools.Field(typeof(KeyboardInput), "_lastState");

            static bool Prefix(InputManager __0, Rectangle[] ____inventoryItemLocations, InventoryItem ____holdingItem, InGameHUD ____hud,
                ref Rectangle ____backgroundRectangle, ref bool __result, out object[] __state)
            {
                __state = null;
                _mouse = __0.Mouse.Position;
                if (!On)
                {
                    if (_broken || !_button || ____holdingItem != null || !__0.Mouse.LeftButtonPressed || !ButtonBox(____backgroundRectangle).Contains(_mouse)) return true;
                    Swap();
                    __result = false;
                    return false;
                }
                Rectangle background = ____backgroundRectangle;
                bool ok = Run("Input", delegate
                {
                    CraftingView.Input(__0, ____inventoryItemLocations, ____holdingItem != null, ____hud.PlayerInventory, ref background);
                });
                if (!ok) return true;
                if (!On) { __result = false; return false; }        // this click went back to the game's own screen
                ____backgroundRectangle = background;
                if (!CraftingView.HideKeys()) return true;
                KeyboardInput keys = __0.Keyboard;
                __state = new object[] { Now.GetValue(keys), Before.GetValue(keys) };
                Now.SetValue(keys, new KeyboardState());
                Before.SetValue(keys, new KeyboardState());
                return true;
            }

            static void Finalizer(InputManager __0, object[] __state)
            {
                if (__state == null) return;
                Now.SetValue(__0.Keyboard, __state[0]);
                Before.SetValue(__0.Keyboard, __state[1]);
            }
        }

        /// <summary>The old category and recipe buttons are not shown, so they must not react to the mouse.</summary>
        [HarmonyPatch(typeof(Tier1Item), "CheckInput")]
        static class OldButtonsPatch
        {
            static bool Prefix(ref bool __result)
            {
                if (!On) return true;
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(UIControlScreen), "ProcessChar")]
        static class TypingPatch
        {
            static bool Prefix(UIControlScreen __instance, char __1, ref bool __result)
            {
                if (!On || !CraftingView.Typing || !(__instance is CraftingScreen)) return true;
                Run("Typing", delegate { CraftingView.Type(__1); });
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(CraftingScreen), "Draw")]
        static class DrawPatch
        {
            // The game's Draw also calls Screen.Draw, which has nothing to do here: this screen has no controls of its own.
            static bool Prefix(GraphicsDevice __0, SpriteBatch __1, GameTime __2, InGameHUD ____hud, Rectangle[] ____inventoryItemLocations,
                InventoryItem ____holdingItem, bool ____hitTestTrue, OneShotTimer ____popUpTimer)
            {
                if (!On) return true;
                if (Run("Drawing", delegate
                {
                    CraftingView.Draw(__0, __1, __2, ____hud, ____inventoryItemLocations, ____holdingItem, ____hitTestTrue && ____popUpTimer.Expired);
                })) return false;
                // Closes a batch that was left open, so that the game can draw its own screen.
                try { __1.End(); } catch (InvalidOperationException) { }
                return true;
            }

            [HarmonyPriority(Priority.First)]
            static void Postfix(GraphicsDevice __0, SpriteBatch __1, Rectangle ____backgroundRectangle)
            {
                if (On || _broken || !_button) return;
                try { DrawButton(__0, __1, ____backgroundRectangle); }
                catch (Exception ex)
                {
                    _broken = true;
                    Log.Error("The button to the crafting menu could not be drawn", ex);
                }
            }
        }

        /// <summary>The bars and hotbar behind the crafting menu would stick out around it.</summary>
        [HarmonyPatch(typeof(InGameHUD), "OnDraw")]
        static class HudPatch
        {
            [HarmonyPriority(Priority.First)]
            static void Prefix(ref bool ____hideUI, out bool __state)
            {
                __state = ____hideUI;
                if (Showing) ____hideUI = true;
            }

            // A finalizer runs after every mod's postfix, so they see the HUD as hidden too.
            static void Finalizer(ref bool ____hideUI, bool __state) { ____hideUI = __state; }
        }

        /// <summary>
        /// Every time an item is used up, the game works out again which recipes the player has "discovered", and never uses the
        /// answer. The time for it grows with the square of the number of recipes, so with many mods it would make the game stutter.
        /// </summary>
        [HarmonyPatch(typeof(PlayerInventory), "DiscoverRecipies")]
        static class DiscoverPatch
        {
            static bool Prefix(PlayerInventory __instance)
            {
                if (__instance.DiscoveredRecipies.Count != Recipe.CookBook.Count)
                {
                    __instance.DiscoveredRecipies.Clear();
                    __instance.DiscoveredRecipies.AddRange(Recipe.CookBook);
                }
                return false;
            }
        }
    }
}

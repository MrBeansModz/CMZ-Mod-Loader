using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicHUD
{
    public class ClassicHudMod : Mod
    {
        public override void OnWorldExit() { Hud.Forget(); }
    }

    /// <summary>Reads the game and draws the HUD. If anything fails, the game's own HUD comes back.</summary>
    static class Hud
    {
        const double NameSeconds = 2.5, FadeSeconds = 0.5, HurtSeconds = 0.6;

        static readonly HudView View = new HudView();
        static readonly HudState State = new HudState();
        static readonly StringBuilder Text = new StringBuilder();
        static readonly FieldInfo CurrentRow = AccessTools.Field(typeof(InventoryTrayManager), "_currentTrayIndex");

        static bool _off;
        static InventoryItem _item;
        static string _name = "";
        static double _nameSince, _lastDraw = -10;
        static float _health = 1;
        static int _hiddenRow = -1, _hiddenCount;

        public static void Forget()
        {
            _item = null;
            _hiddenRow = -1;
            _lastDraw = -10;
            _name = "";
            State.RowNews = false;
            State.Hurt = 0;
            PlayerHud.Replaced = false;
            PlayerHud.Armor = PlayerHud.ShieldSize = PlayerHud.ShieldLeft = 0;
        }

        /// <summary>Called from inside the game's own drawing, with its batch open. True: the game skips its bars and hotbars.</summary>
        public static bool Draw(InGameHUD hud, SpriteBatch batch, GameTime time)
        {
            PlayerHud.Replaced = false;
            if (_off) return false;
            try
            {
                Show(hud, batch, time);
                return PlayerHud.Replaced = true;
            }
            catch (Exception ex)
            {
                _off = true;
                Log.Error("[ClassicHUD] Drawing failed. The game's own HUD is used instead.", ex);
                return false;
            }
        }

        static void Show(InGameHUD hud, SpriteBatch batch, GameTime time)
        {
            double now = time.TotalGameTime.TotalSeconds;
            bool resumed = now - _lastDraw > 0.5 || now < _lastDraw;
            PlayerInventory inventory = hud.PlayerInventory;
            InventoryTrayManager trays = inventory.TrayManager;
            HudState s = State;

            s.Time = now;
            s.Health = hud.PlayerHealth;
            s.Hurt = resumed ? 0 : hud.PlayerHealth < _health - 0.001f ? 1 : Math.Max(0, s.Hurt - (float)((now - _lastDraw) / HurtSeconds));
            _health = hud.PlayerHealth;
            s.Stamina = hud.PlayerStamina;
            s.ShowStamina = !CastleMinerZGame.Instance.IsEnduranceMode;
            s.Tired = !hud.StaminaBlockTimer.Expired;
            s.Underwater = hud.LocalPlayer.Underwater;
            s.Oxygen = hud.PlayerOxygen;
            s.Armor = PlayerHud.Armor;
            s.ShieldSize = PlayerHud.ShieldSize;
            s.ShieldLeft = PlayerHud.ShieldLeft;
            s.Selected = inventory.SelectedInventoryIndex;
            s.Row = (int)CurrentRow.GetValue(trays);
            WatchHiddenRow(trays, 1 - s.Row, resumed);
            _lastDraw = now;

            Rectangle screen = Screen.Adjuster.ScreenRect;
            View.Begin(batch, screen.Width, screen.Height);
            View.Hotbar(s);
            for (int i = 0; i < HudView.Slots; i++)
            {
                InventoryItem item = trays.GetTrayItem(s.Row, i);
                if (item == null) continue;
                View.Light(i);
                item.Draw2D(batch, View.Picture(i), Color.White, false);
                if (item.ItemClass.ItemSelfDamagePerUse > 0) View.Wear(i, item.ItemHealthLevel);
                View.Count(i, item.StackCount);
            }
            View.Selection(s.Selected);
            View.Vitals(s);
            ShowName(inventory.ActiveInventoryItem, now);
        }

        /// <summary>
        /// The name fades out a moment after the item is taken in hand. Anything more than a name, such as
        /// ammo or a distance, stays.
        /// </summary>
        static void ShowName(InventoryItem item, double now)
        {
            if (item != _item) { _item = item; _nameSince = now; }
            if (item == null) return;
            Text.Length = 0;
            item.GetDisplayText(Text);
            if (!Same(Text, _name)) _name = Text.ToString();
            float alpha = _name == item.Name ? MathHelper.Clamp((float)((_nameSince + NameSeconds + FadeSeconds - now) / FadeSeconds), 0, 1) : 1;
            if (alpha > 0 && _name.Length > 0) View.Name(_name, alpha);
        }

        static bool Same(StringBuilder a, string b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < b.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>Marks the other row when something lands in it, because pickups can go there unseen.</summary>
        static void WatchHiddenRow(InventoryTrayManager trays, int row, bool resumed)
        {
            int count = 0;
            for (int i = 0; i < HudView.Slots; i++)
            {
                InventoryItem item = trays.GetTrayItem(row, i);
                if (item != null) count += item.StackCount;
            }
            if (row != _hiddenRow) State.RowNews = false;
            else if (count > _hiddenCount && !resumed) State.RowNews = true;
            _hiddenRow = row;
            _hiddenCount = count;
        }
    }

    /// <summary>
    /// The game draws its whole HUD in one method. This puts a call to Hud.Draw in front of the part with the
    /// hotbars, bars, bubbles and item name, and jumps over that part when the call returns true.
    /// </summary>
    [HarmonyPatch(typeof(InGameHUD), "OnDraw")]
    static class HudPatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            FieldInfo grid = AccessTools.Field(typeof(InGameHUD), "_gridSprite");
            int start = code.FindIndex(delegate(CodeInstruction c) { return c.opcode == OpCodes.Ldfld && Equals(c.operand, grid); }) - 2;
            int name = code.FindIndex(delegate(CodeInstruction c)
            {
                MethodInfo m = c.operand as MethodInfo;
                return m != null && m.Name == "GetDisplayText";
            });
            // The part ends where the game goes on when there is no item in hand to name.
            int jump = name < 0 ? -1 : code.FindLastIndex(name, delegate(CodeInstruction c) { return c.opcode == OpCodes.Brfalse || c.opcode == OpCodes.Brfalse_S; });
            if (start < 0 || jump < start || (code[start].opcode != OpCodes.Ldloca_S && code[start].opcode != OpCodes.Ldloca))
            {
                Log.Error("[ClassicHUD] This version of the game draws its HUD in another way, so it stays as it is.", null);
                return code;
            }
            CodeInstruction first = new CodeInstruction(OpCodes.Ldarg_0);
            first.labels.AddRange(code[start].labels);
            code[start].labels.Clear();
            code.InsertRange(start, new CodeInstruction[]
            {
                first,
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Ldarg_3),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Hud), "Draw")),
                new CodeInstruction(OpCodes.Brtrue, code[jump].operand),
            });
            return code;
        }
    }
}

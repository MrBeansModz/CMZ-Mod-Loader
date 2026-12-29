using CMZLoader;

namespace SlateUI
{
    /// <summary>
    /// The crafting menu itself is in the loader, so that mods can rely on it (CraftingMenu.cs, CraftingView.cs). This mod puts it
    /// in place of the game's own crafting screen, even when no mod adds recipes. While it is off, the game's own screen is shown.
    /// </summary>
    public class SlateUIMod : Mod
    {
        public override void Load() { CraftingMenu.Use(); }
    }
}

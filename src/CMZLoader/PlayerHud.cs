namespace CMZLoader
{
    /// <summary>
    /// Lets mods show things on another mod's HUD. Set the numbers in a postfix of InGameHUD.OnDraw,
    /// and draw them yourself only while Replaced is false.
    /// </summary>
    public static class PlayerHud
    {
        /// <summary>True while a mod draws the hotbar, health and stamina in place of the game.</summary>
        public static bool Replaced;

        /// <summary>The share of damage that armor takes away, from 0 to 1.</summary>
        public static float Armor;

        /// <summary>Extra health on top of the player's own, as shares of full health: the most there can be, and what is left.</summary>
        public static float ShieldSize, ShieldLeft;
    }
}

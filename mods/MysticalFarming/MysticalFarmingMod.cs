using CMZLoader;
using DNA.CastleMinerZ;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public class MysticalFarmingMod : Mod
    {
        public static MysticalFarmingMod Instance;

        public override void Load()
        {
            Instance = this;
            // First everything that is painted, then all items, and the recipes last: they need the items of the other parts.
            PaintParts();
            Art.Build(Game.GraphicsDevice);
            RegisterItems(Game);
            AddRecipes();
        }

        /// <summary>Tells Art about the pictures of the parts. Like the two below it is apart from Load for the tests.</summary>
        internal static void PaintParts()
        {
            Armor.PaintIcons();
            Machines.Prepare();
            SoulGear.Prepare();
            Altar.Paint();
            Guns.PaintIcons();
            Bows.PaintIcons();
            Spears.Paint();
            Extras.Paint();
            Insanium.Paint();
            Elements.Paint();
            HandTools.Paint();
            Enchanter.Paint();
            Blocks.Paint();
        }

        internal static void RegisterItems(CastleMinerZGame game)
        {
            Souls.Register(game);
            Insanium.Register(game);        // these four before the crops, whose texts name what they make
            Elements.Register(game);
            HandTools.Register(game);
            FarmItems.Register(game);
            Accelerators.Register(game);
            Tools.Register(game);
            Armor.Register(game);
            Augments.Register(game);
            Awakened.Register(game);
            Machines.Register(game);
            SoulGear.Register(game);
            Altar.Register(game);
            Crystals.Register(game);
            Guns.Register(game);
            Bows.Register(game);
            Spears.Register(game);
            Extras.Register(game);
            Enchanter.Register(game);
            Blocks.Register(game);
        }

        /// <summary>All recipes of the mod. The tests use this too.</summary>
        internal static void AddRecipes()
        {
            FarmRecipes.Register();
            Armor.AddRecipes();
            Augments.AddRecipes();
            Machines.RegisterRecipes();
            SoulGear.RegisterRecipes();
            Altar.Recipes();
            Crystals.Recipes();
            Guns.AddRecipes();
            Bows.AddRecipes();
            Spears.AddRecipes();
            Extras.AddRecipes();
            Elements.AddRecipes();
            HandTools.AddRecipes();
            Enchanter.AddRecipes();
            Blocks.AddRecipes();
            Comfort.AddRecipes();
            Awakened.Recipes();
            Insanium.Recipes();
            FarmRecipes.FillTabs();     // stays the last
        }

        public override void Update(GameTime time) { Farm.Guard("Shimmer", delegate { Shimmer.Update(time); }); }

        public override void OnWorldEnter()
        {
            ShowMessage(CropField.Active
                ? "Mystical Farming: mine ore or defeat zombies to find Inferium Essence."
                : "Mystical Farming is off here. It needs a saved single-player world.");
        }
    }
}

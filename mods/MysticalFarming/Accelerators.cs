using DNA.CastleMinerZ;
using DNA.CastleMinerZ.UI;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Items that are buried under soil and make the crop above grow faster.</summary>
    public static class Accelerators
    {
        public static void Register(CastleMinerZGame game)
        {
            Model model = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            for (int i = 0; i < Farm.AllTiers; i++)
            {
                int tier = i;
                FarmItems.Add(model, Farm.FirstAcceleratorId + tier, Farm.TierNames[tier] + " Growth Accelerator",
                    "Left click soil to bury, up to " + Farm.MaxAccelerators + ". Its crop grows " + (Farm.AcceleratorSpeed[tier] * 100).ToString("0")
                        + "% faster.",
                    Farm.TierColors[tier], Art.Accelerators[tier], delegate(InGameHUD hud) { return Gameplay.UseAccelerator(hud, tier); });
            }
        }
    }
}

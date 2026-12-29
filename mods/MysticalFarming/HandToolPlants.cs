using System;
using Microsoft.Xna.Framework;

namespace MysticalFarming
{
    public sealed partial class Plants
    {
        /// <summary>A small fish that stands on its tail, with its nose up.</summary>
        void FishFruit(Vector3 at, float r, Vector3 c)
        {
            Matrix flat = Matrix.CreateScale(1, 1, 0.55f) * Matrix.CreateRotationY(0.5f), turn = Matrix.CreateRotationY(0.5f);
            int sides = _far ? 5 : 10;
            Spin(at, flat, r, c, CrystalSkin, sides, false, 0.8f, 0, 0.35f, 0.16f, 0.45f, 0.48f, 0.95f, 0.66f, 1.45f, 0.60f, 1.95f, 0.36f, 2.40f, 0.10f, 2.65f, 0, 2.68f);
            for (int s = -1; s <= 1; s += 2)
                Brick(at, r, Matrix.CreateRotationZ(s * 0.65f) * Matrix.CreateTranslation(0, 0.42f, 0) * turn, new Vector3(-0.14f, -0.62f, -0.05f), new Vector3(0.14f, 0, 0.05f), c * 0.8f, CrystalSkin, 0.6f);
            if (_far) return;
            Brick(at, r, Matrix.CreateRotationZ(0.25f) * Matrix.CreateTranslation(-0.62f, 1.45f, 0) * turn, new Vector3(-0.20f, -0.45f, -0.05f), new Vector3(0.12f, 0.40f, 0.05f), c * 0.75f, CrystalSkin, 0.6f);
            for (int s = -1; s <= 1; s += 2)
            {
                Brick(at, r, turn, new Vector3(0.10f, 2.02f, s * 0.29f - 0.05f), new Vector3(0.28f, 2.20f, s * 0.29f + 0.05f), new Vector3(1.0f, 0.9f, 0.5f), StoneSkin, 0.9f);
                Brick(at, r, turn, new Vector3(0.15f, 2.07f, s * 0.34f - 0.03f), new Vector3(0.23f, 2.15f, s * 0.34f + 0.03f), new Vector3(0.05f, 0.05f, 0.08f), StoneSkin, 0.9f);
            }
        }
    }
}

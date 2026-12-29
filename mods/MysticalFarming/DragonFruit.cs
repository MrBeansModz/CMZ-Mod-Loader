using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    public sealed partial class Plants
    {
        /// <summary>The Dragon crop grows scaly eggs. When it is ripe, a head has hatched from the big one.</summary>
        void Dragon(Vector3 at, float r, int stage, bool middle)
        {
            bool head = middle && stage == Farm.Stages - 1;
            Mesh mesh = head ? _far ? DragonShapes.HeadFar : DragonShapes.Head : _far ? DragonShapes.EggFar : DragonShapes.Egg;
            float ripe = stage <= 4 ? 0.15f : stage == 5 ? 0.45f : stage == 6 ? 0.85f : 1;
            float size = head ? r * 0.98f : r;
                        foreach (VertexPositionColorTexture v in mesh.Corners)
            {
                Vector3 c = v.Color.ToVector3();
                float light = (c.X + c.Y + c.Z) / 3;
                // Eggs get their color from the tip down.
                if (ripe < 1) c = Vector3.Lerp(new Vector3(0.62f, 0.95f, 0.40f) * (0.25f + 1.1f * light), c, MathHelper.Clamp(ripe * 2.4f - 1.2f + v.Position.Y * 0.6f, 0, 1));
                // Eyes and everything else without a place on the skin stay smooth.
                Vector2 skin = head && Math.Abs(v.TextureCoordinate.X - 0.5f) + Math.Abs(v.TextureCoordinate.Y - 0.5f) > 0.001f ? StoneSkin : CrystalSkin;
                // The skin is a light gray, which takes some of the light away.
                _v.Add(Corner(at + v.Position * size, Vector3.Clamp(c * 1.30f, Vector3.Zero, Vector3.One), skin, v.TextureCoordinate.X, v.TextureCoordinate.Y));
            }
        }
    }
}

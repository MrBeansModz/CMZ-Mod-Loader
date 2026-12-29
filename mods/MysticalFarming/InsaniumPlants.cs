using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    public sealed partial class Plants
    {
        /// <summary>The fruits of the star crops are the models of what they make.</summary>
        void InsaniumFruit(CropDef crop, Vector3 at, float r, Vector3 c)
        {
            bool star = crop.Crux == Insanium.InfernalCruxId;
            Vector3 ripe = crop.Color.ToVector3();
            InsaniumPart(star ? _far ? InsaniumModels.StarTintFar : InsaniumModels.StarTint : _far ? InsaniumModels.ScaleTintFar : InsaniumModels.ScaleTint, at, r, c * (star ? 1.25f : 1.7f));
            if (!_far) InsaniumPart(star ? InsaniumModels.StarPlain : InsaniumModels.ScalePlain, at, r, new Vector3(1.25f) * Vector3.Lerp(new Vector3(0.6f, 0.9f, 0.4f), Vector3.One, 1 - Math.Min(1, Vector3.Distance(c, ripe) * 2)));
        }

        /// <summary>The models are for the hand: 0.17 blocks tall. A fruit is a little more than two of its sizes.</summary>
        void InsaniumPart(Mesh mesh, Vector3 at, float r, Vector3 c)
        {
            foreach (VertexPositionColorTexture v in mesh.Corners)
                _v.Add(Corner(at + v.Position * (r * 2.5f / 0.17f), Vector3.Clamp(v.Color.ToVector3() * c, Vector3.Zero, Vector3.One), CrystalSkin, 0.5f, 0.5f));
        }

        /// <summary>What shows above a buried crux: crystals along the edge of the soil, where the plant does not hide them.</summary>
        public static VertexPositionColorTexture[] CruxCrystals(Color color, bool far)
        {
            Plants p = new Plants();
            p._far = far;
            Vector3 c = color.ToVector3() * 1.15f + new Vector3(0.06f);
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < (far ? 1 : 3); k++)
                {
                    float turn = MathHelper.PiOver4 + i * MathHelper.PiOver2 + (k == 0 ? 0 : k == 1 ? 0.24f : -0.21f), way = k == 0 ? 0.56f : 0.50f;
                    Vector3 foot = new Vector3((float)Math.Cos(turn) * way, 0.01f, (float)Math.Sin(turn) * way);
                    // They lean outwards.
                    Matrix tilt = Matrix.CreateRotationZ(-0.35f - 0.12f * k) * Matrix.CreateRotationY(-turn);
                    p.Spin(foot, tilt, k == 0 ? 0.105f : 0.066f, c * (k == 0 ? 1 : 0.8f), CrystalSkin, far ? 3 : 5, true, 0.9f, 0.40f, 0, 0.46f, 1.0f, 0, 1.9f);
                }
            return p._v.ToArray();
        }
    }
}

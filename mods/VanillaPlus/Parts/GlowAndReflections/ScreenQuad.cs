using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GlowAndReflections
{
    /// <summary>Sets the alpha of the whole picture without touching its colors.</summary>
    class ScreenQuad : IDisposable
    {
        public static readonly BlendState AlphaOnly = MakeAlphaOnly();

        readonly BasicEffect _effect;
        readonly VertexPositionColor[] _v = new VertexPositionColor[4];

        static BlendState MakeAlphaOnly()
        {
            BlendState b = new BlendState();
            b.ColorWriteChannels = ColorWriteChannels.Alpha;
            b.ColorSourceBlend = b.AlphaSourceBlend = Blend.One;
            b.ColorDestinationBlend = b.AlphaDestinationBlend = Blend.Zero;
            return b;
        }

        public ScreenQuad(GraphicsDevice device)
        {
            _effect = new BasicEffect(device);
            _effect.VertexColorEnabled = true;
            // At the very back, where only the depth test decides.
            _v[0].Position = new Vector3(-1, 1, 1);
            _v[1].Position = new Vector3(1, 1, 1);
            _v[2].Position = new Vector3(-1, -1, 1);
            _v[3].Position = new Vector3(1, -1, 1);
        }

        public void SetAlpha(GraphicsDevice device, float alpha, DepthStencilState depth)
        {
            for (int i = 0; i < 4; i++) _v[i].Color = new Color(1f, 1f, 1f, alpha);
            device.BlendState = AlphaOnly;
            device.DepthStencilState = depth;
            device.RasterizerState = RasterizerState.CullNone;
            _effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _v, 0, 2);
        }

        public void Dispose() { _effect.Dispose(); }
    }
}

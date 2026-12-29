using System;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BiomeSkies
{
    /// <summary>
    /// Draws the sky. The slow part, air and clouds, is painted into a picture of the whole dome, a strip per frame.
    /// Two finished pictures are shown while the third is painted, and one fades into the next.
    /// </summary>
    class SkyPainter : IDisposable
    {
        const int Strips = 64;          // frames for one picture
        const int HurryStrips = 2;      // per frame, when the sky has to change soon

        class Picture
        {
            public RenderTarget2D Target;
            public SkyLight Light;
        }

        readonly GraphicsDevice _device;
        readonly Effect _effect;
        readonly Texture3D _noise;
        readonly VertexPositionTexture[] _quad = new VertexPositionTexture[4];
        readonly Vector4[] _corners = new Vector4[4];
        readonly int _size;
        readonly RenderTarget2D _backdrop;
        Picture _old, _new, _next;
        int _strip;
        bool _ready, _single, _hurry;

        public SkyPainter(GraphicsDevice device, byte[] shader, Color[] noise, int size)
        {
            _device = device;
            _size = size;
            _effect = new Effect(device, shader);
            _noise = new Texture3D(device, CloudNoise.Size, CloudNoise.Size, CloudNoise.Size, true, SurfaceFormat.Color);
            for (int level = 0, n = CloudNoise.Size; level < _noise.LevelCount; level++)
            {
                _noise.SetData(level, 0, 0, n, n, 0, n, noise, 0, noise.Length);
                if (n == 1) break;
                noise = CloudNoise.Half(noise, n);
                n /= 2;
            }
            _old = Make(); _new = Make(); _next = Make();
            _backdrop = MakeTarget();
        }

        Picture Make()
        {
            Picture p = new Picture();
            p.Target = MakeTarget();
            return p;
        }

        RenderTarget2D MakeTarget()
        {
            // 16 bits per color keep the full range from starlight to sunlight. Cards without it get the nearest they have.
            return new RenderTarget2D(_device, _size, _size, false, SurfaceFormat.Rgba64, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }

        public static byte[] Unpack(string packed)
        {
            using (DeflateStream from = new DeflateStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress))
            using (MemoryStream to = new MemoryStream())
            {
                from.CopyTo(to);
                return to.ToArray();
            }
        }

        public bool Ready { get { return _ready; } }

        bool Lost { get { return _old.Target.IsContentLost || _new.Target.IsContentLost || _next.Target.IsContentLost; } }

        /// <summary>
        /// Paints the next strip of the coming picture. After a jump to another place it starts a new picture and paints it
        /// faster. Never the whole picture in one frame: that could keep the graphics card busy for so long that Windows
        /// resets it. Leaves another render target set, so the caller has to set its own again.
        /// </summary>
        public void Paint(SkyLight now, bool jump)
        {
            if (Lost)
            {
                // Windows threw the pictures away, for example when the window changed. A lost picture counts as lost until it
                // is painted again, so start over with new ones.
                _old.Target.Dispose(); _new.Target.Dispose(); _next.Target.Dispose();
                _old = Make(); _new = Make(); _next = Make();
                _ready = _single = false;
                jump = true;
            }
            if (jump) { _strip = 0; _hurry = true; }
            if (_strip == 0) _next.Light = now.Copy();
            int count = Math.Min(_hurry || !_ready ? HurryStrips : 1, Strips - _strip);
            PaintStrips(_next, _next.Light, _strip, count);
            _strip += count;
            if (_strip < Strips) return;
            Turn();
            _hurry = false;
            if (!_ready) _single = _ready = true;      // there is no older picture to blend from yet
        }

        void Turn()
        {
            Picture p = _old;
            _old = _new; _new = _next; _next = p;
            _strip = 0;
            _single = false;
        }

        void PaintStrips(Picture picture, SkyLight light, int first, int count)
        {
            picture.Light = light;
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            SetLight(light);
            Set("SunPower", light.AirSun);
            Set("Cloud", new Vector4(light.Place.Cover * (1 - light.Hell), light.Place.Base, light.Place.Top, light.Place.Thick));
            Set("Cloud2", new Vector4(light.Place.Ragged, light.Place.Streaks * (1 - light.Hell), light.Place.Tower, light.Place.Storm));
            Set("Wind", light.Wind);
            Set("Extra", new Vector4(light.Place.NorthernLights * light.Night * (1 - light.Hell), light.Place.Halo, light.Hell, light.Seconds));
            Set("AmbientHigh", light.AmbientHigh);
            Set("AmbientLow", light.AmbientLow);
            Set("NightGlow", light.NightGlow);
            Set("CloudTint", light.Place.CloudTint);
            Set("AirColor", light.AirColor);
            Set("HazeColor", light.HazeColor);
            Set("LightDir", light.Light);
            Set("MoonPower", light.MoonPower);
            _effect.Parameters["NoiseTexture"].SetValue(_noise);
            // The backdrop is used up in the same frame, so one is enough for all pictures.
            _device.SetRenderTarget(_backdrop);
            PaintStrips("Backdrop", first, count);
            _device.SetRenderTarget(picture.Target);
            _effect.Parameters["SkyATexture"].SetValue(_backdrop);
            PaintStrips("Paint", first, count);
            _device.Textures[1] = null;     // it becomes a render target again
        }

        void PaintStrips(string technique, int first, int count)
        {
            _effect.CurrentTechnique = _effect.Techniques[technique];
            for (int i = first; i < first + count; i++) Draw(i / (float)Strips, (i + 1) / (float)Strips);
        }

        /// <summary>Fills the screen with the sky as seen through this camera, or through a mirror.</summary>
        public void Show(SkyLight now, Matrix view, Matrix projection, float light, bool flash)
        {
            view.Translation = Vector3.Zero;
            Matrix back = Matrix.Invert(view * projection);
            for (int i = 0; i < 4; i++)
            {
                Vector4 far = Vector4.Transform(new Vector4((i & 1) * 2 - 1, 1 - (i >> 1) * 2, 1, 1), back);
                _corners[i] = far / far.W;
            }
            Picture from = _single ? _new : _old;
            Set("Corners", _corners);
            SetLight(now);
            Set("Fade", new Vector4(_strip / (float)Strips, now.Stars * (1 - now.Hell), flash ? 1 : 0, light));
            Vector4 a = Shift(now, from.Light), b = Shift(now, _new.Light);
            a.W = 1 - now.Hell;
            b.W = now.MoonShown * (1 - now.Hell);
            Set("ShiftA", a);
            Set("ShiftB", b);
            Set("Grade", now.Grade);
            _effect.Parameters["Exposure"].SetValue(now.Exposure);
            // One turn of the stars takes one day.
            Matrix turn = Matrix.CreateRotationY(now.Hour / 24f * MathHelper.TwoPi) * Matrix.CreateRotationX(0.9f);
            Set("StarX", turn.Right);
            Set("StarY", turn.Up);
            Set("StarZ", turn.Backward);
            _effect.Parameters["NoiseTexture"].SetValue(_noise);
            _effect.Parameters["SkyATexture"].SetValue(from.Target);
            _effect.Parameters["SkyBTexture"].SetValue(_new.Target);
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _effect.CurrentTechnique = _effect.Techniques["Show"];
            Draw(0, 1);
            // They become render targets again, and the noise must not stay behind under someone else's settings.
            for (int i = 0; i < 3; i++) _device.Textures[i] = null;
            _device.SamplerStates[0] = SamplerState.LinearWrap;
            _device.SamplerStates[1] = SamplerState.LinearWrap;
            _device.SamplerStates[2] = SamplerState.LinearWrap;
        }

        static Vector4 Shift(SkyLight now, SkyLight then)
        {
            float height = (then.Place.Base * 2 + then.Place.Top) / 3;
            return new Vector4((now.Wind.X - then.Wind.X) / height, (now.Wind.Y - then.Wind.Y) / height, 0, 0);
        }

        void SetLight(SkyLight light)
        {
            Set("SunDir", light.Sun);
            Set("MoonDir", light.Moon);
            Set("SunPower", light.SunPower);
            Set("LightColor", light.LightColor);
        }

        void Draw(float from, float to)
        {
            for (int i = 0; i < 4; i++)
            {
                float x = i & 1, y = (i >> 1) == 0 ? from : to;
                _quad[i] = new VertexPositionTexture(new Vector3(x * 2 - 1, 1 - y * 2, 0), new Vector2(x, y));
            }
            _effect.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _quad, 0, 2);
        }

        void Set(string name, Vector3 v) { _effect.Parameters[name].SetValue(v); }
        void Set(string name, Vector4 v) { _effect.Parameters[name].SetValue(v); }
        void Set(string name, Vector4[] v) { _effect.Parameters[name].SetValue(v); }

        public void Dispose()
        {
            _old.Target.Dispose(); _new.Target.Dispose(); _next.Target.Dispose();
            _backdrop.Dispose();
            _noise.Dispose();
            _effect.Dispose();
        }
    }
}

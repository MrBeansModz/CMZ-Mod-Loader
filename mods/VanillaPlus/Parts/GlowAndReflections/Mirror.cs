using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GlowAndReflections
{
    /// <summary>How a block's polished sides reflect.</summary>
    class Shine
    {
        public readonly float Below, Edge;      // seen straight on, and at a flat angle
        public readonly Vector3 Tint;

        Shine(float below, float edge, float r, float g, float b)
        {
            Below = below;
            Edge = edge;
            Tint = new Vector3(r, g, b);
        }

        static readonly Dictionary<BlockTypeEnum, Shine> All = new Dictionary<BlockTypeEnum, Shine>
        {
            { BlockTypeEnum.Ice, new Shine(0.22f, 0.8f, 0.9f, 0.97f, 1f) },
            { BlockTypeEnum.CopperWall, new Shine(0.32f, 0.7f, 1f, 0.78f, 0.62f) },
            { BlockTypeEnum.DiamondWall, new Shine(0.36f, 0.75f, 0.85f, 0.97f, 1f) },
            { BlockTypeEnum.GlassBasic, new Shine(0.14f, 0.65f, 1f, 1f, 1f) },
            { BlockTypeEnum.GlassIron, new Shine(0.14f, 0.65f, 1f, 1f, 1f) },
            { BlockTypeEnum.GlassStrong, new Shine(0.14f, 0.65f, 1f, 1f, 1f) },
            { BlockTypeEnum.GlassMystery, new Shine(0.14f, 0.65f, 1f, 1f, 1f) }
        };

        public static Shine Of(BlockTypeEnum type)
        {
            Shine s;
            return All.TryGetValue(type, out s) ? s : null;
        }
    }

    /// <summary>
    /// Planar reflections. Every plane needs its own drawing of the world, so the few planes that fill most of the view
    /// get one. The others borrow the picture of a parallel plane close by, which is slightly off but hard to notice.
    /// As an entity, this draws the reflecting sides of blocks over the terrain.
    /// </summary>
    class Mirror : Entity
    {
        /// <summary>One plane and the world as seen in it.</summary>
        class Plate
        {
            public int Face, At;
            public bool Used, Wanted, Filled;
            public float Fade;
            public RenderTarget2D Target;

            public long Key { get { return MirrorFaces.MakeKey(Face, At); } }
        }

        const float Range = 48f;            // blocks
        const float FadeFrom = 34f;
        const float Pull = 0.005f;          // moves the surface this much closer to the eye, against flicker
        const float MinW = 0.1f;            // cuts off what is beside or behind the camera
        const float MinScore = 0.002f;      // about the share of the view below which a plane gets no picture of its own
        const float SwitchGain = 1.4f;      // another plane must be this much better to take over
        const float FadePerSecond = 4f;
        const int Borrow = 4;               // blocks between a plane and the one whose picture it may use
        const float DrawDistance = 0.25f;   // of the game's own scale: 96 blocks
        const int BatchVertices = 6 * 1024;

        readonly Surfaces _surfaces;
        readonly Settings _settings;
        readonly Plate[] _plates;
        readonly Dictionary<long, float> _score = new Dictionary<long, float>();
        readonly HashSet<long> _seenBefore = new HashSet<long>();
        readonly List<long> _best = new List<long>();
        readonly VertexPositionColorTexture[] _v = new VertexPositionColorTexture[BatchVertices];
        readonly Vector4[] _clip = new Vector4[5];
        readonly Color[] _clipColor = new Color[5];
        readonly FilterCallback<Entity> _filter;
        BasicEffect _effect;
        ScreenQuad _quad;
        bool _busy;

        public Mirror(Surfaces surfaces, Settings settings)
        {
            _surfaces = surfaces;
            _settings = settings;
            _plates = new Plate[settings.ReflectingSurfaces];
            for (int i = 0; i < _plates.Length; i++) _plates[i] = new Plate();
            _filter = Reflects;
            DrawPriority = 50;              // right after the terrain
            BlendState = BlendState.NonPremultiplied;
            DepthStencilState = DepthStencilState.DepthRead;
            RasterizerState = RasterizerState.CullNone;
            SamplerState = SamplerState.LinearClamp;
        }

        static Vector3 Normal(int face) { return new Vector3(Surfaces.Dx[face], Surfaces.Dy[face], Surfaces.Dz[face]); }

        /// <summary>How far the eye is in front of the plane. Below 0 it is behind it.</summary>
        static float InFront(Vector3 eye, int face, int at)
        {
            Vector3 normal = Normal(face);
            return Vector3.Dot(normal, eye) - at * (normal.X + normal.Y + normal.Z);
        }

        /// <summary>Draws the mirrored world into a texture for every plane that is chosen.</summary>
        public void Render(GraphicsDevice device, GameTime time, GameScreen screen, CameraView main, BlockTerrain terrain)
        {
            foreach (Plate p in _plates) p.Filled = false;
            PerspectiveCamera camera = main.Camera as PerspectiveCamera;
            RenderTarget2D picture = main.Target;
            if (camera == null || picture == null) return;

            Matrix view = camera.View;
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView.Radians,
                (float)picture.Width / picture.Height, camera.NearPlane, camera.FarPlane);
            Vector3 eye = Matrix.Invert(view).Translation;
            Choose(eye, new BoundingFrustum(view * projection), (float)time.ElapsedGameTime.TotalSeconds);
            foreach (Plate p in _plates)
                if (p.Used && p.Fade > 0) Render(p, device, time, screen, picture, terrain, view, projection);
        }

        void Render(Plate plate, GraphicsDevice device, GameTime time, GameScreen screen, RenderTarget2D picture, BlockTerrain terrain, Matrix view, Matrix projection)
        {
            Prepare(device, plate, picture);
            Vector3 normal = Normal(plate.Face);
            float along = plate.At * (normal.X + normal.Y + normal.Z);
            Matrix mirror = Matrix.CreateReflection(new Plane(normal, -along));
            Matrix mirrorView = mirror * view;
            // Flipping left and right undoes the mirror's effect on which way triangles face,
            // so everything can be drawn with the game's normal settings.
            Matrix flip = Matrix.CreateScale(-1, 1, 1);

            GameTime still = new GameTime(time.TotalGameTime, TimeSpan.Zero);   // drawing twice must not move clouds twice
            Vector3 oldEye = terrain.EyePos;
            float oldDistance = terrain.DrawDistance;
            device.SetRenderTarget(plate.Target);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(terrain.FogColor.ToVector3()), 1f, 0);
            _busy = true;
            try
            {
                terrain.EyePos = Vector3.Transform(oldEye, mirror);
                terrain.DrawDistance = Math.Min(oldDistance, DrawDistance);
                Entity sky = screen._sky;
                if (sky != null && sky.Visible)
                {
                    sky.SetRenderState(device);
                    sky.Draw(device, still, mirrorView, projection * flip);
                }
                screen.mainScene.Draw(device, still, mirrorView, CutBehind(mirrorView, projection, new Plane(normal, 0.02f - along)) * flip, _filter);
            }
            finally
            {
                _busy = false;
                terrain.EyePos = oldEye;
                terrain.DrawDistance = oldDistance;
            }
            _quad.SetAlpha(device, 1f, DepthStencilState.None);
            plate.Filled = true;
        }

        /// <summary>Decides which planes get a picture of their own in this frame.</summary>
        void Choose(Vector3 eye, BoundingFrustum frustum, float seconds)
        {
            _seenBefore.Clear();
            foreach (long key in _score.Keys) _seenBefore.Add(key);
            _score.Clear();
            foreach (Column c in _surfaces.Columns)
            {
                if (!InReach(c, eye)) continue;
                foreach (MirrorFaces faces in c.Mirrors)
                {
                    float front = InFront(eye, faces.Face, faces.At);
                    if (front <= 0.05f || front > Range) continue;
                    float sum = 0;
                    foreach (MirrorCell m in faces.Cells)
                    {
                        Vector3 p = Middle(m, faces.Face);
                        float d = Vector3.DistanceSquared(p, eye);
                        if (d > Range * Range || frustum.Contains(new BoundingSphere(p, 0.7f)) == ContainmentType.Disjoint) continue;
                        sum += front / (d * (float)Math.Sqrt(d) + 1f);      // about how much of the view this side covers
                    }
                    if (sum == 0) continue;
                    float score;
                    _score.TryGetValue(faces.Key, out score);
                    _score[faces.Key] = score + sum;
                }
            }

            _best.Clear();
            foreach (Plate p in _plates)
            {
                float score;
                if (p.Used && !_score.TryGetValue(p.Key, out score)) p.Used = false;    // out of view, so nobody sees it go
            }
            for (int i = 0; i < _plates.Length; i++)
            {
                long best = 0;
                float bestScore = MinScore;
                foreach (KeyValuePair<long, float> kv in _score)
                {
                    float score = Find(kv.Key) == null ? kv.Value : kv.Value * SwitchGain;
                    if (score > bestScore && !_best.Contains(kv.Key)) { best = kv.Key; bestScore = score; }
                }
                if (bestScore == MinScore) break;
                _best.Add(best);
            }

            float step = FadePerSecond * seconds;
            foreach (Plate p in _plates)
            {
                if (!p.Used) continue;
                p.Wanted = _best.Contains(p.Key);
                p.Fade = MathHelper.Clamp(p.Fade + (p.Wanted ? step : -step), 0f, 1f);
                if (!p.Wanted && p.Fade == 0) p.Used = false;
            }
            foreach (long key in _best)
            {
                if (Find(key) != null) continue;
                foreach (Plate p in _plates)
                {
                    if (p.Used) continue;
                    p.Used = p.Wanted = true;
                    p.Face = (int)(key >> 32);
                    p.At = (int)key;
                    // What just came into view is there at once. What was already in view fades in.
                    p.Fade = _seenBefore.Contains(key) ? Math.Min(step, 1f) : 1f;
                    break;
                }
            }
        }

        Plate Find(long key)
        {
            foreach (Plate p in _plates) if (p.Used && p.Key == key) return p;
            return null;
        }

        /// <summary>The picture of a parallel plane close by: the one that is faded in the most, and of equal ones the closest.</summary>
        Plate FindNear(int face, int at)
        {
            Plate best = null;
            foreach (Plate p in _plates)
            {
                int distance = Math.Abs(p.At - at);
                if (!p.Filled || p.Face != face || distance == 0 || distance > Borrow) continue;
                if (best == null || p.Fade > best.Fade || (p.Fade == best.Fade && distance < Math.Abs(best.At - at))) best = p;
            }
            return best;
        }

        static bool InReach(Column c, Vector3 eye)
        {
            return c.Mirrors != null && Vector2.Distance(c.Middle, new Vector2(eye.X, eye.Z)) <= Range + Surfaces.Size;
        }

        static Vector3 Middle(MirrorCell m, int face) { return new Vector3(m.X + 0.5f, m.Y + 0.5f, m.Z + 0.5f) + Normal(face) * 0.5f; }

        /// <summary>
        /// Tilts the near plane of the projection onto the mirror, so that nothing behind it is drawn.
        /// See Eric Lengyel, "Oblique View Frustum Depth Projection and Clipping".
        /// </summary>
        static Matrix CutBehind(Matrix view, Matrix projection, Plane mirror)
        {
            Plane plane = Plane.Transform(mirror, view);
            Vector4 c = new Vector4(plane.Normal, plane.D);
            Vector4 corner = Vector4.Transform(new Vector4(Sign(c.X), Sign(c.Y), 1, 1), Matrix.Invert(projection));
            c *= 1f / Vector4.Dot(c, corner);
            projection.M13 = c.X;
            projection.M23 = c.Y;
            projection.M33 = c.Z;
            projection.M43 = c.W;
            return projection;
        }

        static float Sign(float f) { return f < 0 ? -1f : f > 0 ? 1f : 0f; }

        static bool Reflects(Entity e)
        {
            if (e is CastleMinerSky || e is Selector || e is CrackBoxEntity || e is GPSMarkerEntity || e is Mirror || e is AirLayer) return false;
            return CameraView.FilterDistortions(e);
        }

        void Prepare(GraphicsDevice device, Plate plate, RenderTarget2D picture)
        {
            int w = Math.Max(1, (int)(picture.Width * _settings.ReflectionDetail)), h = Math.Max(1, (int)(picture.Height * _settings.ReflectionDetail));
            if (plate.Target == null || plate.Target.IsDisposed || plate.Target.Width != w || plate.Target.Height != h)
            {
                if (plate.Target != null) plate.Target.Dispose();
                plate.Target = new RenderTarget2D(device, w, h, false, SurfaceFormat.Color, DepthFormat.Depth24);
            }
            if (_quad == null) _quad = new ScreenQuad(device);
            if (_effect == null)
            {
                _effect = new BasicEffect(device);
                _effect.VertexColorEnabled = true;
                _effect.TextureEnabled = true;
            }
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (_busy) return;
            Vector3 eye = Matrix.Invert(view).Translation;
            Matrix toScreen = Matrix.CreateTranslation(-eye) * Matrix.CreateScale(1 - Pull) * Matrix.CreateTranslation(eye) * view * projection;
            BoundingFrustum frustum = new BoundingFrustum(view * projection);
            foreach (Plate p in _plates)
                if (p.Filled && !p.Target.IsContentLost) Draw(p, device, eye, frustum, ref toScreen);
            device.Textures[0] = null;      // it becomes a render target again next frame
        }

        void Draw(Plate plate, GraphicsDevice device, Vector3 eye, BoundingFrustum frustum, ref Matrix toScreen)
        {
            _effect.Texture = plate.Target;
            _effect.CurrentTechnique.Passes[0].Apply();
            int n = 0;
            foreach (Column c in _surfaces.Columns)
            {
                if (!InReach(c, eye)) continue;
                foreach (MirrorFaces faces in c.Mirrors)
                {
                    float share = Share(plate, faces);
                    if (share <= 0 || InFront(eye, faces.Face, faces.At) <= 0.05f) continue;
                    foreach (MirrorCell m in faces.Cells)
                    {
                        Vector3 middle = Middle(m, faces.Face);
                        if (Vector3.DistanceSquared(middle, eye) > Range * Range) continue;
                        if (frustum.Contains(new BoundingSphere(middle, 0.75f)) == ContainmentType.Disjoint) continue;
                        if (n + 9 > _v.Length) { device.DrawUserPrimitives(PrimitiveType.TriangleList, _v, 0, n / 3); n = 0; }
                        n = AddCell(m, faces.Face, Shine.Of(m.Type), share, eye, ref toScreen, n);
                    }
                }
            }
            if (n > 0) device.DrawUserPrimitives(PrimitiveType.TriangleList, _v, 0, n / 3);
        }

        /// <summary>How much of this picture shows on these sides: all of it on its own plane, and on others what their own does not cover.</summary>
        float Share(Plate plate, MirrorFaces faces)
        {
            if (plate.Face != faces.Face) return 0;
            if (plate.At == faces.At) return plate.Fade;
            if (Math.Abs(plate.At - faces.At) > Borrow || FindNear(faces.Face, faces.At) != plate) return 0;
            Plate own = Find(faces.Key);
            return own == null || !own.Filled ? plate.Fade : plate.Fade * (1 - own.Fade);
        }

        int AddCell(MirrorCell cell, int face, Shine shine, float share, Vector3 eye, ref Matrix toScreen, int n)
        {
            Vector3 normal = Normal(face);
            Vector3 origin = new Vector3(cell.X + Math.Max(Surfaces.Dx[face], 0), cell.Y + Math.Max(Surfaces.Dy[face], 0), cell.Z + Math.Max(Surfaces.Dz[face], 0));
            Vector3 across = normal.X != 0 ? Vector3.UnitZ : Vector3.UnitX, up = normal.Y != 0 ? Vector3.UnitZ : Vector3.UnitY;
            Vector4 lastPos = new Vector4();
            Vector4 lastColor = new Vector4();
            int count = 0;
            for (int i = 0; i <= 4; i++)
            {
                Vector3 corner = origin;
                if (i == 1 || i == 2) corner += across;
                if (i == 2 || i == 3) corner += up;
                Vector4 pos = Vector4.Transform(corner, toScreen);
                Vector4 color = CornerColor(corner, normal, shine, share, eye);
                if (i > 0 && lastPos.W >= MinW != pos.W >= MinW)
                {
                    float t = (MinW - lastPos.W) / (pos.W - lastPos.W);
                    _clip[count] = Vector4.Lerp(lastPos, pos, t);
                    _clipColor[count++] = new Color(Vector4.Lerp(lastColor, color, t));
                }
                if (i < 4 && pos.W >= MinW) { _clip[count] = pos; _clipColor[count++] = new Color(color); }
                lastPos = pos;
                lastColor = color;
            }
            for (int i = 2; i < count; i++)
            {
                _v[n++] = OnScreen(0);
                _v[n++] = OnScreen(i - 1);
                _v[n++] = OnScreen(i);
            }
            return n;
        }

        Vector4 CornerColor(Vector3 corner, Vector3 normal, Shine shine, float share, Vector3 eye)
        {
            float distance = Vector3.Distance(corner, eye);
            float flat = 1 - Vector3.Dot(eye - corner, normal) / distance;
            float alpha = shine.Below + (shine.Edge - shine.Below) * flat * flat * flat;
            alpha *= _settings.ReflectionStrength * share * MathHelper.Clamp((Range - distance) / (Range - FadeFrom), 0, 1);
            return new Vector4(shine.Tint, Math.Min(alpha, 0.95f));
        }

        /// <summary>
        /// The corner as a finished screen position. The texture is then read at the same place on the screen,
        /// which is what a flat mirror needs and what the stock shader cannot do from a world position.
        /// </summary>
        VertexPositionColorTexture OnScreen(int i)
        {
            Vector4 c = _clip[i];
            Vector3 p = new Vector3(c.X, c.Y, c.Z) / c.W;
            return new VertexPositionColorTexture(p, _clipColor[i], new Vector2(0.5f - p.X * 0.5f, 0.5f - p.Y * 0.5f));
        }

        public void Dispose()
        {
            foreach (Plate p in _plates)
            {
                p.Filled = p.Used = false;
                if (p.Target != null) p.Target.Dispose();
            }
            if (_effect != null) _effect.Dispose();
            if (_quad != null) _quad.Dispose();
        }
    }
}

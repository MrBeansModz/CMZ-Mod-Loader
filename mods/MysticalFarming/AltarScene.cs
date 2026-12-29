using System;
using System.Collections.Generic;
using DNA;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>What the altars, pedestals and vessels look like in each frame: models, floating items, and the show of an infusion.</summary>
    static class AltarScene
    {
        const float ItemSize = 0.44f, AltarItem = 1.78f;
        static readonly Vector3 InfusionLight = new Vector3(0.35f, 1f, 0.70f), AwakeningLight = new Vector3(1f, 0.45f, 0.85f), VesselLight = new Vector3(0.78f, 0.55f, 1f);

        /// <summary>The parts of one device. They are kept and only moved, because this runs in every frame.</summary>
        internal sealed class Set
        {
            readonly List<DevicePart> _pool = new List<DevicePart>();
            readonly List<DevicePart> _now = new List<DevicePart>();
            internal List<DevicePart> Now { get { return _now; } }
            internal void Clear() { _now.Clear(); }

            internal DevicePart Add(Shape shape, Texture2D texture, Matrix place, Vector3 tint, bool glows, bool adds)
            {
                if (_now.Count == _pool.Count) _pool.Add(new DevicePart());
                DevicePart p = _pool[_now.Count];
                p.Key = shape.Key; p.Build = shape.Build; p.Texture = texture; p.Place = place; p.Tint = tint; p.Glows = glows; p.Adds = adds;
                _now.Add(p);
                return p;
            }
        }

        internal sealed class Shape
        {
            public string Key;
            public Func<bool, VertexPositionColorTexture[]> Build;
        }

        static Shape Model(string key, Mesh near, Mesh far) { return new Shape { Key = "altar " + key, Build = delegate(bool distant) { return (distant ? far : near).Corners; } }; }
        static Shape Own(string key, Func<bool, VertexPositionColorTexture[]> build) { return new Shape { Key = "altar " + key, Build = build }; }

        static readonly Shape PedestalBody = Model("pedestal", AltarModels.Pedestal, AltarModels.PedestalFar), PedestalGlow = Model("pedestal glow", AltarModels.PedestalGlow, AltarModels.PedestalGlowFar),
            InfusionBody = Model("infusion", AltarModels.Altar, AltarModels.AltarFar), InfusionGlow = Model("infusion glow", AltarModels.AltarGlow, AltarModels.AltarGlowFar),
            AwakeningBody = Model("awakening", AltarModels.Awakening, AltarModels.AwakeningFar), AwakeningGlow = Model("awakening glow", AltarModels.AwakeningGlow, AltarModels.AwakeningGlowFar),
            VesselBody = Model("vessel", AltarModels.Vessel, AltarModels.VesselFar), VesselGlow = Model("vessel glow", AltarModels.VesselGlow, AltarModels.VesselGlowFar), VesselGlass = Model("glass", AltarModels.VesselGlass, AltarModels.VesselGlassFar),
            Ring = Model("ring", AltarModels.Ring, AltarModels.RingFar), RingGlow = Model("ring glow", AltarModels.RingGlow, AltarModels.RingGlowFar),
            RingRose = Model("rose ring", AltarModels.RingRose, AltarModels.RingRoseFar), RingRoseGlow = Model("rose ring glow", AltarModels.RingRoseGlow, AltarModels.RingRoseGlowFar);
        internal static readonly Shape Picture = Own("picture", PictureShape), Essence = Own("essence", EssenceShape), Star = Own("star", StarShape), Disc = Own("disc", DiscShape), Beam = Own("beam", BeamShape);

        // ---- shapes ----

        /// <summary>Many thin copies of the picture behind each other, so that it looks as thick as a real thing.</summary>
        static VertexPositionColorTexture[] PictureShape(bool far)
        {
            Solid s = new Solid();
            int layers = far ? 1 : 11;
            for (int i = 0; i < layers; i++)
            {
                float z = layers == 1 ? 0 : (i / (layers - 1f) - 0.5f) * 0.085f;
                s.Quad(new Vector3(-0.5f, 0.5f, z), new Vector3(0.5f, 0.5f, z), new Vector3(0.5f, -0.5f, z), new Vector3(-0.5f, -0.5f, z), Vector3.Backward, Color.White);
            }
            VertexPositionColorTexture[] v = s.Done();
            for (int i = 0; i < v.Length; i++) v[i].Color = layers == 1 || i < 6 || i >= v.Length - 6 ? Color.White : new Color(150, 150, 150);
            return v;
        }

        /// <summary>The essence in a vessel, one unit high.</summary>
        static VertexPositionColorTexture[] EssenceShape(bool far)
        {
            Solid s = new Solid();
            int sides = far ? 6 : 14;
            float[] widths = { 0.30f, 0.32f, 0.32f, 0.31f, 0.27f, 0.001f }, heights = { 0, 0.25f, 0.75f, 0.97f, 1f, 1.001f };
            int[] shade = { 195, 215, 235, 255, 255 }, from = { 87, 69, 60, 57, 51 }, tall = { 11, 18, 9, 3, 12 };
            for (int k = 0; k < sides; k++)
            {
                float a = k * MathHelper.TwoPi / sides, b = (k + 1) * MathHelper.TwoPi / sides;
                Vector3 one = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)), two = new Vector3((float)Math.Cos(b), 0, (float)Math.Sin(b));
                // The crystal picture goes around it twice.
                for (int i = 0; i + 1 < widths.Length; i++)
                    s.Quad(one * widths[i + 1] + Vector3.Up * heights[i + 1], two * widths[i + 1] + Vector3.Up * heights[i + 1], two * widths[i] + Vector3.Up * heights[i], one * widths[i] + Vector3.Up * heights[i],
                        i < 3 ? one + two : Vector3.Up, new Color(shade[i], shade[i], shade[i]), new Rectangle(1 + k % 7 * 6, from[i], 6, tall[i]));
            }
            return s.Done();
        }

        /// <summary>Three crossed pictures of a soft light: it looks round from everywhere.</summary>
        static VertexPositionColorTexture[] StarShape(bool far)
        {
            Solid s = new Solid();
            Vector3 x = Vector3.UnitX * 0.5f, y = Vector3.UnitY * 0.5f, z = Vector3.UnitZ * 0.5f;
            s.Quad(-x + y, x + y, x - y, -x - y, Vector3.Backward, Color.White);
            s.Quad(-z + y, z + y, z - y, -z - y, Vector3.Right, Color.White);
            s.Quad(-x - z, x - z, x + z, -x + z, Vector3.Up, Color.White);
            return White(s);
        }

        static VertexPositionColorTexture[] DiscShape(bool far)
        {
            Solid s = new Solid();
            s.Quad(new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f), Vector3.Up, Color.White);
            return White(s);
        }

        /// <summary>From (0, 0, 0) to (1, 0, 0), one unit wide.</summary>
        static VertexPositionColorTexture[] BeamShape(bool far)
        {
            Solid s = new Solid();
            foreach (Vector3 side in new[] { Vector3.UnitY * 0.5f, Vector3.UnitZ * 0.5f })
                s.Quad(side, Vector3.UnitX + side, Vector3.UnitX - side, -side, Vector3.Up, Color.White);
            return White(s);
        }

        static VertexPositionColorTexture[] White(Solid s)
        {
            VertexPositionColorTexture[] v = s.Done();
            for (int i = 0; i < v.Length; i++) v[i].Color = Color.White;
            return v;
        }

        // ---- small helpers ----

        /// <summary>Quarter turns, so that not every pedestal shows the same sign. Only the signs turn, because the light on the stone is painted on.</summary>
        static Matrix Turned(IntVector3 at) { return Matrix.CreateRotationY(MathHelper.PiOver2 * (((at.X * 3 + at.Z * 5) % 4 + 4) % 4)); }
        static float Wave(double time, double speed, double shift) { return 0.5f + 0.5f * (float)Math.Sin(time * speed + shift); }
        static float Ease(float t) { t = MathHelper.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        static double Shift(IntVector3 at) { return at.X * 1.7 + at.Z * 2.3; }
        static Vector3 TierLight(int essence) { return Farm.TierColors[Math.Min(Farm.AwakenedTier, Math.Max(0, essence - Farm.FirstTierEssenceId))].ToVector3() * 1.15f + new Vector3(0.10f); }
        static Vector3 Offset(int place) { IntVector3 a = MysticalFarming.Altar.Around[place]; return new Vector3(a.X, a.Y, a.Z); }

        static void AddItem(Set set, Pile pile, Vector3 at, float size, float turn, Vector3 tint)
        {
            Texture2D picture = pile.Empty ? null : AltarArt.PictureOf(pile.Id);
            if (picture == null) return;
            // A few pieces lie as a small stack.
            int copies = pile.Count == 1 ? 1 : pile.Count < 10 ? 2 : 3;
            Matrix place = Matrix.CreateScale(size) * Matrix.CreateRotationY(turn);
            for (int i = 0; i < copies; i++)
            {
                Vector3 beside = copies == 1 ? Vector3.Zero : new Vector3((i - (copies - 1) / 2f) * 0.10f, i * 0.035f, (i - (copies - 1) / 2f) * 0.13f) * (size / ItemSize);
                set.Add(Picture, picture, Matrix.CreateTranslation(beside / size) * place * Matrix.CreateTranslation(at), tint, true, false);
            }
        }

        static Matrix Along(Vector3 from, Vector3 to, float width)
        {
            Vector3 way = to - from;
            float length = way.Length();
            if (length < 1e-3f) return Matrix.CreateScale(0);
            Vector3 x = way / length, z = Vector3.Normalize(Vector3.Cross(x, Math.Abs(x.Y) > 0.95f ? Vector3.UnitX : Vector3.UnitY)), y = Vector3.Cross(z, x);
            Matrix m = Matrix.Identity;
            m.Right = x * length; m.Up = y * width; m.Backward = z * width; m.Translation = from;
            return m;
        }

        // ---- pedestal and vessel ----

        static Set OwnSet(Device d)
        {
            // Not in its Memo, because that is where an altar leaves itself, see AltarKind.Start.
            Set set;
            if (!Sets.TryGetValue(d, out set)) Sets.Add(d, set = new Set());
            return set;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Device, Set> Sets = new System.Runtime.CompilerServices.ConditionalWeakTable<Device, Set>();

        internal static List<DevicePart> Pedestal(Device d, double time)
        {
            Set set = OwnSet(d);
            set.Clear();
            double shift = Shift(d.At);
            Pile pile = MysticalFarming.Altar.PileOf(d);
            bool lent = !pile.Empty && AltarKind.IsLent(d);
            float glow = lent ? 1.1f + 0.4f * Wave(time, 9, shift) : pile.Empty ? 0.38f + 0.14f * Wave(time, 1.2, shift) : 0.75f + 0.25f * Wave(time, 2, shift);
            set.Add(PedestalBody, AltarArt.Skin, Matrix.Identity, Vector3.One, false, false);
            set.Add(PedestalGlow, AltarArt.Skin, Turned(d.At), InfusionLight * glow, true, false);
            if (pile.Empty || lent) return set.Now;
            set.Add(Star, AltarArt.Star, Matrix.CreateScale(0.9f) * Matrix.CreateTranslation(0, PedestalKind.ItemHeight - 0.22f, 0), InfusionLight * (0.22f + 0.08f * Wave(time, 2, shift)), true, true);
            AddItem(set, pile, new Vector3(0, PedestalKind.ItemHeight + 0.035f * (float)Math.Sin(time * 1.6 + shift), 0), ItemSize, (float)(time * 0.8 + shift), Vector3.One);
            return set.Now;
        }

        internal static List<DevicePart> Vessel(Device d, double time)
        {
            Set set = OwnSet(d);
            set.Clear();
            double shift = Shift(d.At);
            Pile pile = MysticalFarming.Altar.PileOf(d);
            Vector3 color = pile.Empty ? VesselLight * 0.45f : TierLight(pile.Id);
            set.Add(VesselBody, AltarArt.Skin, Matrix.Identity, Vector3.One, false, false);
            set.Add(VesselGlow, AltarArt.Skin, Turned(d.At), color * (0.8f + 0.2f * Wave(time, 1.5, shift)), true, false);
            if (!pile.Empty)
            {
                // Even a little can be seen, and it moves a bit.
                float full = 0.06f + 0.49f * (float)Math.Sqrt(Math.Min(1f, pile.Count / (float)VesselKind.Capacity)) + 0.006f * (float)Math.Sin(time * 2 + shift);
                set.Add(Essence, AltarArt.Skin, Matrix.CreateScale(1, full, 1) * Matrix.CreateRotationY((float)(time * 0.25)) * Matrix.CreateTranslation(0, 1.185f, 0), color * (0.85f + 0.12f * Wave(time, 2.2, shift)), true, false);
                set.Add(Star, AltarArt.Star, Matrix.CreateScale(1.5f) * Matrix.CreateTranslation(0, 1.2f + full * 0.6f, 0), color * 0.22f, true, true);
            }
            set.Add(VesselGlass, AltarArt.Skin, Matrix.Identity, new Vector3(0.20f, 0.22f, 0.26f), true, true);
            return set.Now;
        }

        // ---- altars ----

        internal static List<DevicePart> Altar(AltarKind kind, Device d, AltarKind.State s, double time)
        {
            Set set = s.Scene;
            set.Clear();
            Vector3 light = kind.Awakens ? AwakeningLight : InfusionLight;
            Pile pile = MysticalFarming.Altar.PileOf(d);
            float p = s.Work == null ? 0 : MathHelper.Clamp((float)((time - s.Started) / kind.Seconds), 0, 1), after = (float)(time - s.Done);
            bool works = s.Work != null, burst = after >= 0 && after < 1.4f;

            float glow = works ? 1 + 0.6f * p + 0.3f * Wave(time, 12, 0) : pile.Empty ? 0.55f + 0.15f * Wave(time, 1.1, 0) : 0.85f + 0.2f * Wave(time, 2, 0);
            set.Add(kind.Awakens ? AwakeningBody : InfusionBody, AltarArt.Skin, Matrix.Identity, Vector3.One, false, false);
            set.Add(kind.Awakens ? AwakeningGlow : InfusionGlow, AltarArt.Skin, Matrix.Identity, light * glow, true, false);

            // Whole turns, so that the rings go on smoothly after the show.
            float turn = (float)(time * 0.5) + MathHelper.TwoPi * 4 * p * p * p;
            Matrix up = Matrix.CreateTranslation(0, AltarItem, 0);
            Matrix tilt = Matrix.CreateRotationY(turn) * Matrix.CreateRotationX(0.16f * (float)Math.Sin(time * 0.7) + 0.05f) * Matrix.CreateRotationZ(0.16f * (float)Math.Cos(time * 0.7));
            set.Add(kind.Awakens ? RingRose : Ring, AltarArt.Skin, tilt * up, Vector3.One, false, false);
            set.Add(kind.Awakens ? RingRoseGlow : RingGlow, AltarArt.Skin, tilt * up, light * glow, true, false);
            if (kind.Awakens)
            {
                Matrix second = Matrix.CreateScale(0.84f) * Matrix.CreateRotationY(-turn * 1.0f) * Matrix.CreateRotationX(MathHelper.PiOver2 + 0.25f * (float)Math.Sin(time * 0.5)) * Matrix.CreateRotationY(turn);
                set.Add(RingRose, AltarArt.Skin, second * up, Vector3.One, false, false);
                set.Add(RingRoseGlow, AltarArt.Skin, second * up, light * glow, true, false);
            }

            Vector3 middle = new Vector3(0, AltarItem + 0.03f * (float)Math.Sin(time * 1.4), 0);
            if (!pile.Empty)
            {
                float size = ItemSize * (works ? 1 + 0.15f * p : burst ? 1 + 0.5f * (1 - Ease(after / 0.6f)) : 1);
                AddItem(set, pile, middle, size, (float)(time * 0.8) + MathHelper.TwoPi * 6 * p * p * p, Vector3.One);
                set.Add(Star, AltarArt.Star, Matrix.CreateScale(1.3f) * Matrix.CreateTranslation(0, AltarItem - 0.2f, 0), light * 0.28f, true, true);
            }
            if (works) Show(kind, s, set, time, p, light, middle);
            else Marks(kind, s, set, time, light, middle);
            if (burst) Burst(set, after, light, middle);
            return set.Now;
        }

        /// <summary>Glowing signs where a pedestal or a vessel is missing, and faint pictures of what the chosen recipe still needs.</summary>
        static void Marks(AltarKind kind, AltarKind.State s, Set set, double time, Vector3 light, Vector3 middle)
        {
            float beat = 0.7f + 0.3f * Wave(time, 3, 0);
            for (int i = 0; i < s.Marks.Length; i++)
            {
                if (float.IsNaN(s.Marks[i])) continue;
                Vector3 at = Offset(i) + new Vector3(0, s.Marks[i], 0), color = kind.IsVesselPlace(i) ? VesselLight : InfusionLight;
                set.Add(Disc, AltarArt.Circle, Matrix.CreateScale(1.05f) * Matrix.CreateRotationY((float)(time * 0.6)) * Matrix.CreateTranslation(at), color * beat, true, false);
                set.Add(Star, AltarArt.Star, Matrix.CreateScale(0.6f, 1.6f, 0.6f) * Matrix.CreateTranslation(at + new Vector3(0, 0.5f, 0)), color * 0.45f * beat, true, true);
            }
            float seen = 0.35f + 0.30f * Wave(time, 4, 0);
            for (int i = 0; i < s.Ghosts.Length; i++)
            {
                if (s.Ghosts[i].Empty) continue;
                Vector3 at = i == AltarRecipes.Places ? middle : Offset(i) + new Vector3(0, PedestalKind.ItemHeight, 0);
                AddItem(set, new Pile(s.Ghosts[i].Id, 1), at, ItemSize * 0.62f, (float)(time * 0.8), new Vector3(seen));
            }
        }

        /// <summary>Where an item is on its way: it rises, then goes around the altar in ever closer turns.</summary>
        internal static Vector3 Flight(int place, float p, Vector3 middle)
        {
            Vector3 home = Offset(place);
            float rise = Ease(p / 0.22f), way = MathHelper.Clamp((p - 0.18f) / 0.68f, 0, 1), near = way * way * (3 - 2 * way);
            double angle = Math.Atan2(home.Z, home.X) + Math.PI * 3 * Math.Pow(way, 1.7);
            float far = (float)Math.Sqrt(home.X * home.X + home.Z * home.Z) * (1 - near);
            float height = MathHelper.Lerp(PedestalKind.ItemHeight + 0.6f * rise, middle.Y, near) + 0.45f * (float)Math.Sin(way * Math.PI);
            return new Vector3((float)Math.Cos(angle) * far, height, (float)Math.Sin(angle) * far);
        }

        static void Show(AltarKind kind, AltarKind.State s, Set set, double time, float p, Vector3 light, Vector3 middle)
        {
            float start = Ease(p / 0.2f), fade = 1 - Ease((p - 0.80f) / 0.12f), arrived = Ease((p - 0.62f) / 0.38f);
            // The circle on the ground, and a smaller one that turns the other way above the altar.
            set.Add(Disc, AltarArt.Circle, Matrix.CreateScale(7.4f * start) * Matrix.CreateRotationY((float)time * 0.5f) * Matrix.CreateTranslation(0, 0.05f, 0), light * (0.55f + 0.35f * p), true, true);
            set.Add(Disc, AltarArt.Circle, Matrix.CreateScale(2.3f * start) * Matrix.CreateRotationY((float)time * -1.6f) * Matrix.CreateTranslation(0, 1.23f, 0), light * (0.5f + 0.5f * p), true, true);

            for (int i = 0; i < AltarRecipes.Places; i++)
            {
                if (kind.IsVesselPlace(i))
                {
                    // Essence streams out of the vessels.
                    Vector3 from = Offset(i) + new Vector3(0, 1.6f, 0);
                    if (s.Flying[i].Empty) continue;
                    Vector3 color = TierLight(s.Flying[i].Id);
                    set.Add(Beam, AltarArt.Beam, Along(from, middle, 0.16f + 0.06f * Wave(time, 14, i)), color * start * fade, true, true);
                    for (int k = 0; k < 3; k++)
                    {
                        float t = (float)((time * 0.9 + k / 3.0 + i * 0.17) % 1);
                        set.Add(Star, AltarArt.Star, Matrix.CreateScale(0.34f) * Matrix.CreateTranslation(Vector3.Lerp(from, middle, t) + new Vector3(0, 0.35f * (float)Math.Sin(t * Math.PI), 0)), color * start * fade, true, true);
                    }
                    continue;
                }
                if (s.Flying[i].Empty) continue;
                Vector3 at = Flight(i, p, middle);
                float size = 1 - 0.75f * Ease((p - 0.66f) / 0.20f);
                if (p < 0.86f) AddItem(set, s.Flying[i], at, ItemSize * size, (float)(time * (1 + 6 * p)) + i, Vector3.One);
                set.Add(Beam, AltarArt.Beam, Along(at, middle, 0.07f + 0.04f * Wave(time, 17, i * 2)), light * start * fade * (0.45f + 0.35f * Wave(time, 11, i)), true, true);
                for (int k = 0; k < 4; k++)
                {
                    float before = p - 0.012f - 0.016f * k;
                    if (before < 0.10f) break;
                    set.Add(Star, AltarArt.Star, Matrix.CreateScale((0.36f - 0.06f * k) * size) * Matrix.CreateTranslation(Flight(i, before, middle)), light * (0.8f - 0.17f * k) * fade, true, true);
                }
            }
            set.Add(Star, AltarArt.Star, Matrix.CreateScale(0.5f + 2.1f * arrived + 0.12f * Wave(time, 20, 0)) * Matrix.CreateTranslation(middle), Vector3.Lerp(light, Vector3.One, arrived) * (0.3f + 0.9f * arrived), true, true);
            if (arrived > 0) set.Add(Beam, AltarArt.Beam, Along(middle - new Vector3(0, 0.6f, 0), middle + new Vector3(0, 3.2f, 0), 0.7f * arrived), light * arrived, true, true);
        }

        static void Burst(Set set, float after, Vector3 light, Vector3 middle)
        {
            float t = after / 1.4f, left = (1 - t) * (1 - t);
            set.Add(Star, AltarArt.Star, Matrix.CreateScale(2.6f * (1 - 0.6f * t)) * Matrix.CreateTranslation(middle), Vector3.Lerp(light, Vector3.One, left) * left, true, true);
            set.Add(Disc, AltarArt.Circle, Matrix.CreateScale(1 + 6.5f * Ease(t)) * Matrix.CreateTranslation(0, 1.25f, 0), light * left, true, true);
            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6;
                Vector3 way = new Vector3((float)Math.Cos(a), 0.55f + 0.35f * (i % 3), (float)Math.Sin(a));
                set.Add(Star, AltarArt.Star, Matrix.CreateScale(0.30f * (1 - t)) * Matrix.CreateTranslation(middle + way * (1.9f * Ease(t)) - new Vector3(0, 1.4f * t * t, 0)), light, true, true);
            }
        }
    }
}

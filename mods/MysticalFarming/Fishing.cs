using System;
using System.Collections.Generic;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>What happens at the end of the line, without the game around it.</summary>
    internal sealed class FishingLine
    {
        public enum Phase { None, Flying, Waiting, Bite }

        public const double FlySeconds = 0.7, DipSeconds = 0.35, RippleSeconds = 0.9;
        const double DipsPerSecond = 0.35;

        readonly Func<double> _random;
        public Phase Now;
        public double Time;             // seconds in this phase
        public double SinceDip = 9, SinceSplash = 9;
        public double Length;           // of this phase, in seconds
        double _shortest, _longest, _window;

        public FishingLine(Func<double> random) { _random = random; }

        public void Cast(double shortest, double longest, double window)
        {
            _shortest = shortest; _longest = longest; _window = window;
            SinceDip = SinceSplash = 9;
            Go(Phase.Flying, FlySeconds);
        }

        void Go(Phase phase, double length) { Now = phase; Time = 0; Length = length; }
        void Wait() { Go(Phase.Waiting, _shortest + (_longest - _shortest) * _random()); }

        /// <summary>True when a new phase began.</summary>
        public bool Update(double seconds)
        {
            if (Now == Phase.None) return false;
            Time += seconds;
            SinceDip += seconds;
            SinceSplash += seconds;
            if (Time < Length)
            {
                // A little pull now and then, which is not a bite.
                if (Now == Phase.Waiting && SinceDip > 1 && Length - Time > 1 && _random() < DipsPerSecond * seconds) SinceDip = 0;
                return false;
            }
            if (Now == Phase.Waiting) Go(Phase.Bite, _window);
            else Wait();
            SinceSplash = 0;
            return true;
        }

        /// <summary>Pulls the line in. True if there was a fish on it.</summary>
        public bool Pull()
        {
            bool caught = Now == Phase.Bite;
            Now = Phase.None;
            return caught;
        }
    }

    /// <summary>
    /// Fishing rods and fish. Water is what the game itself calls water (as for swimming), so rods work in any world that has some.
    /// Nothing here is saved: a line that is out when the world is left is simply gone.
    /// </summary>
    public static class Fishing
    {
        public const int Rods = 3;
        static readonly int[] RodTiers = { 0, 2, 4 }, RodIngots = { 2, 4, 4 };
        internal static readonly float[] Reach = { 8, 12, 16 };
        internal static readonly double[] Shortest = { 6, 4.5, 3 }, Longest = { 16, 12, 8 }, Window = { 1.2, 1.5, 1.9 };
        /// <summary>Of each catch. The rest are fish.</summary>
        internal static readonly double[] FindChance = { 0.12, 0.20, 0.30 };
        const double JunkChance = 0.08, MostFinds = 0.45;
        const float Shallow = 0.3f;             // the water must be at least this deep
        const float Slack = 5;                  // how much farther than its reach the player may walk with the line out

        // Fish: they work like the essence apples of these tiers.
        static readonly string[] FishNames = { "Silver Perch", "Golden Carp", "Glowfin" };
        internal static readonly int[] FishTiers = { 0, 2, 4 };
        internal static readonly Color[] FishColors = { new Color(150, 176, 200), new Color(240, 170, 50), new Color(90, 225, 200) };
        static readonly int[][] FishWeights = { new[] { 80, 18, 2 }, new[] { 62, 30, 8 }, new[] { 45, 37, 18 } };

        static readonly Texture2D[] RodIcons = new Texture2D[Rods], FishIcons = new Texture2D[3];
        static readonly Random Rng = new Random();
        static readonly FishingLine Line = new FishingLine(Rng.NextDouble);
        static int _rod;                        // the item that the line belongs to
        static Vector3 _float;                  // where it lies on the water
        static double _sinceCheck, _clock, _gotAway = 9;

        internal static void Paint()
        {
            for (int i = 0; i < Rods; i++)
            {
                int n = i;
                Art.Paint(delegate { return IconPainter.Halve(IconPainter.Rod(Farm.TierColors[RodTiers[n]]), IconPainter.Size); }, delegate(Texture2D t) { RodIcons[n] = t; });
                Art.Paint(delegate { return IconPainter.Halve(IconPainter.Fish(n, FishColors[n]), IconPainter.Size); }, delegate(Texture2D t) { FishIcons[n] = t; });
            }
        }

        sealed class FishClass : CustomItemClass
        {
            public FishClass(int id, Model model, string name, string description, Color color) : base(id, model, name, description, 64, color) { _coolDownTime = TimeSpan.FromSeconds(1); }
        }

        internal static void Register(CastleMinerZGame game, Model pick)
        {
            for (int i = 0; i < Rods; i++)
            {
                int n = i;
                RodClass rod = new RodClass(HandTools.FirstRodId + n, pick, Farm.TierNames[RodTiers[n]] + " Fishing Rod",
                    "Left click at water up to " + Reach[n] + " blocks away. Click again when the float goes under.", Farm.TierColors[RodTiers[n]]);
                rod.Icon = RodIcons[n];
                rod.OnUse = delegate(InGameHUD hud) { Use(hud, n); return false; };
                CustomItems.Register(rod);

                int apple = FishTiers[n];
                FishClass fish = new FishClass(HandTools.FirstFishId + n, game.Content.Load<Model>(@"Props\Items\Ore\Model"), FishNames[n],
                    "Left click to eat. Heals " + Apples.Percent(Apples.AtOnce[apple]) + ", then " + Apples.Percent(Apples.PerSecond[apple]) + " a second for " + Apples.Seconds[apple] + " s, like an apple.", FishColors[n]);
                fish.Icon = FishIcons[n];
                fish.OnUse = delegate(InGameHUD hud) { return Apples.Eat(hud, apple, FishIcons[n]); };
                CustomItems.Register(fish);
            }
        }

        internal static void AddRecipes()
        {
            for (int i = 0; i < Rods; i++)
                FarmRecipes.AddTo("Essence tools", "Fishing rods", HandTools.FirstRodId + i, 1, FarmRecipes.Of(Farm.FirstIngotId + RodTiers[i], RodIngots[i]),
                    i == 0 ? FarmRecipes.Of(InventoryItemIDs.Stick, 4) : FarmRecipes.Of(HandTools.FirstRodId + i - 1, 1));
        }

        // ---- water ----

        static bool AnyWater { get { BlockTerrain t = BlockTerrain.Instance; return t != null && t.IsWaterWorld; } }

        /// <summary>Open water at the surface there. The mod that makes lakes answers DepthUnderWater for each place.</summary>
        internal static bool IsWater(float x, float z)
        {
            BlockTerrain t = BlockTerrain.Instance;
            if (!AnyWater) return false;
            Vector3 at = new Vector3(x, t.WaterLevel - Shallow, z);
            IntVector3 cell = IntVector3.FromVector3(at);
            return CropField.IsLoaded(cell) && t.GetBlockWithChanges(cell) == BlockTypeEnum.Empty && t.DepthUnderWater(at) > 0;
        }

        static bool IsBlocked(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            int steps = (int)(way.Length() / 0.2f);
            for (int i = 1; i < steps; i++)
                if (BlockType.GetType(BlockTerrain.Instance.GetBlockWithChanges(from + way * ((float)i / steps))).BlockPlayer) return true;
            return false;
        }

        /// <summary>Where a cast from the eye lands: where the player looks, but no farther than the rod reaches. If there is no water, the nearest
        /// place before it that has some. Returns what is wrong, or null.</summary>
        internal static string Aim(Vector3 eye, Vector3 look, float reach, out Vector3 at)
        {
            at = Vector3.Zero;
            if (!AnyWater) return "There is no water in this world to fish in.";
            float level = BlockTerrain.Instance.WaterLevel, high = eye.Y - level;
            if (high <= 0.1f) return "Come out of the water to fish.";
            if (high > reach) return "The water is too far away.";
            Vector2 way = new Vector2(look.X, look.Z);
            float flat = way.Length(), far = look.Y < 0 ? Math.Min(reach, flat * high / -look.Y) : reach;
            way = flat < 0.001f ? Vector2.Zero : way / flat;
            for (; far > 0; far -= 0.5f)
            {
                Vector3 there = new Vector3(eye.X + way.X * far, level, eye.Z + way.Y * far);
                if (!IsWater(there.X, there.Z)) continue;
                if (IsBlocked(eye, there)) continue;
                at = there;
                return null;
            }
            return "There is no open water there.";
        }

        // ---- using the rod ----

        static void Use(InGameHUD hud, int rod)
        {
            if (Gameplay.FarmingIsOff() || hud.LocalPlayer.Dead || hud.LocalPlayer.FinalSaveRegistered) return;
            hud.LocalPlayer.UsingTool = true;       // swings it
            if (Line.Now != FishingLine.Phase.None)
            {
                if (!Line.Pull()) return;
                double luck = 1 + Augments.LuckDrops[Augments.Level(AugmentKind.Luck)];
                KeyValuePair<int, int> found = Catch(_rod, luck, Rng.NextDouble);
                hud.PlayerInventory.AddInventoryItem(Gameplay.Make(found.Key, found.Value), true);      // drops it at the player's feet if there is no room
                Gameplay.Play("pickupitem");
                return;
            }
            ConstructionProbeClass probe = hud.ConstructionProbe;
            Vector3 at;
            string wrong = Aim(probe._start, Vector3.Normalize(probe._end - probe._start), Reach[rod], out at);
            if (wrong != null) { Console.WriteLine(wrong); return; }
            _rod = rod;
            _float = at;
            _sinceCheck = 0;
            _gotAway = 9;
            Line.Cast(Shortest[rod], Longest[rod], Window[rod]);
            Gameplay.Play("dropitem");
        }

        struct Find
        {
            public int Id, Most, Weight, Rod;       // 1 to Most pieces, from this rod on
            public Find(int id, int most, int weight, int rod) { Id = id; Most = most; Weight = weight; Rod = rod; }
        }

        static readonly Find[] Finds =
        {
            new Find(Farm.FirstTierEssenceId, 4, 30, 0), new Find(Farm.ShardId, 2, 24, 0), new Find(Farm.FertilizedEssenceId, 2, 18, 0), new Find((int)InventoryItemIDs.Iron, 3, 14, 0),
            new Find(Farm.FirstTierEssenceId + 1, 3, 14, 0), new Find((int)InventoryItemIDs.Gold, 2, 10, 1), new Find(Farm.FirstTierEssenceId + 2, 2, 10, 1), new Find((int)InventoryItemIDs.Slime, 1, 6, 1),
            new Find((int)InventoryItemIDs.Diamond, 1, 5, 1), new Find(Farm.FirstTierEssenceId + 3, 1, 8, 2), new Find(Farm.SouliumDustId, 2, 6, 2)
        };
        static readonly Find[] Junk = { new Find((int)InventoryItemIDs.Stick, 2, 50, 0), new Find(HandTools.LeafBlockId, 3, 50, 0) };

        /// <summary>What hangs on the line: an item and how many.</summary>
        internal static KeyValuePair<int, int> Catch(int rod, double luck, Func<double> random)
        {
            double roll = random(), finds = Math.Min(MostFinds, FindChance[rod] * luck);
            if (roll < finds) return Pick(Finds, rod, random);
            if (roll < finds + JunkChance) return Pick(Junk, rod, random);
            int[] weights = FishWeights[rod];
            double left = random() * (weights[0] + weights[1] + weights[2]);
            int fish = 0;
            while (fish < 2 && left >= weights[fish]) left -= weights[fish++];
            return new KeyValuePair<int, int>(HandTools.FirstFishId + fish, 1);
        }

        static KeyValuePair<int, int> Pick(Find[] table, int rod, Func<double> random)
        {
            int sum = 0;
            foreach (Find f in table) if (f.Rod <= rod) sum += f.Weight;
            double left = random() * sum;
            Find found = table[0];
            foreach (Find f in table)
            {
                if (f.Rod > rod) continue;
                found = f;
                left -= f.Weight;
                if (left < 0) break;
            }
            return new KeyValuePair<int, int>(found.Id, 1 + Math.Min(found.Most - 1, (int)(random() * found.Most)));
        }

        // ---- each frame ----

        internal static void Forget() { Line.Pull(); _gotAway = 9; }

        static void Update(InGameHUD hud, double seconds)
        {
            _gotAway += seconds;
            if (Line.Now == FishingLine.Phase.None) return;
            InventoryItem held = hud.ActiveInventoryItem;
            if (!CropField.Active || hud.LocalPlayer.Dead || held == null || (int)held.ItemClass.ID != HandTools.FirstRodId + _rod) { Forget(); return; }
            if (!Gameplay.IsPlaying(CastleMinerZGame.Instance, hud)) return;        // in a menu nothing bites
            _clock += seconds;
            _sinceCheck += seconds;
            if (_sinceCheck > 0.5)
            {
                _sinceCheck = 0;
                float far = Reach[_rod] + Slack;
                if (Vector3.DistanceSquared(hud.LocalPlayer.WorldPosition, _float) > far * far || !IsWater(_float.X, _float.Z)) { Forget(); return; }
            }
            bool bit = Line.Now == FishingLine.Phase.Bite;
            if (!Line.Update(seconds)) return;
            if (Line.Now == FishingLine.Phase.Bite) Gameplay.Play("Douse");
            if (bit) _gotAway = 0;
        }

        [HarmonyPatch(typeof(InGameHUD), "OnUpdate")]
        static class UpdatePatch
        {
            static void Postfix(InGameHUD __instance, GameTime gameTime)
            {
                if (Line.Now != FishingLine.Phase.None || _gotAway < 2) Run(__instance, gameTime);
            }

            static void Run(InGameHUD hud, GameTime time) { Farm.Guard("Fishing", delegate { Update(hud, Math.Min(0.25, time.ElapsedGameTime.TotalSeconds)); }); }
        }

        internal static bool HasText { get { return Line.Now != FishingLine.Phase.None; } }

        internal static string Text(out Color color)
        {
            color = Color.White;
            if (_gotAway < 2) return "It got away";
            if (Line.Now == FishingLine.Phase.Waiting) return "Waiting for a bite";
            if (Line.Now != FishingLine.Phase.Bite) return null;
            color = Color.Yellow;
            return "A bite! Left click";
        }

        // ---- drawing ----

        /// <summary>The rod in the player's own hand. It remembers where its end is on the screen, because the hand is drawn with another camera
        /// than the world.</summary>
        sealed class RodClass : SwungToolClass
        {
            public RodClass(int id, Model model, string name, string description, Color color) : base(id, model, name, description, color, 0.5f) { }

            public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
            {
                return use == ItemUse.Hand && attachedToLocalPlayer ? new RodEntity(_model, HandTools.ShapeOf((int)ID), ToolColor) : base.CreateEntity(use, attachedToLocalPlayer);
            }
        }

        sealed class RodEntity : HeldEntity
        {
            static readonly Vector4 End = new Vector4(0, 0.990f, -0.060f, 1);       // TIP in models/handtools.py

            public RodEntity(Model model, HeldShape shape, Color tier) : base(model, ItemUse.Hand, true, shape, tier) { }

            public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
            {
                base.Draw(device, gameTime, view, projection);
                Vector4 p = Vector4.Transform(End, LocalToWorld * view * projection);
                if (p.W > 0.001f && !CastleMinerZGame.Instance.DrawingReflection) _end = new Vector2(p.X / p.W, p.Y / p.W);
            }
        }

        static Vector2 _end = new Vector2(-0.1f, 0.5f);     // of the rod, from -1 to 1 across the screen

        /// <summary>A point in front of the camera that is seen at this place of the screen.</summary>
        internal static Vector3 InFront(Vector2 screen, Matrix view, Matrix projection, float distance)
        {
            Vector4 p = Vector4.Transform(new Vector4(screen.X, screen.Y, 1, 1), Matrix.Invert(projection));
            Vector3 way = Vector3.Normalize(new Vector3(p.X, p.Y, p.Z) / p.W);
            return Vector3.Transform(way * distance, Matrix.Invert(view));
        }

        /// <summary>How the float moves: its middle now, and how far it leans.</summary>
        static Vector3 FloatNow(Vector3 rod, out float lean)
        {
            lean = 0.10f * (float)Math.Sin(_clock * 1.7);
            double t = Line.Time;
            if (Line.Now == FishingLine.Phase.Flying)
            {
                float k = MathHelper.Clamp((float)(t / Line.Length), 0, 1);
                lean = (1 - k) * 2.5f;
                return Vector3.Lerp(rod, _float, k) + Vector3.Up * (4 * k * (1 - k) * (0.4f + 0.08f * Vector3.Distance(rod, _float)));
            }
            float y = 0.02f * (float)Math.Sin(_clock * 2.3);
            if (Line.SinceDip < FishingLine.DipSeconds) y -= 0.05f * (float)Math.Sin(Line.SinceDip / FishingLine.DipSeconds * Math.PI);
            if (Line.Now == FishingLine.Phase.Bite)
            {
                y -= 0.17f * Math.Min(1, (float)t * 8) + 0.05f * (float)Math.Sin(t * 22);
                lean = 0.45f * (float)Math.Sin(t * 13);
            }
            return _float + new Vector3(0, y, 0);
        }

        sealed class FishingRenderer : Entity
        {
            const int Pieces = 16, RingSides = 20, MostCorners = (Pieces + RingSides * 2) * 6;
            static readonly VertexPositionColor[] Corners = new VertexPositionColor[MostCorners];
            static readonly HeldShape Bobber = new HeldShape(HandToolModels.BobberTint, HandToolModels.BobberPlain, Vector3.Up, Vector3.Forward);
            static BasicEffect _effect;
            static int _count;

            public FishingRenderer()
            {
                DrawPriority = 152;         // before the water, which then covers what is below it
                BlendState = BlendState.Opaque;
                DepthStencilState = DepthStencilState.Default;
                RasterizerState = RasterizerState.CullNone;
                Collidee = false;
            }

            public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
            {
                if (Line.Now == FishingLine.Phase.None || !CropField.Active || CastleMinerZGame.Instance.DrawingReflection) return;
                Run(device, view, projection);
            }

            static void Run(GraphicsDevice device, Matrix view, Matrix projection)
            {
                Farm.Guard("Drawing a fishing line", delegate
                {
                    BlockTerrain terrain = BlockTerrain.Instance;
                    if (terrain == null || !terrain.IsReady) return;
                    Vector3 eye = Matrix.Invert(view).Translation, rod = InFront(_end, view, projection, 0.8f);
                    float lean, far = Vector3.Distance(eye, _float), size = 1.2f + 0.05f * far;      // a little larger far away, or the bite could not be seen
                    Vector3 at = FloatNow(rod, out lean);
                    Vector2 shine = Vector2.Max(terrain.GetSimpleLightAtPoint(_float + new Vector3(0, 0.6f, 0)), Vector2.Zero);
                    Vector3 light = Vector3.Clamp((terrain.SunlightColor.ToVector3() * 0.6f + terrain.AmbientSunColor.ToVector3()) * shine.X + terrain.TorchColor.ToVector3() * shine.Y, new Vector3(0.12f), Vector3.One);

                    Matrix place = Matrix.CreateScale(size) * Matrix.CreateRotationZ(lean) * Matrix.CreateTranslation(at);
                    HeldModels.Draw(device, Bobber, Farm.TierColors[RodTiers[_rod]], place, view, projection, light);

                    _count = 0;
                    float slack = Line.Now == FishingLine.Phase.Waiting ? 0.05f * far : 0.01f * far;
                    AddLine(eye, rod, Vector3.Transform(new Vector3(0, 0.186f, 0), place), slack, new Color(light * 0.92f));
                    if (Line.SinceSplash < FishingLine.RippleSeconds)
                    {
                        float k = (float)(Line.SinceSplash / FishingLine.RippleSeconds);
                        Color foam = new Color(light * Vector3.Lerp(new Vector3(0.92f, 0.97f, 1f), new Vector3(0.45f, 0.62f, 0.72f), k));
                        AddRing(0.12f + 0.75f * k, 0.05f * (1 - k) + 0.005f, foam);
                        AddRing(0.06f + 0.42f * k, 0.04f * (1 - k) + 0.005f, foam);
                    }
                    if (_effect == null || _effect.IsDisposed || _effect.GraphicsDevice != device)
                    {
                        _effect = new BasicEffect(device);
                        _effect.VertexColorEnabled = true;
                        _effect.LightingEnabled = false;
                    }
                    _effect.View = view;
                    _effect.Projection = projection;
                    device.RasterizerState = RasterizerState.CullNone;
                    _effect.CurrentTechnique.Passes[0].Apply();
                    device.DrawUserPrimitives(PrimitiveType.TriangleList, Corners, 0, _count / 3);
                });
            }

            /// <summary>A thin band that always faces the camera, about as wide as a pixel and a half everywhere.</summary>
            static void AddLine(Vector3 eye, Vector3 from, Vector3 to, float slack, Color color)
            {
                Vector3 last = from;
                Vector3 side = Vector3.Cross(to - from, from - eye);
                side = side.LengthSquared() < 1e-8f ? Vector3.Right : Vector3.Normalize(side);
                for (int i = 1; i <= Pieces; i++)
                {
                    float t = (float)i / Pieces;
                    Vector3 next = Vector3.Lerp(from, to, t) - Vector3.Up * (slack * 4 * t * (1 - t));
                    Band(last - side * Width(eye, last), last + side * Width(eye, last), next + side * Width(eye, next), next - side * Width(eye, next), color);
                    last = next;
                }
            }

            static float Width(Vector3 eye, Vector3 at) { return 0.0013f * Vector3.Distance(eye, at); }

            static void AddRing(float radius, float wide, Color color)
            {
                Vector3 middle = _float + new Vector3(0, 0.03f, 0);
                for (int i = 0; i < RingSides; i++)
                {
                    float a = i * MathHelper.TwoPi / RingSides, b = (i + 1) * MathHelper.TwoPi / RingSides;
                    Vector3 u = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)), v = new Vector3((float)Math.Cos(b), 0, (float)Math.Sin(b));
                    Band(middle + u * radius, middle + u * (radius + wide), middle + v * (radius + wide), middle + v * radius, color);
                }
            }

            static void Band(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                Corners[_count++] = new VertexPositionColor(a, color); Corners[_count++] = new VertexPositionColor(b, color); Corners[_count++] = new VertexPositionColor(c, color);
                Corners[_count++] = new VertexPositionColor(a, color); Corners[_count++] = new VertexPositionColor(c, color); Corners[_count++] = new VertexPositionColor(d, color);
            }
        }

        /// <summary>Every world gets its own renderer, which goes away with its scene. The line of the last world is gone.</summary>
        [HarmonyPatch(typeof(GameScreen), "Inialize")]
        static class WorldPatch
        {
            static void Postfix(GameScreen __instance)
            {
                Farm.Guard("Preparing to fish", delegate
                {
                    Forget();
                    __instance.mainScene.Children.Add(new FishingRenderer());
                });
            }
        }
    }
}

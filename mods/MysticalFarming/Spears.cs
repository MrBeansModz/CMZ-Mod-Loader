using System;
using System.Diagnostics;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.CastleMinerZ.Utils.Trace;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Essence Spears reach further than any other blade and hit every monster in a line up to the first block, but stab slower than swords swing.
    /// The hits themselves are in Tools.Sweep, together with those around the monster, so that none is hit twice.</summary>
    public static class Spears
    {
        public const int FirstId = 1591;                // + tier index

        /// <summary>From the eye, in blocks. The game's own weapons reach 5.</summary>
        public static readonly float[] Reach = { 6.5f, 7f, 7.5f, 8f, 8.5f, 9f };
        /// <summary>For one stab. The swords do 3 to 18 every 0.3 seconds, so on one monster a spear does about 70% of that.</summary>
        public static readonly float[] Damage = { 3.5f, 5.5f, 8f, 11f, 15.5f, 21.5f };
        public const double StabSeconds = 0.5;
        const int Ingots = 3, Sticks = 4;
        const float Wide = 0.25f;                       // how far beside the line a monster behind the first may stand

        static readonly Texture2D[] Icons = new Texture2D[Farm.AllTiers];

        internal static void Paint()
        {
            for (int i = 0; i < Farm.AllTiers; i++)
            {
                int tier = i;
                Action<Func<Color[]>, Action<Texture2D>> paint = Art.Paint;
                if (tier == Farm.AwakenedTier) paint = Art.PaintShining;
                paint(delegate { return Icon(tier); }, delegate(Texture2D t) { Icons[tier] = t; });
            }
        }

        internal static void Register(CastleMinerZGame game)
        {
            Model knife = game.Content.Load<Model>(@"Props\Weapons\Conventional\Knife\Model");
            for (int tier = 0; tier < Farm.AllTiers; tier++) CustomItems.Register(new SpearClass(tier, knife, Icons[tier]));
        }

        internal static void AddRecipes()
        {
            for (int tier = 0; tier < Farm.AllTiers; tier++)
                FarmRecipes.AddTo("Essence tools", "Spears", FirstId + tier, 1, FarmRecipes.Of(Farm.FirstIngotId + tier, Ingots),
                    tier == 0 ? FarmRecipes.Of(InventoryItemIDs.Stick, Sticks) : FarmRecipes.Of(FirstId + tier - 1, 1));
        }

        internal sealed class SpearClass : SwungToolClass
        {
            public SpearClass(int tier, Model model, Texture2D icon) : base(FirstId + tier, model, Farm.TierNames[tier] + " Spear",
                "Hits every monster in a line, " + Reach[tier] + " blocks far. Does " + Damage[tier] + " damage. Never wears out.", Farm.TierColors[tier], Damage[tier])
            {
                Icon = icon;
                SwingSeconds = StabSeconds;
            }

            public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
            {
                return use == ItemUse.Hand ? new SpearEntity(_model, attachedToLocalPlayer, ShapeOf((int)ID), ToolColor) : base.CreateEntity(use, attachedToLocalPlayer);
            }
        }

        /// <summary>The tier index of a spear, or -1.</summary>
        public static int TierOf(InventoryItem item)
        {
            int tier = item == null ? -1 : (int)item.ItemClass.ID - FirstId;
            return tier >= 0 && tier < Farm.AllTiers ? tier : -1;
        }

        static int TierInHand(InGameHUD hud) { return hud == null || hud.LocalPlayer == null || hud.LocalPlayer.PlayerInventory == null ? -1 : TierOf(hud.ActiveInventoryItem); }

        // ---- reach ----

        static readonly TraceProbe Far = new TraceProbe();

        /// <summary>The game aims 5 blocks far. If there is nothing at all, a spear looks further, but only for monsters: it digs and opens nothing out there.</summary>
        internal static void LookFurther(ConstructionProbeClass probe, int tier)
        {
            if (EnemyManager.Instance == null) return;
            Far.Init(probe._start, probe._start + Vector3.Normalize(probe._end - probe._start) * Reach[tier]);
            Far.SkipEmbedded = true;
            BaseZombie monster = EnemyManager.Instance.Trace(Far, true) as BaseZombie;
            if (monster == null) return;
            probe._end = Far._end;
            probe._inT = Far._inT;
            probe._inNormal = Far._inNormal;
            probe._inFace = Far._inFace;
            probe._collides = true;
            probe.EnemyHit = monster;
            probe.HitZombie = true;
            // The trace leaves the last block that was looked at in here, and the game would open that crate or door at a right click.
            probe._worldIndex = IntVector3.FromVector3(Far.GetIntersection());
        }

        [HarmonyPatch(typeof(ConstructionProbeClass), "Trace")]
        static class ReachPatch
        {
            // In every frame, so nothing is allocated unless a spear is held.
            static void Postfix(ConstructionProbeClass __instance)
            {
                if (!__instance.CheckEnemies || __instance._collides || __instance.HitPlayer) return;
                InGameHUD hud = InGameHUD.Instance;
                if (hud == null || __instance != hud.ConstructionProbe) return;
                int tier = TierInHand(hud);
                if (tier >= 0) Look(__instance, tier);
            }

            static void Look(ConstructionProbeClass probe, int tier) { Farm.Guard("Aiming a spear", delegate { LookFurther(probe, tier); }); }
        }

        /// <summary>The line of a stab, from the eye to the first block or as far as the spear reaches.</summary>
        internal static Vector3 LineEnd(Vector3 eye, Vector3 way, int tier)
        {
            TraceProbe wall = new TraceProbe();
            wall.Init(eye, eye + way * Reach[tier]);
            wall.SkipEmbedded = true;
            if (BlockTerrain.Instance != null) BlockTerrain.Instance.Trace(wall);
            return wall._collides ? wall.GetIntersection() : wall._end;
        }

        /// <summary>Where the line goes into a monster, or null if it misses.</summary>
        internal static Vector3? Pierces(BaseZombie monster, Vector3 eye, Vector3 end)
        {
            BoundingBox box = monster.PlayerAABB;
            if (monster.EType.EType == EnemyTypeEnum.FELGUARD || monster.EType.EType == EnemyTypeEnum.HELL_LORD)     // the game aims at these with a bigger box
                box = new BoundingBox(new Vector3(-1.5f, 0, -1.5f), new Vector3(1.5f, 6, 1.5f));
            Vector3 more = new Vector3(Wide, 0, Wide), at = monster.WorldPosition, way = end - eye;
            box.Min += at - more;
            box.Max += at + more;
            float length = way.Length();
            if (length < 1e-4f) return null;
            way /= length;
            float? far = new Ray(eye, way).Intersects(box);
            return far == null || far.Value > length ? (Vector3?)null : eye + way * far.Value;
        }

        // ---- the look ----

        const double Out = 0.07, Stay = 0.12, Back = 0.36;      // seconds after the click
        const float ArmShift = 0.12f, Slide = 0.32f, Size = 0.85f;
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static double _stabbedAt = -10;

        /// <summary>How far the spear is thrust forward this many seconds after a click: 0 to 1.</summary>
        internal static float ThrustAt(double seconds)
        {
            if (seconds < 0 || seconds >= Back) return 0;
            if (seconds < Out) return MathHelper.SmoothStep(0, 1, (float)(seconds / Out));
            return seconds < Stay ? 1 : MathHelper.SmoothStep(1, 0, (float)((seconds - Stay) / (Back - Stay)));
        }

        internal static float Thrust { get { return ThrustAt(Clock.Elapsed.TotalSeconds - _stabbedAt); } }

        /// <summary>At rest the point is up in front of the player. In a stab it goes down to the crosshair, and the shaft slides forward through the fist.</summary>
        internal static Matrix InHand(float thrust)
        {
            Vector3 up = Vector3.Normalize(Vector3.Lerp(new Vector3(-0.20f, 0.88f, 1), new Vector3(-0.14f, 0.13f, 1), thrust));
            Matrix m = Matrix.CreateScale(Size) * BowShapes.Hold(up, Vector3.UnitX, 1);
            m.Translation += Vector3.Normalize(m.Up) * (Slide * thrust);
            return m;
        }

        static readonly HeldShape Plain = Shape(SpearModels.SpearTint, SpearModels.SpearPlain), Rich = Shape(SpearModels.AwakenedSpearTint, SpearModels.AwakenedSpearPlain);

        static HeldShape Shape(Mesh tint, Mesh plain)
        {
            HeldShape s = new HeldShape(tint, plain, Vector3.UnitZ, Vector3.UnitX);
            s.InHand = InHand(0);
            s.OnGround = Matrix.CreateScale(0.55f) * Matrix.CreateTranslation(0, -0.05f, 0);
            return s;
        }

        internal static HeldShape ShapeOf(int id) { return id == FirstId + Farm.AwakenedTier ? Rich : Plain; }

        /// <summary>The model from the side with a shorter, thicker shaft, or it would be a line.</summary>
        internal static Color[] Icon(int tier)
        {
            const float neck = 0.50f;
            VertexPositionColor[] v = ShapeOf(FirstId + tier).Build(Farm.TierColors[tier]);
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = v[i].Position;
                if (p.Y < neck) p = new Vector3(p.X * 1.3f, neck + (p.Y - neck) * 0.55f, p.Z * 1.3f);
                v[i].Position = p;
            }
            Color[] full = GunIcons.Draw(v, v.Length, Matrix.CreateRotationY(-MathHelper.PiOver2 + 0.35f) * Matrix.CreateRotationZ(-MathHelper.PiOver4));
            return tier == Farm.AwakenedTier ? full : IconPainter.Halve(full, IconPainter.Size);     // the shining one must be full size
        }

        sealed class SpearEntity : HeldEntity
        {
            public SpearEntity(Model model, bool attachedToLocalPlayer, HeldShape shape, Color tier) : base(model, ItemUse.Hand, attachedToLocalPlayer, shape, tier) { }

            protected override void OnUpdate(GameTime gameTime)
            {
                base.OnUpdate(gameTime);
                if (AttachedToLocalPlayer) LocalToParent = InHand(Thrust);
            }
        }

        static bool HoldsSpear(Player player) { return Augments.IsMe(player) && TierInHand(InGameHUD.Instance) >= 0; }

        /// <summary>The game would swing the arm like with a pickaxe. It sets UsingTool for one frame at each hit; what it tells others stays.</summary>
        [HarmonyPatch(typeof(Player), "UpdateAnimation")]
        static class SwingPatch
        {
            static void Prefix(Player __instance, out bool __state)
            {
                __state = __instance.UsingTool && Stab(__instance);
            }

            static bool Stab(Player player)
            {
                bool ours = false;
                Farm.Guard("Stabbing", delegate
                {
                    if (!HoldsSpear(player)) return;
                    _stabbedAt = Clock.Elapsed.TotalSeconds;
                    player.UsingTool = false;
                    ours = true;
                });
                return ours;
            }

            static void Finalizer(Player __instance, bool __state) { if (__state) __instance.UsingTool = true; }
        }

        /// <summary>The arms hang on this node, which the game puts at the camera in every frame.</summary>
        [HarmonyPatch(typeof(Player), "OnUpdate")]
        static class ArmPatch
        {
            static void Postfix(Player __instance)
            {
                float thrust = Thrust;
                if (thrust > 0) Shift(__instance, thrust);
            }

            static void Shift(Player player, float thrust)
            {
                Farm.Guard("Moving the arm", delegate
                {
                    if (HoldsSpear(player)) player.FPSNode.LocalToParent = Matrix.CreateTranslation(0, 0, -ArmShift * thrust) * player.FPSNode.LocalToParent;
                });
            }
        }
    }
}

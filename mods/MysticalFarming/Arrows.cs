using System;
using System.Collections.Generic;
using System.Reflection;
using DNA;
using DNA.Audio;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using DNA.Drawing.Particles;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>An arrow in the air or in a block. It is no item: it left the inventory when it was shot, and is made into one again when it is picked up.</summary>
    sealed class FlyingArrow
    {
        public ArrowKind Kind;
        public Bows.BowClass Bow;
        public float Damage, Gravity;
        public Vector3 Position, Velocity;      // the tip
        public Vector3 Way = Vector3.Forward;   // where it points
        public Vector3 Shift;                   // drawn this far from its path at first, because it comes from the bow and not from the eye
        public bool Free;                       // was shot with endless resources: it cannot be picked up
        public bool Spent;                      // has hit something and only falls
        public bool Stuck;
        public IntVector3 Block;                // the one it is stuck in
        public float Age, SinceCheck;           // Age: seconds in the air, or since it got stuck
    }

    /// <summary>
    /// All arrows outside the inventory. They are never written to a file, like the game's own items on the ground: when the world is left or the game
    /// ends they are gone. The inventory that is saved never holds an arrow that also flies, so none can come back twice. Main thread only.
    /// </summary>
    static class Arrows
    {
        public const int Most = 48;                 // then the oldest goes
        const float FlySeconds = 12f, StuckSeconds = 120f, CheckSeconds = 0.2f, PickUpAfter = 0.4f;
        const float PickUpReach = 2f;               // as for the game's items
        const double BreakChance = 0.33;            // of a plain arrow that hits a monster
        const float BlastReach = 4f, BlastDamage = 0.8f;    // blocks, and the part of the damage in its middle

        static readonly List<FlyingArrow> All = new List<FlyingArrow>();
        static readonly Random Rng = new Random();
        static readonly TracerManager.TracerProbe Probe = new TracerManager.TracerProbe();
        static readonly FieldInfo Enemies = AccessTools.Field(typeof(EnemyManager), "_enemies");

        internal static IList<FlyingArrow> List { get { return All; } }

        internal static void EnterWorld(GameScreen screen)
        {
            All.Clear();
            Bows.Forget();
            screen.mainScene.Children.Add(new ArrowEntity());
        }

        internal static void LeaveWorld()
        {
            All.Clear();
            Bows.Forget();
        }

        internal static void Add(FlyingArrow arrow)
        {
            if (All.Count >= Most)
            {
                int oldest = All.FindIndex(delegate(FlyingArrow a) { return a.Stuck; });
                All.RemoveAt(Math.Max(0, oldest));
            }
            if (arrow.Velocity.LengthSquared() > 0) arrow.Way = Vector3.Normalize(arrow.Velocity);
            All.Add(arrow);
        }

        internal static void Remove(FlyingArrow arrow) { All.Remove(arrow); }

        internal static void Update(float seconds)
        {
            // From the end, because arrows go away meanwhile.
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (i >= All.Count) continue;
                FlyingArrow a = All[i];
                a.Age += seconds;
                if (!(a.Stuck ? Rest(a, seconds) : Fly(a, seconds))) All.Remove(a);
            }
        }

        /// <summary>False when the arrow is gone.</summary>
        static bool Fly(FlyingArrow a, float seconds)
        {
            if (a.Age > FlySeconds || BlockTerrain.Instance == null || !BlockTerrain.Instance.IsTracerStillInWorld(a.Position)) return false;
            a.Shift *= Math.Max(0, 1 - 6 * seconds);
            a.Velocity.Y -= a.Gravity * seconds;
            Vector3 next = a.Position + a.Velocity * seconds;
            if (a.Velocity.LengthSquared() > 1f) a.Way = Vector3.Normalize(a.Velocity);
            Probe.Init(a.Position, next);
            IShootableEnemy enemy = null;
            if (a.Spent || EnemyManager.Instance == null) BlockTerrain.Instance.Trace(Probe);
            else enemy = EnemyManager.Instance.Trace(Probe, false);
            if (!Probe._collides) { a.Position = next; return true; }

            a.Position = Probe.GetIntersection();
            if (enemy != null) return HitEnemy(a, enemy);
            return HitBlock(a, Probe._worldIndex);
        }

        static bool HitEnemy(FlyingArrow a, IShootableEnemy enemy)
        {
            BaseZombie zombie = enemy as BaseZombie;
            bool lives = zombie == null || !zombie.IsDead;
            Hurt(enemy, a, a.Damage);
            if (zombie != null) Farm.Guard("Sound of an arrow", delegate { PlayAt("BulletHitHuman", a.Position); });
            Puff(zombie == null ? TracerManager._dragonFlashEffect : TracerManager._smokeEffect, a.Position);
            if (a.Kind == ArrowKind.Explosive) { Blast(a, enemy); return false; }
            if (a.Kind == ArrowKind.Plain && lives && Rng.NextDouble() < BreakChance) return false;
            // It drops off and lies on the ground below.
            a.Spent = true;
            a.Velocity = a.Way * -1.5f + Vector3.Up;
            a.Gravity = Bows.ArrowGravity;
            a.Position += a.Way * -0.1f;
            return true;
        }

        static bool HitBlock(FlyingArrow a, IntVector3 block)
        {
            if (a.Kind == ArrowKind.Explosive && !a.Spent)
            {
                Blast(a, null);
                BlockTypeEnum type = BlockTerrain.Instance.GetBlockWithChanges(block);
                if (type == BlockTypeEnum.TNT || type == BlockTypeEnum.C4)
                    DetonateExplosiveMessage.Send(CastleMinerZGame.Instance.MyNetworkGamer, block, true, type == BlockTypeEnum.TNT ? ExplosiveTypes.TNT : ExplosiveTypes.C4);
                return false;
            }
            if (!a.Spent) Farm.Guard("Sound of an arrow", delegate { PlayAt("BulletHitDirt", a.Position); });
            a.Spent = a.Stuck = true;
            a.Block = block;
            a.Velocity = a.Shift = Vector3.Zero;
            a.Age = a.SinceCheck = 0;
            return true;
        }

        static bool Rest(FlyingArrow a, float seconds)
        {
            if (a.Age > StuckSeconds) return false;
            a.SinceCheck += seconds;
            if (a.SinceCheck < CheckSeconds) return true;
            a.SinceCheck = 0;
            if (a.Age > PickUpAfter && TryPickUp(a)) return false;
            // Its block was dug up. In a part of the world that is not loaded everything looks empty, so there it stays.
            if (CropField.IsLoaded(a.Block) && !Probe.TestThisType(BlockTerrain.Instance.GetBlockWithChanges(a.Block)))
            {
                a.Stuck = false;
                a.Age = 0;
                a.Velocity = Vector3.Zero;
                a.Gravity = Bows.ArrowGravity;
            }
            return true;
        }

        static bool TryPickUp(FlyingArrow a)
        {
            Player player = CastleMinerZGame.Instance.LocalPlayer;
            if (a.Free || player == null || player.Dead || player.FinalSaveRegistered || Vector3.DistanceSquared(player.LocalPosition + Vector3.Up, a.Position) > PickUpReach * PickUpReach) return false;
            InventoryItem item = Gameplay.Make(Bows.ArrowId(a.Kind), 1);
            if (!player.PlayerInventory.CanAdd(item)) return false;
            // Out of the world first: whatever goes wrong now, there are never two.
            All.Remove(a);
            player.PlayerInventory.AddInventoryItem(item, false);
            Gameplay.Play("pickupitem");
            return true;
        }

        // ---- damage ----

        /// <summary>The game takes the damage from the class of the weapon, and counts the hit and the kill for it.</summary>
        static void Hurt(IShootableEnemy enemy, FlyingArrow a, float damage)
        {
            float normal = a.Bow.EnemyDamage;
            try
            {
                a.Bow.EnemyDamage = damage;
                enemy.TakeDamage(a.Position, a.Way, a.Bow, CastleMinerZGame.Instance.LocalPlayer.Gamer.Id);
            }
            finally { a.Bow.EnemyDamage = normal; }
        }

        /// <summary>Hurts the monsters around, not the player and not the blocks.</summary>
        static void Blast(FlyingArrow a, IShootableEnemy hit)
        {
            Vector3 middle = a.Position - a.Way * 0.2f;
            Farm.Guard("Explosion of an arrow", delegate { AddExplosionEffectsMessage.Send(CastleMinerZGame.Instance.MyNetworkGamer, IntVector3.FromVector3(middle)); });
            if (EnemyManager.Instance == null) return;
            // A copy, because a monster that dies may leave the list.
            foreach (BaseZombie enemy in new List<BaseZombie>((List<BaseZombie>)Enemies.GetValue(EnemyManager.Instance)))
            {
                if (ReferenceEquals(enemy, hit) || enemy.IsDead || !enemy.IsHittable) continue;
                Vector3 chest = enemy.WorldPosition + Vector3.Up;
                float far = Vector3.Distance(chest, middle);
                if (far > BlastReach) continue;
                Probe.Init(middle, chest);
                if (far > 0.1f) BlockTerrain.Instance.Trace(Probe);
                if (Probe._collides) continue;
                a.Position = chest;     // so that it never counts as a hit in the head
                Hurt(enemy, a, a.Damage * BlastDamage * (1 - 0.6f * far / BlastReach));
            }
            a.Position = middle;
        }

        static void Puff(ParticleEffect effect, Vector3 at)
        {
            Farm.Guard("Smoke of an arrow", delegate
            {
                if (effect == null || TracerManager.Instance == null || TracerManager.Instance.Scene == null) return;
                ParticleEmitter puff = effect.CreateEmitter(CastleMinerZGame.Instance);
                puff.Reset();
                puff.Emitting = true;
                TracerManager.Instance.Scene.Children.Add(puff);
                puff.LocalPosition = at;
                puff.DrawPriority = 900;
            });
        }

        // By reflection, like Gameplay.Play.
        static readonly MethodInfo PlaySound = AccessTools.Method(typeof(SoundManager), "PlayInstance", new Type[] { typeof(string), typeof(AudioEmitter) });

        static void PlayAt(string cue, Vector3 at)
        {
            AudioEmitter from = new AudioEmitter();
            from.Position = at;
            from.Up = Vector3.Up;
            from.Forward = Vector3.Forward;
            PlaySound.Invoke(SoundManager.Instance, new object[] { cue, from });
        }
    }

    /// <summary>Moves and draws the arrows as part of the world.</summary>
    sealed class ArrowEntity : Entity
    {
        const float FarthestDrawn = 90f;

        public ArrowEntity()
        {
            DrawPriority = 150;     // like the crops
            BlendState = BlendState.Opaque;
            DepthStencilState = DepthStencilState.Default;
            RasterizerState = RasterizerState.CullNone;
        }

        protected override void OnUpdate(GameTime gameTime)
        {
            base.OnUpdate(gameTime);
            if (CropField.Active) Move((float)Math.Min(0.1, gameTime.ElapsedGameTime.TotalSeconds));
        }

        static void Move(float seconds)
        {
            Farm.Guard("Drawing a bow", delegate { Bows.Tick(seconds); });
            if (Arrows.List.Count > 0) Farm.Guard("Moving arrows", delegate { Arrows.Update(seconds); });
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            if (Arrows.List.Count == 0 || CastleMinerZGame.Instance.DrawingReflection) return;
            DrawAll(device, view, projection);
        }

        static void DrawAll(GraphicsDevice device, Matrix view, Matrix projection)
        {
            Farm.Guard("Drawing arrows", delegate
            {
                BlockTerrain terrain = BlockTerrain.Instance;
                Vector3 eye = Matrix.Invert(view).Translation;
                Vector3 sun = terrain.SunlightColor.ToVector3() * 0.6f + terrain.AmbientSunColor.ToVector3(), torch = terrain.TorchColor.ToVector3();
                foreach (FlyingArrow a in Arrows.List)
                {
                    // The first moment is skipped: there it would fill the picture.
                    if (Vector3.DistanceSquared(eye, a.Position) > FarthestDrawn * FarthestDrawn || !a.Spent && a.Age < 0.03f) continue;
                    Vector2 light = Vector2.Max(Vector2.Zero, terrain.GetSimpleLightAtPoint(a.Position - a.Way * 0.4f));
                    HeldModels.Draw(device, BowShapes.Arrow(a.Kind), Bows.ArrowColors[(int)a.Kind], BowShapes.InWorld(a.Position + a.Shift, a.Way, a.Stuck), view, projection,
                        Vector3.Clamp(sun * light.X + torch * light.Y, new Vector3(0.08f), Vector3.One));
                }
            });
        }
    }
}

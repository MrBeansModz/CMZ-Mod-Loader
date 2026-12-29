using System;
using System.Collections.Generic;
using System.Reflection;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.UI;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>A tool that is swung like the game's pickaxe, with one of the game's tool models in the color of its tier.</summary>
    class SwungToolClass : CustomItemClass
    {
        /// <summary>The knife model already lies right in the hand. This makes it longer. 0 = held like a pickaxe.</summary>
        public float BladeScale;
        /// <summary>Our own model for the hand, instead of the game's.</summary>
        public HeldShape Shape;

        static readonly Vector3 KnifeGrip = new Vector3(0.012f, 0.112f, -0.003f);     // where the fist holds the knife model

        public double SwingSeconds { set { _coolDownTime = TimeSpan.FromSeconds(value); } }

        public SwungToolClass(int id, Model model, string name, string description, Color color, float damage)
            : base(id, model, name, description, 1, color)
        {
            _playerMode = PlayerMode.Pick;
            EnemyDamage = damage;
            EnemyDamageType = DamageType.BLADE;
        }

        public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
        {
            HeldShape shape = Shape ?? HeldModels.For((int)ID);
            if (shape != null && use != ItemUse.UI) return new HeldEntity(_model, use, attachedToLocalPlayer, shape, ToolColor);
            Entity entity = base.CreateEntity(use, attachedToLocalPlayer);
            if (use != ItemUse.Hand) return entity;
            if (BladeScale > 0)
            {
                entity.LocalRotation = Quaternion.Identity;
                entity.LocalPosition = KnifeGrip * (1 - BladeScale);     // the grip stays in the fist
                entity.LocalScale = new Vector3(BladeScale);
                return entity;
            }
            // The base class holds everything like a lump of ore. Tools stand up out of the fist.
            entity.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver4);
            entity.LocalPosition = new Vector3(0, 0.111f, 0);
            entity.LocalScale = Vector3.One;
            return entity;
        }
    }

    class CanClass : CustomItemClass
    {
        public CanClass(int id, Model model, string name, string description, Color color) : base(id, model, name, description, 1, color)
        {
            _playerMode = PlayerMode.Pick;     // otherwise the game turns the palm up, and the can lies on its side
        }

        public override Entity CreateEntity(ItemUse use, bool attachedToLocalPlayer)
        {
            return use == ItemUse.UI ? base.CreateEntity(use, attachedToLocalPlayer) : new HeldEntity(_model, use, attachedToLocalPlayer, HeldModels.Can, ToolColor);
        }
    }

    /// <summary>Watering cans make the crops around the one you look at grow while you hold left click. Scythes
    /// harvest everything ripe around it with one right click, and hit several monsters at once.</summary>
    public static class Tools
    {
        public static void Register(CastleMinerZGame game)
        {
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model"), pick = game.Content.Load<Model>(@"Props\Tools\PickAxe\Model");
            for (int i = 0; i < Farm.AllTiers; i++)
            {
                int tier = i, wide = Farm.ToolReach[i] * 2 + 1;
                CustomItemClass can = new CanClass(Farm.FirstCanId + tier, lump, Farm.TierNames[tier] + " Watering Can",
                    "Hold left click on a crop to grow " + wide + "x" + wide + " crops faster. Left click in the air: waters by itself.", Farm.TierColors[tier]);
                can.Icon = Art.Cans[tier];
                can.Reusable = true;
                can.OnUse = delegate(InGameHUD hud) { return Gameplay.UseCan(hud, tier); };
                CustomItems.Register(can);

                SwungToolClass scythe = new SwungToolClass(Farm.FirstScytheId + tier, pick, Farm.TierNames[tier] + " Scythe",
                    "Right click a crop to harvest " + wide + "x" + wide + ". Hits every monster nearby.", Farm.TierColors[tier], Farm.ScytheDamage[tier]);
                scythe.Icon = Art.Scythes[tier];
                scythe.Shape = HeldModels.Scythe;
                CustomItems.Register(scythe);
            }
            RegisterEssenceTools(game, pick);
        }

        static readonly string[] Uses =
        {
            "Digs stone and ore like {0} pickaxe, but faster. Never wears out.",
            "Digs dirt, sand and snow, and removes TNT and C4. Never wears out.",
            "Chops wood and leaves. Never wears out.",
            "Does {1} damage. Never wears out."
        };
        static readonly string[] Likes = { "an iron", "a gold", "a diamond", "a diamond", "a bloodstone", "a bloodstone" };

        static void RegisterEssenceTools(CastleMinerZGame game, Model pick)
        {
            Model[] models = { pick, game.Content.Load<Model>(@"Props\Tools\Spade\Model"), game.Content.Load<Model>(@"Props\Tools\Axe\Model"),
                game.Content.Load<Model>(@"Props\Weapons\Conventional\Knife\Model") };
            for (int kind = 0; kind < Farm.ToolKinds.Length; kind++)
                for (int tier = 0; tier < Farm.AllTiers; tier++)
                {
                    float damage = Farm.ToolDamage[kind][tier];
                    SwungToolClass tool = new SwungToolClass(Id(kind, tier), models[kind], Farm.TierNames[tier] + " " + Farm.ToolKinds[kind],
                        string.Format(Uses[kind], Likes[tier], damage), Farm.TierColors[tier], damage);
                    tool.Icon = Art.EssenceTools[kind][tier];
                    if (kind < Farm.ToolsLike.Length)
                    {
                        tool.DigsLike = Farm.ToolsLike[kind][tier];
                        tool.DigSpeed = Farm.ToolSpeed[tier];
                        tool.SwingSeconds = Farm.DigSwing[tier];
                    }
                    else tool.BladeScale = 1.6f;
                    CustomItems.Register(tool);
                }
        }

        public static int Id(int kind, int tier) { return tier == Farm.AwakenedTier ? Farm.FirstAwakenedToolId + kind : Farm.FirstToolId + kind * Farm.BasicTiers + tier; }

        /// <summary>What kind of essence tool an item is, as in Farm.ToolKinds. False if it is none.</summary>
        public static bool Find(int id, out int kind, out int tier)
        {
            kind = id - Farm.FirstAwakenedToolId;
            tier = Farm.AwakenedTier;
            if (kind >= 0 && kind < Farm.ToolKinds.Length) return true;
            int n = id - Farm.FirstToolId;
            kind = n / Farm.BasicTiers;
            tier = n % Farm.BasicTiers;
            return n >= 0 && kind < Farm.ToolKinds.Length;
        }

        /// <summary>The tier index of a held scythe, or -1.</summary>
        public static int ScytheTier(InventoryItem item)
        {
            int tier = item == null ? -1 : (int)item.ItemClass.ID - Farm.FirstScytheId;
            return tier >= 0 && tier < Farm.AllTiers ? tier : -1;
        }

        static readonly FieldInfo Enemies = AccessTools.Field(typeof(EnemyManager), "_enemies");

        /// <summary>The game has just hit one monster. A scythe or an augment also hits the others close to it, a spear all in its line. Each of them once.</summary>
        static void Sweep(InGameHUD hud, InventoryItem tool)
        {
            int tier = ScytheTier(tool), spear = Spears.TierOf(tool);
            CastleMinerZGame game = CastleMinerZGame.Instance;
            float reach = Math.Max(tier < 0 ? 0 : Farm.ScytheSweep[tier], Augments.SweepReach[Augments.Level(AugmentKind.Sweep)]);
            if (reach <= 0 && spear < 0 || EnemyManager.Instance == null || game.LocalPlayer == null || !game.LocalPlayer.ValidGamer) return;

            Vector3 middle = hud.ConstructionProbe.GetIntersection(), way = Vector3.Normalize(hud.ConstructionProbe._end - hud.ConstructionProbe._start);
            Vector3 eye = hud.ConstructionProbe._start, end = spear < 0 ? eye : Spears.LineEnd(eye, way, spear);
            // A copy, because a monster that dies may leave the list.
            foreach (BaseZombie enemy in new List<BaseZombie>((List<BaseZombie>)Enemies.GetValue(EnemyManager.Instance)))
            {
                if (ReferenceEquals(enemy, hud.ConstructionProbe.EnemyHit) || enemy.IsDead || !enemy.IsHittable) continue;
                Vector3 chest = enemy.WorldPosition + Vector3.Up;
                Vector3? pierced = spear < 0 ? null : Spears.Pierces(enemy, eye, end);
                if (pierced == null && Vector3.DistanceSquared(chest, middle) > reach * reach) continue;
                enemy.TakeDamage(pierced ?? chest, way, tool.ItemClass, game.LocalPlayer.Gamer.Id);
            }
        }

        [HarmonyPatch(typeof(InGameHUD), "Melee")]
        static class SweepPatch
        {
            static void Postfix(InGameHUD __instance, InventoryItem tool)
            {
                Farm.Guard("Sweep", delegate { Sweep(__instance, tool); });
            }
        }
    }
}

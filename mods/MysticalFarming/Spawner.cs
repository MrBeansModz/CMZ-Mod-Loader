using System;
using System.Collections.Generic;
using System.Reflection;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>What is made of Soulium Ingots: a spawner, a ward against monsters and a charm. The numbers are in save files.</summary>
    public static class SoulGear
    {
        public const int SpawnerId = 1530, WardId = 1531, CharmId = 1532, IngotId = 1533;
        public const double CharmInferium = 0.20, CharmEssence = 0.15;     // more Inferium, and essence of the monster itself

        internal static readonly SoulSpawner Spawner = new SoulSpawner();
        internal static readonly MonsterWard Ward = new MonsterWard();
        internal static Texture2D Skin, Light;
        static Texture2D _spawner, _ward, _charm, _ingot;

        /// <summary>Before Art.Build.</summary>
        public static void Prepare()
        {
            Art.Paint(IconPainter.SouliumSpawner, delegate(Texture2D t) { _spawner = t; });
            Art.Paint(IconPainter.MonsterWard, delegate(Texture2D t) { _ward = t; });
            Art.Paint(IconPainter.SoulCharm, delegate(Texture2D t) { _charm = t; });
            Art.Paint(delegate { return IconPainter.Ingot(Farm.SoulColor); }, delegate(Texture2D t) { _ingot = t; });
            Art.PaintExact(IconPainter.DeviceSkin, delegate(Texture2D t) { Skin = t; });
            Art.Paint(delegate { Color[] white = new Color[64]; for (int i = 0; i < white.Length; i++) white[i] = Color.White; return white; }, delegate(Texture2D t) { Light = t; });
        }

        public static void Register(CastleMinerZGame game)
        {
            Devices.Add(Spawner);
            Devices.Add(Ward);
            Model lump = game.Content.Load<Model>(@"Props\Items\Ore\Model");
            FarmItems.Add(game.Content.Load<Model>(@"Props\Items\Bars\Model"), IngotId, "Soulium Ingot", "Makes the Soulium Spawner, the Monster Ward and the Soul Charm.", Farm.SoulColor, _ingot, null);
            FarmItems.Add(lump, SpawnerId, Spawner.Name, "Left click a block. Turns monster essence into living monsters.", Farm.SoulColor, _spawner,
                delegate(InGameHUD hud) { return Place(hud, Spawner); });
            FarmItems.Add(lump, WardId, Ward.Name, "Left click a block. Burns Soulium Dust and keeps monsters " + MonsterWard.Range + " blocks away.", Farm.SoulColor, _ward,
                delegate(InGameHUD hud) { return Place(hud, Ward); });
            CustomItemClass charm = new CustomItemClass(CharmId, lump, "Soul Charm", "Carry it: monsters you kill leave more essence, sometimes their own.", 1, Farm.SoulColor);
            charm.Icon = _charm;
            CustomItems.Register(charm);
        }

        public static void RegisterRecipes()
        {
            Make(IngotId, FarmRecipes.Of(Farm.SouliumDustId, 2), FarmRecipes.Of(Farm.ShardId, 1), FarmRecipes.Of(InventoryItemIDs.Iron, 1));
            Make(SpawnerId, FarmRecipes.Of(IngotId, 4), FarmRecipes.Of(Farm.FirstIngotId + 3, 2), FarmRecipes.Of(InventoryItemIDs.Iron, 12));
            Make(WardId, FarmRecipes.Of(IngotId, 3), FarmRecipes.Of(Farm.FirstIngotId + 2, 2), FarmRecipes.Of(InventoryItemIDs.Gold, 4), FarmRecipes.Of(InventoryItemIDs.RockBlock, 16));
            Make(CharmId, FarmRecipes.Of(IngotId, 2), FarmRecipes.Of(Souls.JarId(SoulKind.Zombie), 1), FarmRecipes.Of(Souls.JarId(SoulKind.Skeleton), 1), FarmRecipes.Of(InventoryItemIDs.Gold, 4));
        }

        static void Make(int id, params InventoryItem[] cost) { FarmRecipes.AddTo("Machines", "Souls", id, 1, cost); }

        internal static bool Place(InGameHUD hud, DeviceKind kind)
        {
            if (Gameplay.FarmingIsOff()) return false;
            ConstructionProbeClass probe = hud.ConstructionProbe;
            if (!probe._collides || probe.HitZombie || probe.HitPlayer) return false;
            IntVector3 at = probe._worldIndex;
            // Not under a plant, and not where its model would be inside another block.
            if (CropField.Get(at) != null || CropField.GetBoost(at) != null || CropField.GetCrux(at) != null || CropField.FarmlandTier(at) >= 0) return false;
            if (BlockTerrain.Instance.GetBlockWithChanges(new IntVector3(at.X, at.Y + 1, at.Z)) != BlockTypeEnum.Empty) return false;
            if (!Devices.TryPlace(hud, kind)) return false;
            Gameplay.Play("Place");
            return true;
        }

        internal static bool CanSitOn(BlockTypeEnum block)
        {
            switch (block)
            {
                case BlockTypeEnum.IronWall: case BlockTypeEnum.CopperWall: case BlockTypeEnum.GoldenWall: case BlockTypeEnum.DiamondWall:
                case BlockTypeEnum.Rock: case BlockTypeEnum.Wood: case BlockTypeEnum.Log: case BlockTypeEnum.BloodStone: case BlockTypeEnum.SpaceRock:
                case BlockTypeEnum.Dirt: case BlockTypeEnum.Grass: case BlockTypeEnum.Sand: case BlockTypeEnum.Snow: return true;
                default: return false;
            }
        }

        // ---- clicks ----

        internal const int MostInside = 128;
        const int SecondClick = 500;        // milliseconds
        static Device _clicked;
        static int _clickedAt;

        internal static int Held(InGameHUD hud) { return hud.ActiveInventoryItem == null ? (int)InventoryItemIDs.BareHands : (int)hud.ActiveInventoryItem.ItemClass.ID; }

        /// <summary>While the game writes its files, a click waits, so that the device and the inventory end up in the same save.</summary>
        internal static void WhenSaved(InGameHUD hud, Device d, Action click)
        {
            Devices.WhenSaved(delegate { if (Devices.At(d.At) == d && !hud.LocalPlayer.FinalSaveRegistered) click(); });
        }

        /// <summary>Moves as many of the held items as there is room for from the player's hand into the device.</summary>
        internal static bool Fill(InGameHUD hud, Device d, int place)
        {
            InventoryItem held = hud.ActiveInventoryItem;
            int count = Math.Min(held.StackCount, MostInside - d.Data[place]);
            if (count <= 0) { Console.WriteLine("It is full."); return false; }
            // Really taken away even where the game gives endless items, because they can be taken out again.
            if (!hud.PlayerInventory.Consume(held, count, true)) return false;
            d.Data[place] += count;
            Devices.Changed();
            Gameplay.Play("Place");
            return true;
        }

        /// <summary>The bare hand: one click switches it on or off, a second one right after takes out what is inside.</summary>
        internal static void HandClick(InGameHUD hud, Device d, int place, int offPlace, int id)
        {
            bool second = ReferenceEquals(_clicked, d) && unchecked(Environment.TickCount - _clickedAt) < SecondClick;
            _clicked = second ? null : d;
            _clickedAt = Environment.TickCount;
            if (second && d.Data[place] > 0)
            {
                // Make the items first: if that fails, they stay inside.
                InventoryItem items = Gameplay.Make(id, d.Data[place]);
                d.Data[place] = 0;
                Devices.Changed();
                hud.PlayerInventory.AddInventoryItem(items, false);     // drops it at the player's feet if there is no room
            }
            else
            {
                d.Data[offPlace] = 1 - d.Data[offPlace];
                Devices.Changed();
            }
            Gameplay.Play("Click");
        }

        internal static string HandHint(int inside)
        {
            InGameHUD hud = InGameHUD.Instance;
            return hud == null || Held(hud) != (int)InventoryItemIDs.BareHands ? "" : inside > 0 ? " (right-click: on/off, twice: take out)" : " (right-click: on/off)";
        }

        // ---- monsters ----

        static readonly FieldInfo EnemyList = AccessTools.Field(typeof(EnemyManager), "_enemies");
        static readonly FieldInfo SurfaceCount = AccessTools.Field(typeof(EnemyManager), "_localSurfaceEnemyCount"), CaveCount = AccessTools.Field(typeof(EnemyManager), "_localCaveEnemyCount"),
            AlienCount = AccessTools.Field(typeof(EnemyManager), "_localAlienCount");

        internal static List<BaseZombie> Monsters { get { return (List<BaseZombie>)EnemyList.GetValue(EnemyManager.Instance); } }

        static void Count(FieldInfo field, int change) { field.SetValue(EnemyManager.Instance, (int)field.GetValue(EnemyManager.Instance) + change); }

        /// <summary>The game counts every monster made this way as one of the surface, but takes those of caves and Hell
        /// off its cave count when they are gone. Without this, no more would come by themselves after a while.</summary>
        internal static void FixCountAfterSpawn(EnemyType type)
        {
            if (type.EType == EnemyTypeEnum.ALIEN || type.FoundIn == EnemyType.FoundInEnum.ABOVEGROUND) return;
            Count(SurfaceCount, -1);
            Count(CaveCount, 1);
        }

        /// <summary>For a monster that was announced but never made: the same as EnemyManager.RemoveZombie counts.</summary>
        internal static void CountAsGone(EnemyType type)
        {
            Count(type.EType == EnemyTypeEnum.ALIEN ? AlienCount : type.FoundIn == EnemyType.FoundInEnum.ABOVEGROUND ? SurfaceCount : CaveCount, -1);
        }

        static readonly Random Rng = new Random();

        [HarmonyPatch(typeof(BaseZombie), "CreatePickup")]
        static class CharmPatch
        {
            static void Postfix(BaseZombie __instance)
            {
                if (!CropField.Active) return;
                Farm.Guard("Soul Charm", delegate
                {
                    InGameHUD hud = InGameHUD.Instance;
                    if (hud == null || hud.PlayerInventory.CountItems(InventoryItem.GetClass((InventoryItemIDs)CharmId)) == 0) return;
                    Vector3 place = __instance.LocalPosition + Vector3.Up;
                    if (Rng.NextDouble() < CharmInferium) Gameplay.DropAt(Gameplay.Make(Farm.FirstTierEssenceId, 1), place);
                    if (Rng.NextDouble() < CharmEssence) Gameplay.DropAt(Gameplay.Make(SoulSpawner.EssenceOf(Souls.KindOf(__instance.EType)).EssenceId, 1), place);
                });
            }
        }

        /// <summary>Monsters that would come by themselves near a burning ward do not come at all.</summary>
        [HarmonyPatch(typeof(EnemyManager), "HandleSpawnEnemyMessage")]
        static class WardPatch
        {
            static bool Prefix(SpawnEnemyMessage msg)
            {
                if (!Devices.Active) return true;
                bool stop = false;
                Farm.Guard("Monster Ward", delegate
                {
                    // Those of the game's own spawner blocks and of ours are wanted.
                    if (msg.SpawnerPosition != Vector3.Zero || msg.SpawnValue == SoulSpawner.Mark || !MonsterWard.Covers(msg.SpawnPosition)) return;
                    CountAsGone(EnemyType.GetEnemyType(msg.EnemyTypeID));
                    stop = true;
                });
                return !stop;
            }
        }
    }

    /// <summary>A shape of a device, ready to be drawn many times.</summary>
    sealed class GearShape
    {
        readonly DevicePart _part = new DevicePart();
        readonly bool _glows;

        internal GearShape(string key, Mesh near, Mesh far, Color? tint, bool glows)
        {
            _part.Key = "souls/" + key;
            _part.Glows = _glows = glows;
            _part.Build = delegate(bool isFar)
            {
                Mesh m = isFar ? far : near;
                return m == null ? new VertexPositionColorTexture[0] : tint == null ? m.Corners : m.Tinted(tint.Value);
            };
        }

        /// <summary>Always the same part, only moved, because this runs in every frame: use it before the next call.</summary>
        internal DevicePart At(Matrix place)
        {
            _part.Texture = _glows ? SoulGear.Light : SoulGear.Skin;
            _part.Place = place;
            _part.Tint = Vector3.One;
            _part.Adds = false;
            return _part;
        }
    }

    /// <summary>A cage with a soul flame. Each essence of a monster crop inside becomes one monster of that kind.</summary>
    public sealed class SoulSpawner : DeviceKind
    {
        internal const int Mark = 1530;             // in the SpawnValue of our monsters, which the game only uses for its own spawner blocks
        const int KindAt = 0, CountAt = 1, OffAt = 2;
        const float PlayerRange = 20, CrowdRange = 16, PlayerRoom = 2;
        const int MostNear = 5, MostInWorld = 40;   // the game stops its own at 50
        const double SpawnSeconds = 6, RetrySeconds = 1;
        const int SpawnReach = 4, ReachDown = 3, ReachUp = 3;

        static readonly Random Rng = new Random();
        static double _lastSpawn = -1;

        sealed class Run
        {
            public double Wait = 3, Flared = -9;
            public string Problem;
        }

        public override int Number { get { return 20; } }
        public override int ItemId { get { return SoulGear.SpawnerId; } }
        public override string Name { get { return "Soulium Spawner"; } }
        public override int DataSize { get { return 3; } }      // kind of soul + 1, essence, 1 = switched off
        public override bool CanSitOn(BlockTypeEnum block) { return SoulGear.CanSitOn(block); }

        internal static CropDef EssenceOf(SoulKind soul) { return Array.Find(Farm.Crops, delegate(CropDef c) { return c.Soul == soul; }); }

        /// <summary>The monster crop with this essence, or null.</summary>
        internal static CropDef CropOf(int item) { return Array.Find(Farm.Crops, delegate(CropDef c) { return c.Soul != null && c.EssenceId == item; }); }

        static CropDef Inside(Device d) { return d.Data[CountAt] > 0 && d.Data[KindAt] >= 1 && d.Data[KindAt] <= 4 ? EssenceOf((SoulKind)(d.Data[KindAt] - 1)) : null; }
        static bool IsOn(Device d) { return d.Data[OffAt] == 0; }
        static Run RunOf(Device d) { return (Run)(d.Memo ?? (d.Memo = new Run())); }

        public override string Text(Device d)
        {
            CropDef c = Inside(d);
            string text = c == null ? Name + ": empty, right-click with monster essence" : c.Name + " Spawner: " + d.Data[CountAt] + " essence, "
                + (!IsOn(d) ? "off" : "on" + (RunOf(d).Problem == null ? "" : ", " + RunOf(d).Problem));
            return c == null ? text : text + SoulGear.HandHint(d.Data[CountAt]);
        }

        public override IEnumerable<KeyValuePair<int, int>> Contents(Device d)
        {
            CropDef c = Inside(d);
            if (c != null) yield return new KeyValuePair<int, int>(c.EssenceId, d.Data[CountAt]);
        }

        public override bool RightClick(InGameHUD hud, Device d)
        {
            int id = SoulGear.Held(hud);
            if (CropOf(id) == null && id != (int)InventoryItemIDs.BareHands) return false;
            SoulGear.WhenSaved(hud, d, delegate { Click(hud, d); });
            return true;
        }

        bool Click(InGameHUD hud, Device d)
        {
            int held = SoulGear.Held(hud);
            CropDef c = CropOf(held), inside = Inside(d);
            if (c != null)
            {
                if (inside != null && inside != c) { Console.WriteLine("There is " + inside.Name + " Essence inside. Take it out first."); return true; }
                if (!SoulGear.Fill(hud, d, CountAt)) return true;
                d.Data[KindAt] = (int)c.Soul.Value + 1;
                if (inside == null) { d.Data[OffAt] = 0; RunOf(d).Wait = 3; }
                return true;
            }
            if (held != (int)InventoryItemIDs.BareHands) return false;
            if (inside == null) return true;
            SoulGear.HandClick(hud, d, CountAt, OffAt, inside.EssenceId);
            // Time for a second click before the first monster comes.
            RunOf(d).Wait = Math.Max(RunOf(d).Wait, 1.5);
            RunOf(d).Problem = null;
            return true;
        }

        public override void Tick(Device d, double seconds)
        {
            CropDef c = Inside(d);
            if (c == null || !IsOn(d)) return;
            Run run = RunOf(d);
            if ((run.Wait -= seconds) > 0) return;
            run.Wait = RetrySeconds;
            run.Problem = null;

            Player player = CastleMinerZGame.Instance.LocalPlayer;
            if (EnemyManager.Instance == null || EnemyType.Types == null || player == null || !player.ValidGamer || player.Dead || player.FinalSaveRegistered) return;
            Vector3 middle = IntVector3.ToVector3(d.At) + new Vector3(0.5f);
            if (Vector3.DistanceSquared(middle, player.WorldPosition) > PlayerRange * PlayerRange) return;
            // A new monster only joins the game's list some frames later, so two spawners never act at the same time.
            if (Math.Abs(Devices.Time - _lastSpawn) < RetrySeconds) return;

            int near = 0, all = 0;
            foreach (BaseZombie z in SoulGear.Monsters)
            {
                all++;
                if (!z.IsDead && Vector3.DistanceSquared(z.WorldPosition, middle) < CrowdRange * CrowdRange) near++;
            }
            if (near >= MostNear || all >= MostInWorld) { run.Problem = "enough monsters around"; return; }

            SoulKind soul = c.Soul.Value;
            Vector3 feet = player.WorldPosition;
            List<IntVector3> free = FreeGround(d.At, soul == SoulKind.Demon ? 3 : 2, delegate(IntVector3 p)
            {
                // What is not loaded counts as a wall.
                return CropField.IsLoaded(p) ? BlockTerrain.Instance.GetBlockWithChanges(p) : BlockTypeEnum.Bedrock;
            });
            free.RemoveAll(delegate(IntVector3 p)
            {
                IntVector3 ground = new IntVector3(p.X, p.Y - 1, p.Z);
                return Vector3.DistanceSquared(Middle(p), feet) < PlayerRoom * PlayerRoom || CropField.Get(ground) != null || Devices.At(ground) != null;
            });
            if (free.Count == 0) { run.Problem = "no free ground beside it"; return; }

            feet.Y = 0;
            EnemyTypeEnum kind = Choose(soul, feet.Length(), Rng);
            EnemyManager.Instance.SpawnEnemy(Middle(free[Rng.Next(free.Count)]), kind, Vector3.Zero, Mark);
            d.Data[CountAt]--;
            Devices.Changed();      // the player keeps what the monster drops
            run.Wait = SpawnSeconds;
            run.Flared = _lastSpawn = Devices.Time;
            SoulGear.FixCountAfterSpawn(EnemyType.GetEnemyType(kind));
        }

        static Vector3 Middle(IntVector3 cell) { return IntVector3.ToVector3(cell) + new Vector3(0.5f, 0.1f, 0.5f); }

        /// <summary>As in the game, stronger ones come farther from the middle of the world. Never a boss.</summary>
        internal static EnemyTypeEnum Choose(SoulKind soul, float distance, Random rng)
        {
            switch (soul)
            {
                case SoulKind.Zombie: return Choose(EnemyTypeEnum.ZOMBIE_0_0, EnemyTypeEnum.ZOMBIE_2_4, distance / 189, rng);
                case SoulKind.Skeleton: return rng.Next(4) == 0 ? Choose(EnemyTypeEnum.ARCHER_0_0, EnemyTypeEnum.ARCHER_1_2, distance / 425, rng)
                    : Choose(EnemyTypeEnum.SKEL_0_0, EnemyTypeEnum.SKEL_AXES_1_2, distance / 142, rng);
                case SoulKind.Demon: return EnemyTypeEnum.FELGUARD;
                default: return EnemyTypeEnum.ALIEN;
            }
        }

        static EnemyTypeEnum Choose(EnemyTypeEnum first, EnemyTypeEnum last, float step, Random rng)
        {
            return first + Math.Max(0, (int)Math.Min(last - first, step) - rng.Next(3));
        }

        static readonly IntVector3[] Ways = { new IntVector3(1, 0, 0), new IntVector3(-1, 0, 0), new IntVector3(0, 0, 1), new IntVector3(0, 0, -1), new IntVector3(0, 1, 0), new IntVector3(0, -1, 0) };

        /// <summary>Cells with solid ground and enough room above, that air connects with the spawner: never behind a wall or a closed door.</summary>
        internal static List<IntVector3> FreeGround(IntVector3 at, int height, Func<IntVector3, BlockTypeEnum> block)
        {
            HashSet<IntVector3> seen = new HashSet<IntVector3>();
            Queue<IntVector3> open = new Queue<IntVector3>();
            List<IntVector3> found = new List<IntVector3>();
            seen.Add(at);
            open.Enqueue(at);
            IntVector3 top = new IntVector3(at.X, at.Y + 1, at.Z);
            while (open.Count > 0)
            {
                IntVector3 p = open.Dequeue();
                foreach (IntVector3 way in Ways)
                {
                    IntVector3 q = IntVector3.Add(p, way);
                    if (Math.Abs(q.X - at.X) > SpawnReach || Math.Abs(q.Z - at.Z) > SpawnReach || q.Y < at.Y - ReachDown || q.Y > at.Y + ReachUp || !seen.Add(q)) continue;
                    if (block(q) != BlockTypeEnum.Empty) continue;
                    open.Enqueue(q);
                    if (q.Equals(top) || !IsGround(block(new IntVector3(q.X, q.Y - 1, q.Z)))) continue;
                    bool room = true;
                    for (int i = 1; i < height && room; i++) room = block(new IntVector3(q.X, q.Y + i, q.Z)) == BlockTypeEnum.Empty;
                    if (room) found.Add(q);
                }
            }
            return found;
        }

        static bool IsGround(BlockTypeEnum block)
        {
            return block != BlockTypeEnum.SurfaceLava && block != BlockTypeEnum.DeepLava && BlockType.GetType(block).BlockPlayer && !BlockType.IsDoor(block);
        }

        // ---- looks ----

        static readonly Color Out = new Color(46, 40, 58);
        static readonly GearShape Cage = new GearShape("cage", SpawnerModels.SpawnerCage, SpawnerModels.SpawnerCageFar, null, false),
            DarkRunes = new GearShape("runes", SpawnerModels.SpawnerRunes, SpawnerModels.SpawnerRunesFar, Out, false);
        static readonly GearShape[] Runes = new GearShape[4], Core = new GearShape[4], Tongues = new GearShape[4], Wisps = new GearShape[4], Ember = new GearShape[4];

        static SoulSpawner()
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = EssenceOf((SoulKind)i).Color.ToVector3();
                Color bright = new Color(c / Math.Max(c.X, Math.Max(c.Y, c.Z)));
                Runes[i] = new GearShape("runes" + i, SpawnerModels.SpawnerRunes, SpawnerModels.SpawnerRunesFar, bright, true);
                Tongues[i] = new GearShape("tongues" + i, SpawnerModels.FlameTongues, SpawnerModels.FlameTonguesFar, bright, true);
                Wisps[i] = new GearShape("wisps" + i, SpawnerModels.FlameWisps, null, Color.Lerp(bright, Color.White, 0.35f), true);
                Core[i] = new GearShape("core" + i, SpawnerModels.FlameCore, SpawnerModels.FlameCore, Color.Lerp(bright, Color.White, 0.7f), true);
                Ember[i] = new GearShape("ember" + i, SpawnerModels.FlameCore, SpawnerModels.FlameCore, Color.Lerp(bright, Out, 0.55f), true);
            }
        }

        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            yield return Cage.At(Matrix.Identity);
            CropDef c = Inside(d);
            if (c == null) { yield return DarkRunes.At(Matrix.Identity); yield break; }

            int i = d.Data[KindAt] - 1;
            // Not all in step.
            double t = time + (d.At.X * 7 + d.At.Z * 13 & 63) * 0.37;
            float bob = (float)Math.Sin(t * 1.7) * 0.025f;
            if (!IsOn(d))
            {
                yield return DarkRunes.At(Matrix.Identity);
                yield return Ember[i].At(Turn(t, 0.4) * Matrix.CreateScale(0.6f) * Matrix.CreateTranslation(0, 1.36f + bob * 0.5f, 0));
                yield break;
            }
            // The flame leaps up when a monster comes.
            double since = time - RunOf(d).Flared;
            float leap = since >= 0 && since < 0.8 ? (float)Math.Sin(since / 0.8 * Math.PI) * 0.35f : 0;
            float breath = 1 + 0.05f * (float)Math.Sin(t * 4.3) + 0.03f * (float)Math.Sin(t * 7.1);
            Matrix up = Matrix.CreateTranslation(0, 1.42f + bob + leap * 0.12f, 0);
            yield return Runes[i].At(Matrix.Identity);
            yield return Core[i].At(Turn(t, -2.6) * Matrix.CreateScale(1.05f, 1.05f * (breath + leap), 1.05f) * up);
            yield return Tongues[i].At(Turn(t, 1.7) * Matrix.CreateScale(1.1f, 1.1f * (2 - breath + leap), 1.1f) * up);
            yield return Wisps[i].At(Turn(t, 2.9) * Matrix.CreateTranslation(0, 1.42f - 2 * bob, 0));
        }

        /// <summary>Around the vertical. Speed is in radians for each second.</summary>
        internal static Matrix Turn(double time, double speed) { return Matrix.CreateRotationY((float)(time * speed % (2 * Math.PI))); }
    }

    /// <summary>While it burns Soulium Dust, no monster appears or stays near it, except those of spawners.</summary>
    public sealed class MonsterWard : DeviceKind
    {
        internal const int Range = 20;
        const int DustAt = 0, LeftAt = 1, OffAt = 2;
        const int BurnMilliseconds = 15 * 60 * 1000;

        public override int Number { get { return 21; } }
        public override int ItemId { get { return SoulGear.WardId; } }
        public override string Name { get { return "Monster Ward"; } }
        public override int DataSize { get { return 3; } }      // dust, milliseconds left of the dust that burns, 1 = switched off
        public override bool CanSitOn(BlockTypeEnum block) { return SoulGear.CanSitOn(block); }

        internal static bool Burns(Device d) { return d.Data[OffAt] == 0 && (d.Data[LeftAt] > 0 || d.Data[DustAt] > 0); }

        /// <summary>Is this place kept free of monsters?</summary>
        internal static bool Covers(Vector3 place)
        {
            foreach (Device d in Devices.All)
                if (d.Kind == SoulGear.Ward && d.BadChecks == 0 && Burns(d) && InRange(d, place)) return true;
            return false;
        }

        static bool InRange(Device d, Vector3 place) { return Vector3.DistanceSquared(IntVector3.ToVector3(d.At) + new Vector3(0.5f), place) < Range * Range; }

        public override string Text(Device d)
        {
            bool fuel = d.Data[LeftAt] > 0 || d.Data[DustAt] > 0;
            if (!fuel) return Name + ": right-click with Soulium Dust to light it";
            int minutes = (int)Math.Ceiling((d.Data[LeftAt] + (double)d.Data[DustAt] * BurnMilliseconds) / 60000);
            return Name + ": " + (d.Data[OffAt] != 0 ? "off" : "on") + ", " + d.Data[DustAt] + " dust, " + minutes + " min" + SoulGear.HandHint(d.Data[DustAt]);
        }

        public override IEnumerable<KeyValuePair<int, int>> Contents(Device d)
        {
            if (d.Data[DustAt] > 0) yield return new KeyValuePair<int, int>(Farm.SouliumDustId, d.Data[DustAt]);
        }

        public override bool RightClick(InGameHUD hud, Device d)
        {
            int id = SoulGear.Held(hud);
            if (id != Farm.SouliumDustId && id != (int)InventoryItemIDs.BareHands) return false;
            SoulGear.WhenSaved(hud, d, delegate { Click(hud, d); });
            return true;
        }

        bool Click(InGameHUD hud, Device d)
        {
            int held = SoulGear.Held(hud);
            if (held == Farm.SouliumDustId)
            {
                bool dead = d.Data[LeftAt] <= 0 && d.Data[DustAt] <= 0;
                if (SoulGear.Fill(hud, d, DustAt) && dead) d.Data[OffAt] = 0;
                return true;
            }
            if (held != (int)InventoryItemIDs.BareHands) return false;
            if (d.Data[DustAt] > 0 || d.Data[LeftAt] > 0) SoulGear.HandClick(hud, d, DustAt, OffAt, Farm.SouliumDustId);
            return true;
        }

        public override void Tick(Device d, double seconds)
        {
            if (!Burns(d)) return;
            if (d.Data[LeftAt] <= 0)
            {
                d.Data[DustAt]--;
                d.Data[LeftAt] = BurnMilliseconds;
            }
            d.Data[LeftAt] = Math.Max(0, d.Data[LeftAt] - (int)Math.Round(seconds * 1000));
            if (EnemyManager.Instance == null) return;
            foreach (BaseZombie z in SoulGear.Monsters)
                if (z.SpawnSource == null && z.SpawnValue != SoulSpawner.Mark && !z.IsDead && InRange(d, z.WorldPosition)) z.GiveUp();
        }

        // ---- looks ----

        static readonly Color Bright = new Color(206, 130, 255), Out = new Color(74, 60, 96);
        static readonly GearShape Stand = new GearShape("ward", SpawnerModels.Ward, SpawnerModels.WardFar, null, false),
            Ring = new GearShape("ring", SpawnerModels.WardRing, SpawnerModels.WardRingFar, null, false), SmallRing = new GearShape("small ring", SpawnerModels.WardRingSmall, null, null, false),
            Runes = new GearShape("ward runes", SpawnerModels.WardRunes, null, Bright, true), DarkRunes = new GearShape("ward runes off", SpawnerModels.WardRunes, null, Out, false),
            Crystal = new GearShape("crystal", SpawnerModels.WardCrystal, SpawnerModels.WardCrystal, Bright, true), DarkCrystal = new GearShape("crystal off", SpawnerModels.WardCrystal, SpawnerModels.WardCrystal, Out, false),
            Shards = new GearShape("shards", SpawnerModels.WardShards, null, new Color(228, 190, 255), true);

        public override IEnumerable<DevicePart> Parts(Device d, double time)
        {
            double t = time + (d.At.X * 7 + d.At.Z * 13 & 63) * 0.37;
            yield return Stand.At(Matrix.Identity);
            if (!Burns(d))
            {
                // Everything has sunk down and rests on the stand.
                yield return DarkRunes.At(Matrix.Identity);
                yield return DarkCrystal.At(Matrix.CreateTranslation(0, 1.63f, 0));
                yield return Ring.At(Matrix.CreateRotationX(0.12f) * Matrix.CreateTranslation(0, 1.55f, 0));
                yield return SmallRing.At(Matrix.CreateRotationZ(-0.10f) * Matrix.CreateTranslation(0, 1.50f, 0));
                yield break;
            }
            Matrix up = Matrix.CreateTranslation(0, 1.72f + 0.03f * (float)Math.Sin(t * 1.5), 0);
            yield return Runes.At(Matrix.Identity);
            yield return Crystal.At(SoulSpawner.Turn(t, 0.9) * Matrix.CreateScale(1 + 0.04f * (float)Math.Sin(t * 3)) * up);
            yield return Ring.At(SoulSpawner.Turn(t, 0.5) * Matrix.CreateRotationX(0.5f) * SoulSpawner.Turn(t, 0.8) * up);
            yield return SmallRing.At(Matrix.CreateRotationZ((float)(t * 1.1 % MathHelper.TwoPi)) * SoulSpawner.Turn(t, -0.6) * up);
            yield return Shards.At(SoulSpawner.Turn(t, -1.6) * up);
        }
    }
}

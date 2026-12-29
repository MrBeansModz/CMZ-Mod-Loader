using System;
using System.Collections.Generic;
using System.Reflection;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.AI;
using DNA.CastleMinerZ.Inventory;
using DNA.CastleMinerZ.Net;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.UI;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace CMZLoader
{
    public sealed class BlockEvent
    {
        public IntVector3 Position;
        public BlockTypeEnum Block;
        /// <summary>What the player had in the hand.</summary>
        public InventoryItem Item;
    }

    public sealed class MonsterEvent
    {
        public Vector3 Position;
        public EnemyTypeEnum Kind;
        /// <summary>True if this player killed it, not somebody else in the world.</summary>
        public bool ByMe;
    }

    public sealed class DragonEvent
    {
        public Vector3 Position;
        public DragonTypeEnum Kind;
        public bool ByMe;
    }

    public sealed class CraftEvent { public Recipe Recipe; }

    /// <summary>
    /// What happens in the game: Api.Events.BlockDug += OnDug. They come on the game's own thread. An error in a mod's method is
    /// written to the log and goes no further. After three errors that method is not called any more.
    /// </summary>
    public sealed class ModEvents
    {
        /// <summary>This player has dug up a block. It is still there while this runs.</summary>
        public event Action<BlockEvent> BlockDug;
        /// <summary>This player has placed a block.</summary>
        public event Action<BlockEvent> BlockPlaced;
        /// <summary>A monster has died.</summary>
        public event Action<MonsterEvent> MonsterKilled;
        /// <summary>A dragon has died.</summary>
        public event Action<DragonEvent> DragonKilled;
        /// <summary>This player has crafted something. With Shift it comes once for each.</summary>
        public event Action<CraftEvent> Crafted;
        /// <summary>This player has died.</summary>
        public event Action PlayerDied;
        public event Action WorldEntered;
        public event Action WorldLeft;

        readonly ModInfo _mod;
        readonly Dictionary<Delegate, int> _errors = new Dictionary<Delegate, int>();

        internal ModEvents(ModInfo mod) { _mod = mod; }

        internal void Clear()
        {
            BlockDug = null; BlockPlaced = null; MonsterKilled = null; DragonKilled = null; Crafted = null;
            PlayerDied = null; WorldEntered = null; WorldLeft = null;
        }

        void Call(string what, Delegate all, Action<Delegate> call)
        {
            if (all == null) return;
            foreach (Delegate one in all.GetInvocationList())
            {
                int errors;
                _errors.TryGetValue(one, out errors);
                if (errors >= 3) continue;
                try { call(one); }
                catch (Exception ex)
                {
                    _errors[one] = ++errors;
                    Log.Error(_mod.Name + " failed in " + what + (errors >= 3 ? " for the third time. This method is not called any more" : ""), ex);
                }
            }
        }

        delegate Delegate Pick(ModEvents events);

        static void Raise(string what, Pick pick, Action<Delegate> call)
        {
            foreach (ModApi api in ModApi.Running) api.Events.Call(what, pick(api.Events), call);
        }

        static void Raise<T>(string what, Pick pick, T e) { Raise(what, pick, delegate(Delegate d) { ((Action<T>)d)(e); }); }
        static void Raise(string what, Pick pick) { Raise(what, pick, delegate(Delegate d) { ((Action)d)(); }); }

        internal static void RaiseWorld(bool entered)
        {
            if (entered) Raise("WorldEntered", delegate(ModEvents m) { return m.WorldEntered; });
            else Raise("WorldLeft", delegate(ModEvents m) { return m.WorldLeft; });
        }

        // ---- where they come from ----

        /// <summary>The loader patches each place once, however many mods listen. A place that this version of the game does not have only costs its own event.</summary>
        internal static void Install()
        {
            Harmony harmony = new Harmony("cmzloader.events");
            Patch(harmony, "BlockDug", typeof(CastleMinerZPlayerStats), "DugBlock", null, "AfterDug");
            Patch(harmony, "BlockPlaced", typeof(InGameHUD), "Build", null, "AfterBuild");
            Patch(harmony, "MonsterKilled", typeof(EnemyManager), "HandleKillEnemyMessage", "BeforeKill", "AfterKill");
            Patch(harmony, "DragonKilled", typeof(EnemyManager), "HandleKillDragonMessage", "BeforeDragon", "AfterDragon");
            Patch(harmony, "Crafted", typeof(PlayerInventory), "Craft", null, "AfterCraft");
            Patch(harmony, "PlayerDied", typeof(InGameHUD), "KillPlayer", null, "AfterDeath");
        }

        static void Patch(Harmony harmony, string what, Type type, string method, string before, string after)
        {
            try
            {
                MethodInfo m = AccessTools.Method(type, method);
                if (m == null) throw new MissingMethodException(type.Name, method);
                harmony.Patch(m, before == null ? null : new HarmonyMethod(typeof(ModEvents), before), new HarmonyMethod(typeof(ModEvents), after));
            }
            catch (Exception ex) { Log.Error("The event " + what + " does not work with this version of the game", ex); }
        }

        static void AfterDug(BlockTypeEnum __0)
        {
            BlockTypeEnum block = __0;
            ModApi.Try("Event BlockDug", delegate
            {
                InGameHUD hud = InGameHUD.Instance;
                if (hud == null) return;
                Raise("BlockDug", delegate(ModEvents m) { return m.BlockDug; }, new BlockEvent { Position = hud.ConstructionProbe._worldIndex, Block = block, Item = hud.ActiveInventoryItem });
            });
        }

        static void AfterBuild(InGameHUD __instance, BlockInventoryItem __0, bool __1, IntVector3 __result)
        {
            if (__1 || __0 == null || __result == IntVector3.Zero) return;
            ModApi.Try("Event BlockPlaced", delegate
            {
                Raise("BlockPlaced", delegate(ModEvents m) { return m.BlockPlaced; }, new BlockEvent { Position = __result, Block = __0.BlockTypeID, Item = __0 });
            });
        }

        static void BeforeKill(KillEnemyMessage __0, List<BaseZombie> ____enemies, out BaseZombie __state)
        {
            __state = null;
            foreach (BaseZombie z in ____enemies)
                if (!z.IsDead && z.EnemyID == __0.EnemyID && z.Target != null && z.Target.Gamer != null && z.Target.Gamer.Id == __0.TargetID) { __state = z; return; }
        }

        static void AfterKill(KillEnemyMessage __0, BaseZombie __state)
        {
            if (__state == null || !__state.IsDead) return;
            ModApi.Try("Event MonsterKilled", delegate
            {
                Raise("MonsterKilled", delegate(ModEvents m) { return m.MonsterKilled; },
                    new MonsterEvent { Position = __state.WorldPosition, Kind = __state.EType.EType, ByMe = CastleMinerZGame.Instance.IsLocalPlayerId(__0.KillerID) });
            });
        }

        static void BeforeDragon(DragonClientEntity ____dragonClient, out DragonClientEntity __state)
        {
            __state = ____dragonClient != null && !____dragonClient.Dead ? ____dragonClient : null;
        }

        static void AfterDragon(KillDragonMessage __0, DragonClientEntity __state)
        {
            if (__state == null || !__state.Dead) return;
            ModApi.Try("Event DragonKilled", delegate
            {
                Raise("DragonKilled", delegate(ModEvents m) { return m.DragonKilled; },
                    new DragonEvent { Position = __state.WorldPosition, Kind = __state.EType.EType, ByMe = CastleMinerZGame.Instance.IsLocalPlayerId(__0.KillerID) });
            });
        }

        static void AfterCraft(Recipe __0)
        {
            ModApi.Try("Event Crafted", delegate { Raise("Crafted", delegate(ModEvents m) { return m.Crafted; }, new CraftEvent { Recipe = __0 }); });
        }

        static void AfterDeath() { ModApi.Try("Event PlayerDied", delegate { Raise("PlayerDied", delegate(ModEvents m) { return m.PlayerDied; }); }); }
    }
}

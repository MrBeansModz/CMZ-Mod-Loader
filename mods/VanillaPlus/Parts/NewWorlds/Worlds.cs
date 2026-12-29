using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using CMZLoader;
using DNA;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.Terrain.WorldBuilders;
using DNA.CastleMinerZ.UI;
using HarmonyLib;

namespace NewWorlds
{
    /// <summary>
    /// Decides which worlds get the new land. The mark is the world's terrain version, a number in world.info that the game
    /// saves, sends to friends and otherwise ignores. Worlds without the mark are never touched.
    /// </summary>
    static class Worlds
    {
        static readonly ConditionalWeakTable<WorldBuilder, Recipe> Lands = new ConditionalWeakTable<WorldBuilder, Recipe>();
        static readonly object Gate = new object();
        static bool _failed;

        /// <summary>False: worlds created from now on get the game's own land.</summary>
        public static bool ForNewWorlds;

        public static bool Has(WorldInfo world) { return world != null && Recipe.Knows((int)world._terrainVersion); }

        /// <summary>The land of the world that is loaded now, or null for a normal one.</summary>
        public static Recipe Current(BlockTerrain terrain)
        {
            Recipe land;
            return terrain._worldBuilder != null && Lands.TryGetValue(terrain._worldBuilder, out land) ? land : null;
        }

        static Recipe For(WorldBuilder builder, WorldInfo world)
        {
            Recipe land;
            if (Lands.TryGetValue(builder, out land)) return land;
            // Several threads ask at the same moment. Building must wait until every noise table is final.
            lock (Gate)
            {
                if (Lands.TryGetValue(builder, out land)) return land;
                land = Recipe.Make(world);
                Lands.Add(builder, land);
                return land;
            }
        }

        /// <summary>
        /// Swaps the land at the point where the game asks for a chunk. WorldInfo.GetBuilder would be the more obvious place,
        /// but the game has already used it by the time mods load, and may have a copy of it built into its caller.
        /// </summary>
        [HarmonyPatch]
        static class BuildPatch
        {
            static MethodBase TargetMethod()
            {
                return AccessTools.Method(AccessTools.TypeByName("DNA.CastleMinerZ.Terrain.WorldBuilders.CastleMinerZBuilder"), "BuildWorldChunk");
            }

            static bool Prefix(WorldBuilder __instance, WorldInfo ___WorldInfo, BlockTerrain terrain, IntVector3 minLoc)
            {
                if (!Has(___WorldInfo)) return true;
                try
                {
                    For(__instance, ___WorldInfo).Build(terrain, minLoc);
                }
                catch (Exception ex)
                {
                    // No fallback to the game's land: it would bury or cut off what players built here.
                    if (!_failed) Log.Error("New Worlds could not build a part of the land", ex);
                    _failed = true;
                    throw;
                }
                return false;
            }
        }

        /// <summary>The game prepares the next new world while the menu is showing, so mark it from the beginning.</summary>
        [HarmonyPatch(typeof(WorldInfo), "MakeNew")]
        static class NewWorldPatch
        {
            static void Postfix(WorldInfo __instance)
            {
                if (ForNewWorlds) __instance._terrainVersion = (WorldTypeIDs)Recipe.Newest;
            }
        }

        /// <summary>The game's method sets every new world back to its own land and only then starts it.</summary>
        [HarmonyPatch(typeof(FrontEndScreen), "startWorld")]
        static class StartPatch
        {
            static bool Prefix(FrontEndScreen __instance, bool ____localGame)
            {
                CastleMinerZGame game = CastleMinerZGame.Instance;
                // After a hosting error the saved world that was chosen is still the current one. Starting it as a new world
                // would give it other land for good. A new world has no owner yet.
                if (game.CurrentWorld.OwnerGamerTag != null) game.BeginLoadTerrain(null, true);
                // The endurance modes keep the land they are balanced for.
                if (!ForNewWorlds || game.GameMode == GameModeTypes.Endurance || game.GameMode == GameModeTypes.DragonEndurance)
                {
                    // Now, because the game first saves the world and then changes the number.
                    if ((int)game.CurrentWorld._terrainVersion != 1)
                    {
                        game.CurrentWorld._terrainVersion = (WorldTypeIDs)1;
                        game.BeginLoadTerrain(game.CurrentWorld, true);
                    }
                    return true;
                }

                WorldInfo world = game.CurrentWorld;
                bool prepared = (int)world._terrainVersion == Recipe.Newest;
                world._terrainVersion = (WorldTypeIDs)Recipe.Newest;
                __instance.WorldManager.TakeOwnership(world);
                // The first world of a session was prepared before mods were loaded.
                if (!prepared) game.BeginLoadTerrain(world, true);
                AccessTools.Method(typeof(FrontEndScreen), "HostGame", new[] { typeof(bool) }).Invoke(__instance, new object[] { ____localGame });
                Log.Info("Started a world with the new land, seed " + world.Seed);
                return false;
            }
        }
    }
}

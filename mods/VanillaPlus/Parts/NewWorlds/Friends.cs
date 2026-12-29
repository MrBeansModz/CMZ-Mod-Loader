using System;
using System.Collections.Generic;
using System.IO;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Net;
using DNA.IO;
using DNA.Net;
using DNA.Net.GamerServices;
using HarmonyLib;

namespace NewWorlds
{
    /// <summary>
    /// Online, every player's game builds the land by itself. A player without this mod would get the game's own land and stand
    /// inside hills, so the host turns them away. Players with the mod say so when they ask for the world.
    /// </summary>
    static class Friends
    {
        static readonly byte[] Mark = { 0x4E, 0x57, 0x4C, 0x44 };
        /// <summary>The newest recipe that each player's mod knows.</summary>
        static readonly Dictionary<byte, int> Ready = new Dictionary<byte, int>();

        /// <summary>
        /// Adds the mark behind the request. A message ends with a checksum, the XOR of its bytes. This one is only its number, so
        /// writing that number again makes a game without the mod see a complete message there, and it never looks at the rest.
        /// </summary>
        [HarmonyPatch(typeof(RequestWorldInfoMessage), "SendData")]
        static class AskPatch
        {
            static void Postfix(RequestWorldInfoMessage __instance, BinaryWriter writer)
            {
                writer.Write(__instance.MessageID);
                writer.Write(Mark);
                // Hosts with version 0.1 to 0.3 look only at the first number, and want exactly this one.
                writer.Write(Recipe.First);
                writer.Write(Mark);
                writer.Write(Recipe.Newest);
            }
        }

        [HarmonyPatch(typeof(RequestWorldInfoMessage), "RecieveData")]
        static class AskedPatch
        {
            static void Postfix(RequestWorldInfoMessage __instance, BinaryReader reader)
            {
                try
                {
                    if (__instance.Sender == null) return;
                    byte id = __instance.Sender.Id;
                    Ready.Remove(id);
                    int newest = TakeMark(reader);
                    if (newest > 0) Ready[id] = newest;
                }
                catch (Exception ex) { Log.Error("Could not tell whether a player has New Worlds", ex); }
            }
        }

        /// <summary>
        /// Only peeks, because the game must still find its checksum. The buffer is reused and keeps old bytes, so the mark is
        /// wiped: it must not count for the next player.
        /// </summary>
        internal static int TakeMark(BinaryReader reader)
        {
            ChecksumStream<byte> stream = reader.BaseStream as ChecksumStream<byte>;
            MemoryStream memory = stream == null ? null : stream.BaseStream as MemoryStream;
            if (memory == null) return 0;
            long back = memory.Position;
            byte[] found = new byte[1 + 2 * (Mark.Length + 4)];
            int got = memory.Read(found, 0, found.Length), newest = 0, first = Number(found, 1, got);
            if (first == Recipe.First) newest = Math.Max(first, Number(found, 1 + Mark.Length + 4, got));
            if (newest > 0)
            {
                memory.Position = back + 1;
                memory.Write(new byte[got - 1], 0, got - 1);
            }
            memory.Position = back;
            return newest;
        }

        /// <summary>The number behind a mark, or 0 if there is no mark.</summary>
        static int Number(byte[] bytes, int at, int length)
        {
            if (at + Mark.Length + 4 > length) return 0;
            for (int i = 0; i < Mark.Length; i++) if (bytes[at + i] != Mark[i]) return 0;
            return BitConverter.ToInt32(bytes, at + Mark.Length);
        }

        [HarmonyPatch(typeof(CastleMinerZGame), "_processRequestWorldInfoMessage")]
        static class AnswerPatch
        {
            static bool Prefix(CastleMinerZGame __instance, Message message, LocalNetworkGamer localGamer, bool isEcho)
            {
                if (!localGamer.IsHost || isEcho || !Worlds.Has(__instance.CurrentWorld)) return true;
                int knows;
                if (Ready.TryGetValue(message.Sender.Id, out knows) && knows >= (int)__instance.CurrentWorld._terrainVersion) return true;
                string name = message.Sender.Gamertag;
                KickMessage.Send(localGamer, message.Sender, false);
                Log.Info("Turned away a player without New Worlds, or with an older version of it");
                NewWorldsMod.Say(name + " could not join: this world needs " + (knows > 0 ? "a newer version of " : "") + "the New Worlds mod");
                return false;
            }
        }

        /// <summary>A world from a newer version of this mod. Building it wrongly would be worse than not entering.</summary>
        [HarmonyPatch(typeof(CastleMinerZGame), "_processWorldInfoMessage")]
        static class WorldPatch
        {
            static void Postfix(Message message)
            {
                int version = (int)((WorldInfoMessage)message).WorldInfo._terrainVersion;
                if (version != 1 && !Recipe.Knows(version)) Log.Warn("The host's world uses land version " + version + ", which this version of New Worlds does not know. Update the mod.");
            }
        }
    }
}

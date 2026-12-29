using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using DNA.CastleMinerZ;
using Microsoft.Xna.Framework.Graphics;

namespace CMZLoader
{
    /// <summary>Text in the message area of the game. Only this player sees it. Can be used from any thread.</summary>
    public sealed class ModMessages
    {
        readonly ModInfo _mod;
        readonly HashSet<string> _shown = new HashSet<string>();
        int _world;

        internal ModMessages(ModInfo mod) { _mod = mod; }

        /// <summary>Shows a line. The same line again within two seconds is left out.</summary>
        public void Show(string text) { Queue(text); }

        /// <summary>Shows a line only the first time in a world, for hints.</summary>
        public void ShowOnce(string text)
        {
            lock (_shown)
            {
                if (_world != _worlds) { _shown.Clear(); _world = _worlds; }
                if (!_shown.Add(text)) return;
            }
            Queue(text);
        }

        /// <summary>Writes a line to Logs\loader.log.</summary>
        public void Log(string text) { CMZLoader.Log.Info("[" + _mod.Id + "] " + text); }

        /// <summary>Writes an error to Logs\loader.log.</summary>
        public void Error(string text, Exception ex) { CMZLoader.Log.Error("[" + _mod.Id + "] " + text, ex); }

        // ---- the loader's side ----

        static readonly Queue<string> Lines = new Queue<string>();
        static readonly Dictionary<string, long> Recent = new Dictionary<string, long>();
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static volatile int _worlds;

        internal static void NewWorld() { _worlds++; }

        internal static void Queue(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (Lines)
            {
                long now = Clock.ElapsedMilliseconds, last;
                if (Recent.TryGetValue(text, out last) && now - last < 2000) return;
                if (Recent.Count > 200) Recent.Clear();
                Recent[text] = now;
                if (Lines.Count < 50) Lines.Enqueue(text);
            }
        }

        internal static void Flush()
        {
            while (true)
            {
                string text;
                lock (Lines)
                {
                    if (Lines.Count == 0) return;
                    text = Lines.Dequeue();
                }
                CastleMinerZGame game = CastleMinerZGame.Instance;
                Console.WriteLine(Printable(text, game == null ? null : game._consoleFont));
            }
        }

        /// <summary>The game stops with an error when it draws a letter that its font does not have.</summary>
        internal static string Printable(string text, SpriteFont font)
        {
            if (font == null || font.DefaultCharacter != null) return text;
            StringBuilder s = new StringBuilder(text.Length);
            foreach (char c in text) s.Append(c == '\n' || c == '\r' || font.Characters.Contains(c) ? c : '?');
            return s.ToString();
        }
    }
}

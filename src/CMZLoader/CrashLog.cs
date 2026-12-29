using System;
using System.Reflection;
using HarmonyLib;

namespace CMZLoader
{
    /// <summary>
    /// The game catches its own crashes and hands them to its crash reporter, so they never surface as
    /// unhandled. This writes them to the loader's log instead of sending them to the game's developers.
    /// Like Bootstrap, this class must not mention a game type.
    /// </summary>
    static class CrashLog
    {
        // What the game's reporter passes along when the error ends the game. The others are survivable.
        const string FromMain = "IssueReporter.ReportCrash", Unhandled = "AppDomain.UnhandledException";

        static readonly object Gate = new object();
        static string _last;

        /// <summary>Every report goes through SafeReport, whichever way the error was caught.</summary>
        internal static void Install(Type reporter)
        {
            try
            {
                MethodInfo report = AccessTools.Method(reporter, "SafeReport", new Type[] { typeof(Exception), typeof(string) });
                if (report == null) throw new MissingMethodException("This game version reports crashes differently.");
                new Harmony("cmzloader.crashlog").Patch(report, new HarmonyMethod(typeof(CrashLog), "BeforeReport"));
            }
            catch (Exception ex)
            {
                Log.Error("Crashes that the game catches itself will not be in this log", ex);
            }
        }

        static bool BeforeReport(Exception __0, string __1)
        {
            Write(__0, __1 == FromMain || __1 == Unhandled);
            return false;
        }

        internal static void Write(Exception ex, bool fatal)
        {
            try
            {
                if (fatal) AppDomain.CurrentDomain.SetData(LoaderInfo.CrashedKey, true);
                string text = ex == null ? "No details were given." : ex.ToString();
                lock (Gate)
                {
                    // The same error can arrive twice, or once per frame.
                    if (text == _last) return;
                    _last = text;
                }
                Log.Error((fatal ? "The game crashed" : "The game caught an error") + Environment.NewLine + text, null);
            }
            catch (Exception) { /* nothing is left to report it to */ }
        }
    }
}

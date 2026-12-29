using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace CMZLoader
{
    /// <summary>
    /// Entry point used by the launcher. Runs inside the game's AppDomain, before the game's Main.
    /// Nothing in this class may mention a game type: those can only load once the resolver is in place.
    /// </summary>
    public class Bootstrap : MarshalByRefObject
    {
        static string _loaderDir;

        public void Install(string loaderDir)
        {
            _loaderDir = loaderDir;
            Log.Open(Path.Combine(Path.Combine(loaderDir, "Logs"), "loader.log"));
            Log.Info("CMZ Mod Loader " + LoaderInfo.Version);
            MemoryInfo.LogAtStart();

            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                CrashLog.Write(e.ExceptionObject as Exception, true);
            };

            Thread t = new Thread(KeepCrashReportsLocal);
            t.IsBackground = true;
            t.Start();

            // Application.Idle is per-thread. The first idle fires on the game thread,
            // after the game object is initialized and just before its first frame.
            Application.Idle += FirstIdle;
        }

        static void FirstIdle(object sender, EventArgs e)
        {
            Application.Idle -= FirstIdle;
            try
            {
                StartRuntime();
            }
            catch (Exception ex)
            {
                Log.Error("Could not attach to the game, so it is running without mods", ex);
            }
        }

        // Separate method so game types are not resolved until it is called.
        static void StartRuntime()
        {
            Runtime.Attach(Path.Combine(_loaderDir, "Mods"));
        }

        static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string name = new AssemblyName(args.Name).Name;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                if (string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase))
                    return a;
            return null;
        }

        /// <summary>
        /// The game sends crash reports to its developers. A modded crash is not their bug, so
        /// mark the report client as already created; it stays null and nothing is sent.
        /// </summary>
        static void KeepCrashReportsLocal()
        {
            try
            {
                FieldInfo ev = typeof(AppDomain).GetField("_unhandledException", BindingFlags.Instance | BindingFlags.NonPublic);
                if (ev == null) { Log.Warn("Could not turn off the game's crash reporting."); return; }

                for (int i = 0; i < 6000; i++)
                {
                    Delegate d = ev.GetValue(AppDomain.CurrentDomain) as Delegate;
                    if (d != null)
                    {
                        foreach (Delegate h in d.GetInvocationList())
                        {
                            if (h.Target == null || h.Target.GetType().Name != "BacktraceIssueReporter") continue;
                            FieldInfo f = h.Target.GetType().GetField("_clientCreated", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                            if (f == null) { Log.Warn("Could not turn off the game's crash reporting."); return; }
                            f.SetValue(h.Target, true);
                            CrashLog.Install(h.Target.GetType());
                            Log.Info("Crash reports to the game's developers are off for this modded session.");
                            return;
                        }
                    }
                    Thread.Sleep(5);
                }
                Log.Warn("Could not find the game's crash reporter.");
            }
            catch (Exception ex)
            {
                Log.Error("Could not turn off the game's crash reporting", ex);
            }
        }
    }
}

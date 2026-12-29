using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CMZLoader;
using Microsoft.Win32;

[assembly: AssemblyTitle("CMZ Mod Launcher")]
[assembly: AssemblyVersion("0.6.1.0")]

namespace CMZLauncher
{
    static class Program
    {
        public const string AppId = "253430";
        // An environment variable, not an argument: the game parses the command line itself.
        const string PlayVar = "CMZ_LAUNCHER_PLAY";
        const string LauncherVar = "CMZ_LAUNCHER_PID";
        const string WaitVar = "CMZ_LAUNCHER_WAIT";

        /// <summary>The game closed because the player asked to reload the mods.</summary>
        public const int RestartCode = 4242;
        /// <summary>The game crashed, and its log says why.</summary>
        public const int CrashCode = 4243;

        public static readonly string BaseDir = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string ModsDir = Path.Combine(BaseDir, "Mods");
        public static readonly string LogFile = Path.Combine(Path.Combine(BaseDir, "Logs"), "loader.log");
        static readonly string SettingsFile = Path.Combine(BaseDir, "gamepath.txt");

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetDllDirectory(string path);

        [STAThread]
        static int Main()
        {
            string gameDir = Environment.GetEnvironmentVariable(PlayVar);
            if (!string.IsNullOrEmpty(gameDir)) return HostGame(gameDir);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        /// <summary>Starts a second copy of this program that becomes the game.</summary>
        public static Process StartModded(string gameDir)
        {
            return StartGame(gameDir, OwnId(), 0);
        }

        static int OwnId()
        {
            using (Process me = Process.GetCurrentProcess()) return me.Id;
        }

        static Process StartGame(string gameDir, int launcherId, int waitForId)
        {
            ProcessStartInfo psi = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location);
            psi.UseShellExecute = false;
            psi.WorkingDirectory = gameDir;
            psi.EnvironmentVariables[PlayVar] = gameDir;
            psi.EnvironmentVariables[LauncherVar] = launcherId.ToString();
            psi.EnvironmentVariables[WaitVar] = waitForId.ToString();
            psi.EnvironmentVariables["SteamAppId"] = AppId;
            psi.EnvironmentVariables["SteamGameId"] = AppId;
            return Process.Start(psi);
        }

        /// <summary>The copy of this program whose ID is in the variable, or null if it is no longer running.</summary>
        static Process FromVariable(string name)
        {
            int id;
            if (!int.TryParse(Environment.GetEnvironmentVariable(name), out id) || id == 0) return null;
            try
            {
                Process p = Process.GetProcessById(id);
                using (Process me = Process.GetCurrentProcess())
                    if (p.ProcessName == me.ProcessName) return p;   // Windows reuses IDs
            }
            catch (ArgumentException) { /* it is not running any more */ }
            return null;
        }

        /// <summary>Lets the launcher start the game again, or does it here if the launcher was closed.</summary>
        static int Restart(string gameDir)
        {
            if (FromVariable(LauncherVar) != null) return RestartCode;
            StartGame(gameDir, 0, OwnId());
            return 0;
        }

        /// <summary>The launcher shows the crash, or this does if the launcher was closed.</summary>
        static int Crashed()
        {
            if (FromVariable(LauncherVar) == null)
                MessageBox.Show("The game crashed. The reason is in this file:\n\n" + LogFile, "CMZ Mod Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return CrashCode;
        }

        /// <summary>
        /// Runs the game's own Main in an AppDomain rooted at the game folder, so it finds its files
        /// as usual. The game folder is only read.
        /// </summary>
        static int HostGame(string gameDir)
        {
            try
            {
                // The game that asked for this restart still has the log and Steam open until it is gone.
                Process previous = FromVariable(WaitVar);
                if (previous != null) previous.WaitForExit(20000);

                Incoming.Install(ModsDir);      // the launcher does this too, but it may be closed when the game starts itself again
                Directory.SetCurrentDirectory(gameDir);
                SetDllDirectory(gameDir);

                AppDomainSetup setup = new AppDomainSetup();
                setup.ApplicationBase = gameDir;
                setup.ApplicationName = "CastleMinerZ";
                AppDomain domain = AppDomain.CreateDomain("CastleMinerZ", null, setup);

                Bootstrap boot = (Bootstrap)domain.CreateInstanceFromAndUnwrap(typeof(Bootstrap).Assembly.Location, typeof(Bootstrap).FullName);
                boot.Install(BaseDir);
                int code = domain.ExecuteAssemblyByName("CastleMinerZ", new string[0]);
                if (domain.GetData(LoaderInfo.CrashedKey) != null) return Crashed();
                return domain.GetData(LoaderInfo.RestartKey) != null ? Restart(gameDir) : code;
            }
            catch (Exception ex)
            {
                MessageBox.Show("The modded game could not start.\n\n" + ex, "CMZ Mod Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        public static bool IsGameDir(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "CastleMinerZ.exe")) && File.Exists(Path.Combine(dir, "DNA.Common.dll"));
        }

        public static void SaveGameDir(string dir)
        {
            File.WriteAllText(SettingsFile, dir);
        }

        public static string FindGameDir()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    string saved = File.ReadAllText(SettingsFile).Trim();
                    if (IsGameDir(saved)) return saved;
                }

                string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (steam == null) return null;

                List<string> libraries = new List<string>();
                libraries.Add(steam.Replace('/', '\\'));
                string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));

                foreach (string lib in libraries)
                {
                    string dir = Path.Combine(lib, @"steamapps\common\CastleMiner Z");
                    if (IsGameDir(dir)) return dir;
                }
            }
            catch (Exception) { /* fall through: the user can pick the folder */ }
            return null;
        }
    }
}

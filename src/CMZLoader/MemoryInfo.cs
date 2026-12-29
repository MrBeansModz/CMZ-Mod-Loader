using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CMZLoader
{
    /// <summary>
    /// The game is 32-bit. It may use 4 GB when the launcher's exe is marked large address aware, which
    /// build.ps1 does, and only 2 GB when it is not.
    /// </summary>
    static class MemoryInfo
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, FreePhysical, TotalPageFile, FreePageFile, TotalVirtual, FreeVirtual, FreeExtended;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        internal static void LogAtStart()
        {
            try
            {
                MemoryStatus s = new MemoryStatus();
                s.Length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
                if (!GlobalMemoryStatusEx(ref s)) throw new Win32Exception();

                long used;
                using (Process me = Process.GetCurrentProcess()) used = me.PrivateMemorySize64;
                bool large = s.TotalVirtual > 0x80000000UL;
                string text = "Large address aware: " + (large ? "on" : "off") + ". The game can use up to " + Mb(s.TotalVirtual)
                    + " MB, with " + Mb(s.FreeVirtual) + " MB free. Private bytes: " + Mb((ulong)used) + " MB.";
                if (large) Log.Info(text);
                else Log.Warn(text + " It may run out of memory. Build the launcher again with build.ps1.");
            }
            catch (Exception ex)
            {
                Log.Error("Could not read how much memory the game can use", ex);
            }
        }

        static ulong Mb(ulong bytes) { return bytes / (1024 * 1024); }
    }
}

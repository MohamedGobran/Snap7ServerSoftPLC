using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace SnapServerSoftPLC.Diagnostics
{
    /// <summary>
    /// One running copy per app folder (F015). The folder holds plc_config.db, the logs and the window
    /// layout, so two copies from the same folder would fight over them. Copies in different folders
    /// (different configurations and ports) may run side by side.
    /// </summary>
    internal static class SingleInstance
    {
        private static Mutex? mutex;

        /// <summary>True when this process is the only one for its folder. The lock is held until exit.</summary>
        public static bool TryAcquire()
        {
            string folder = AppPaths.AppDirectory.TrimEnd('\\', '/').ToLowerInvariant();
            string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)))[..16];
            try
            {
                mutex = new Mutex(initiallyOwned: true, name: $"Local\\Snap7SoftPLC-{hash}", out bool createdNew);
                if (createdNew)
                    return true;

                // The name exists. If the owner died without releasing it, we inherit it.
                try
                {
                    if (mutex.WaitOne(0))
                        return true;
                }
                catch (AbandonedMutexException)
                {
                    return true;
                }

                mutex.Dispose();
                mutex = null;
                return false;
            }
            catch
            {
                return true; // never block startup because the lock itself failed
            }
        }

        /// <summary>Brings the other running copy (same exe) to the front, restoring it if minimized. Never throws.</summary>
        public static bool ActivateExisting()
        {
            try
            {
                using var self = Process.GetCurrentProcess();
                string? path = self.MainModule?.FileName;
                foreach (var other in Process.GetProcessesByName(self.ProcessName))
                {
                    using (other)
                    {
                        if (other.Id == self.Id || other.MainWindowHandle == IntPtr.Zero)
                            continue;
                        string? otherPath = null;
                        try { otherPath = other.MainModule?.FileName; } catch { /* not ours to inspect */ }
                        if (path != null && !string.Equals(path, otherPath, StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (IsIconic(other.MainWindowHandle))
                            ShowWindow(other.MainWindowHandle, SW_RESTORE);
                        SetForegroundWindow(other.MainWindowHandle);
                        return true;
                    }
                }
            }
            catch
            {
                // nothing to activate
            }
            return false;
        }

        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);
    }
}

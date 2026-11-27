using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Logging;

namespace SnapServerSoftPLC.Diagnostics
{
    /// <summary>
    /// Where the app keeps its files. Everything lives next to the exe (F001 D1, F002 D4),
    /// never relative to the current working folder.
    /// </summary>
    internal static class AppPaths
    {
        public const string DatabaseFileName = "plc_config.db";
        private const string LogFolderName = "logs";

        public static string AppDirectory { get; } = AppContext.BaseDirectory;

        /// <summary>True when the exe folder was not writable and logs went to %LOCALAPPDATA%.</summary>
        public static bool LogDirectoryIsFallback { get; private set; }

        /// <summary>
        /// Returns a writable log folder: <c>&lt;exe folder&gt;\logs</c>, or
        /// <c>%LOCALAPPDATA%\Snap7SoftPLC\logs</c> if that cannot be written (e.g. Program Files).
        /// </summary>
        public static string ResolveLogDirectory()
        {
            string preferred = Path.Combine(AppDirectory, LogFolderName);
            if (IsWritableDirectory(preferred))
                return preferred;

            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Snap7SoftPLC", LogFolderName);
            Directory.CreateDirectory(fallback);
            LogDirectoryIsFallback = true;
            return fallback;
        }

        /// <summary>
        /// Resolves <c>plc_config.db</c> against the exe folder. A database that exists only in the
        /// working folder (where older versions looked) is still used, so no configuration is orphaned.
        /// </summary>
        public static string ResolveDatabasePath(ILogger log)
        {
            string appDb = Path.Combine(AppDirectory, DatabaseFileName);
            string workingDb = Path.GetFullPath(DatabaseFileName);
            bool samePath = string.Equals(appDb, workingDb, StringComparison.OrdinalIgnoreCase);

            if (!samePath && File.Exists(workingDb))
            {
                if (File.Exists(appDb))
                {
                    log.LogInformation("Ignoring the configuration database in the working folder {IgnoredPath}; using {DatabasePath}",
                        workingDb, appDb);
                }
                else
                {
                    log.LogWarning("Using the configuration database in the working folder {DatabasePath} because there is none next to the exe ({AppDatabasePath}). Move it next to the exe to make this permanent.",
                        workingDb, appDb);
                    return workingDb;
                }
            }

            log.LogInformation("Configuration database: {DatabasePath}", appDb);
            return appDb;
        }

        /// <summary>Opens the log folder in Explorer. Never throws.</summary>
        public static void OpenLogFolder()
        {
            try
            {
                string folder = string.IsNullOrEmpty(AppLog.LogDirectory) ? AppDirectory : AppLog.LogDirectory;
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppLog.CreateLogger("App").LogWarning(ex, "Could not open the log folder");
            }
        }

        private static bool IsWritableDirectory(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                string probe = Path.Combine(path, $".write-test-{Environment.ProcessId}");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}

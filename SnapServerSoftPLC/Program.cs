using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Extensions.Logging;
using SnapServerSoftPLC.Diagnostics;

namespace SnapServerSoftPLC
{
    internal static class Program
    {
        private static readonly TimeSpan MinimumTimeBetweenErrorDialogs = TimeSpan.FromSeconds(30);

        private static ILogger log = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        private static int errorDialogOpen;
        private static DateTime lastErrorDialogUtc = DateTime.MinValue;

        public static string Version { get; } =
            typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(Program).Assembly.GetName().Version?.ToString()
            ?? "unknown";

        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // Logging first, so that everything after this point leaves a trace.
            AppLog.Initialize();
            log = AppLog.CreateLogger("App");

            // One copy per app folder (shared config, logs and layout) - F015.
            // Checked before the session marker, so a second start is never reported as a crash.
            if (!SingleInstance.TryAcquire())
            {
                bool activated = SingleInstance.ActivateExisting();
                log.LogInformation("Another instance is already running from this folder; {Action} (PID {Pid} exits)",
                    activated ? "switched to it" : "it could not be brought to the front", Environment.ProcessId);
                AppLog.Shutdown();
                return;
            }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnUiThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            LogStartupBanner();
            NativeLibraryCheck.Run(log);
            SessionMarker.Begin(log, Version);

            bool closedNormally = false;
            try
            {
                // To customize application configuration such as set high DPI settings or default font,
                // see https://aka.ms/applicationconfiguration.
                ApplicationConfiguration.Initialize();
                Application.Run(new Form1());
                closedNormally = true;
            }
            catch (Exception ex)
            {
                log.LogCritical(ex, "The application failed and has to close");
                SessionMarker.RecordFailure(ex);
                ShowFatalError(ex);
            }
            finally
            {
                if (closedNormally)
                {
                    SessionMarker.End();
                    log.LogInformation("Application closed normally");
                }
                AppLog.Shutdown();
            }
        }

        private static void LogStartupBanner()
        {
            log.LogInformation("==== Snap7 Soft PLC {Version} starting (PID {Pid}) ====", Version, Environment.ProcessId);
            log.LogInformation("{OS}; {Framework}; {Architecture} process; executable {Executable}",
                RuntimeInformation.OSDescription, RuntimeInformation.FrameworkDescription,
                RuntimeInformation.ProcessArchitecture.ToString(), Environment.ProcessPath);
            log.LogInformation("App folder {AppFolder}; working folder {WorkingFolder}; log folder {LogFolder}; log level {LogLevel}",
                AppPaths.AppDirectory, Environment.CurrentDirectory, AppLog.LogDirectory, AppLog.MinimumLevel.ToString());

            if (AppPaths.LogDirectoryIsFallback)
                log.LogWarning("The exe folder is not writable; logs are written to {LogFolder}", AppLog.LogDirectory);
            if (HealthMonitor.IsGcStressEnabled)
                log.LogWarning("Diagnostics: {Variable} is set", HealthMonitor.GcStressVariable);
        }

        /// <summary>Unexpected exception on the UI thread: log it, tell the user, keep the PLC running.</summary>
        private static void OnUiThreadException(object sender, ThreadExceptionEventArgs e)
        {
            log.LogError(e.Exception, "Unexpected error on the UI thread; the application keeps running");

            // One dialog at a time, and not more often than every 30 s (a failing timer would otherwise flood).
            if (Interlocked.Exchange(ref errorDialogOpen, 1) == 1)
                return;
            try
            {
                if (DateTime.UtcNow - lastErrorDialogUtc < MinimumTimeBetweenErrorDialogs)
                    return;
                lastErrorDialogUtc = DateTime.UtcNow;

                var answer = MessageBox.Show(
                    $"An unexpected error occurred:\n\n{e.Exception.Message}\n\n" +
                    $"The PLC keeps running. Details were written to the log in:\n{AppLog.LogDirectory}\n\n" +
                    "Open the log folder?",
                    "Snap7 Soft PLC - Unexpected error", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
                if (answer == DialogResult.Yes)
                    AppPaths.OpenLogFolder();
            }
            catch (Exception dialogError)
            {
                log.LogWarning(dialogError, "Could not show the error dialog");
            }
            finally
            {
                Volatile.Write(ref errorDialogOpen, 0);
            }
        }

        /// <summary>Unhandled exception on any other thread: the process is ending. Leave a trace.</summary>
        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject as Exception;
            try
            {
                log.LogCritical(exception, "Unhandled exception on a background thread (process terminating: {IsTerminating})", e.IsTerminating);
                SessionMarker.RecordFailure(exception);
            }
            finally
            {
                AppLog.Shutdown(); // flush before the runtime ends the process
            }
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            log.LogError(e.Exception, "Unobserved task exception");
            e.SetObserved();
        }

        private static void ShowFatalError(Exception ex)
        {
            try
            {
                string where = AppLog.IsFileLoggingActive
                    ? $"Details were written to the log in:\n{AppLog.LogDirectory}"
                    : $"File logging was not available ({AppLog.InitializationError}).";
                MessageBox.Show(
                    $"Snap7 Soft PLC could not continue:\n\n{ex.GetType().Name}: {ex.Message}{NativeLibraryCheck.Hint}\n\n{where}",
                    "Snap7 Soft PLC - Fatal error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
                // no UI available
            }
        }
    }
}

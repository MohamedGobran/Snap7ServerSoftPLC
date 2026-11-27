using System;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Timer = System.Threading.Timer;

namespace SnapServerSoftPLC.Diagnostics
{
    /// <summary>
    /// Logs a health line at a fixed interval (uptime, server state, memory, handles, threads, GC),
    /// so slow leaks and the minutes before a crash are visible in the log.
    /// Optionally forces garbage collections to prove native callbacks are kept alive.
    /// </summary>
    internal sealed class HealthMonitor : IDisposable
    {
        public const string GcStressVariable = "SNAP7SOFTPLC_GC_STRESS";

        private readonly ILogger log;
        private readonly Func<string> statusProvider;
        private readonly DateTime startedUtc = DateTime.UtcNow;
        private readonly Timer healthTimer;
        private readonly Timer? gcStressTimer;

        public HealthMonitor(ILogger log, Func<string> statusProvider, TimeSpan interval)
        {
            this.log = log;
            this.statusProvider = statusProvider;
            healthTimer = new Timer(_ => LogHealth(), null, interval, interval);

            if (IsGcStressEnabled)
            {
                log.LogWarning("GC stress mode is on ({Variable}=1): forcing a full garbage collection every second. For diagnostics only.",
                    GcStressVariable);
                gcStressTimer = new Timer(_ => ForceCollection(), null, 1000, 1000);
            }
        }

        public static bool IsGcStressEnabled =>
            Environment.GetEnvironmentVariable(GcStressVariable) is "1" or "true" or "TRUE" or "True";

        private void LogHealth()
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                TimeSpan uptime = DateTime.UtcNow - startedUtc;
                log.LogInformation(
                    "Health: uptime {Uptime}; {Status}; managed {ManagedMB:F1} MB; working set {WorkingSetMB:F1} MB; handles {Handles}; threads {Threads}; GC {Gen0}/{Gen1}/{Gen2}",
                    uptime.ToString(@"d\.hh\:mm\:ss"),
                    SafeStatus(),
                    GC.GetTotalMemory(false) / 1048576.0,
                    process.WorkingSet64 / 1048576.0,
                    process.HandleCount,
                    process.Threads.Count,
                    GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            }
            catch (Exception ex)
            {
                try { log.LogWarning(ex, "Health check failed"); } catch { /* never throw on a timer thread */ }
            }
        }

        private string SafeStatus()
        {
            try
            {
                return statusProvider();
            }
            catch (Exception ex)
            {
                return $"status unavailable ({ex.GetType().Name})";
            }
        }

        private static void ForceCollection()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
            catch
            {
                // diagnostics only
            }
        }

        public void Dispose()
        {
            healthTimer.Dispose();
            gcStressTimer?.Dispose();
        }
    }
}

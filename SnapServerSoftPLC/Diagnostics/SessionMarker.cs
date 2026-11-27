using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace SnapServerSoftPLC.Diagnostics
{
    /// <summary>What is known about a session that ended without a normal shutdown.</summary>
    internal sealed record PreviousSessionInfo(DateTime? StartedLocal, int Pid, string Version, string? Failure)
    {
        public bool HadFailure => !string.IsNullOrEmpty(Failure);

        public string Summary
        {
            get
            {
                string started = StartedLocal.HasValue
                    ? StartedLocal.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                    : "unknown time";
                return HadFailure
                    ? $"The previous session (started {started}, PID {Pid}) crashed: {Failure}"
                    : $"The previous session (started {started}, PID {Pid}) ended without a normal shutdown (crash, killed process or stopped debugger).";
            }
        }
    }

    /// <summary>
    /// Leaves a marker file while the app runs and removes it on a normal exit. A marker found at
    /// the next start means the previous session crashed or was killed — the only trace a
    /// fail-fast or killed process can leave.
    /// </summary>
    internal static class SessionMarker
    {
        private const string Prefix = "session-";
        private const string Extension = ".marker";

        private static string? ownMarker;

        /// <summary>The most recent unclean session found at startup, if any.</summary>
        public static PreviousSessionInfo? PreviousSession { get; private set; }

        public static void Begin(ILogger log, string version)
        {
            string directory = AppLog.LogDirectory;
            if (string.IsNullOrEmpty(directory))
                return;

            try
            {
                var unclean = new List<PreviousSessionInfo>();
                foreach (string file in Directory.GetFiles(directory, Prefix + "*" + Extension))
                {
                    var (info, startedUtc) = Read(file);
                    if (info.Pid != 0 && IsStillRunning(info.Pid, startedUtc))
                    {
                        log.LogWarning("Another instance is running (PID {Pid}); port and database are shared, so only one should run at a time", info.Pid);
                        continue;
                    }

                    unclean.Add(info);
                    TryDelete(file);
                }

                foreach (var info in unclean)
                    log.LogWarning("{Summary}", info.Summary);

                PreviousSession = unclean
                    .OrderByDescending(i => i.StartedLocal ?? DateTime.MinValue)
                    .FirstOrDefault();

                ownMarker = Path.Combine(directory, $"{Prefix}{Environment.ProcessId}{Extension}");
                File.WriteAllLines(ownMarker, new[]
                {
                    "started=" + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    "pid=" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture),
                    "version=" + version
                });
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Could not check or write the session marker");
            }
        }

        /// <summary>Records why the process is ending, so the next start can report it.</summary>
        public static void RecordFailure(Exception? exception)
        {
            if (ownMarker == null)
                return;

            try
            {
                string text = exception == null
                    ? "unknown error"
                    : $"{exception.GetType().Name}: {exception.Message}";
                File.AppendAllText(ownMarker, "failure=" + text.ReplaceLineEndings(" ") + Environment.NewLine);
            }
            catch
            {
                // the process is ending; nothing else to do
            }
        }

        /// <summary>Normal shutdown: remove the marker.</summary>
        public static void End()
        {
            if (ownMarker != null)
                TryDelete(ownMarker);
        }

        private static (PreviousSessionInfo Info, DateTime? StartedUtc) Read(string file)
        {
            DateTime? startedUtc = null;
            int pid = 0;
            string version = "?";
            string? failure = null;

            try
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line[..eq];
                    string value = line[(eq + 1)..];
                    switch (key)
                    {
                        case "started":
                            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t))
                                startedUtc = t.ToUniversalTime();
                            break;
                        case "pid":
                            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out pid);
                            break;
                        case "version":
                            version = value;
                            break;
                        case "failure":
                            failure = value;
                            break;
                    }
                }
            }
            catch
            {
                // unreadable marker: still an unclean end, details unknown
            }

            if (pid == 0)
            {
                // Fall back to the PID in the file name.
                string name = Path.GetFileNameWithoutExtension(file);
                int.TryParse(name.AsSpan(Prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out pid);
            }

            return (new PreviousSessionInfo(startedUtc?.ToLocalTime(), pid, version, failure), startedUtc);
        }

        private static bool IsStillRunning(int pid, DateTime? markerStartedUtc)
        {
            if (pid == Environment.ProcessId)
                return false;

            try
            {
                using var process = Process.GetProcessById(pid);
                using var self = Process.GetCurrentProcess();
                if (process.HasExited || !string.Equals(process.ProcessName, self.ProcessName, StringComparison.OrdinalIgnoreCase))
                    return false;

                // A reused PID belongs to a process that started after the marker was written.
                return !markerStartedUtc.HasValue
                    || process.StartTime.ToUniversalTime() <= markerStartedUtc.Value.AddMinutes(1);
            }
            catch
            {
                return false; // no such process, or not ours to inspect
            }
        }

        private static void TryDelete(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch
            {
                // a leftover marker only causes one extra warning next time
            }
        }
    }
}

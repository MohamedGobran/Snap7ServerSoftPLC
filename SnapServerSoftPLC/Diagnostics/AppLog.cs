using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SnapServerSoftPLC.Diagnostics
{
    /// <summary>
    /// Process-wide logging: Serilog rolling files behind Microsoft.Extensions.Logging.
    /// App code only uses <see cref="ILogger"/>, so the same calls work under the WPF generic host later.
    /// </summary>
    internal static class AppLog
    {
        public const string LevelVariable = "SNAP7SOFTPLC_LOG_LEVEL";
        public const string FilePrefix = "softplc-";

        private const string OutputTemplate =
            "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] ({ThreadId}) {SourceContext}: {Message:lj}{NewLine}{Exception}";

        private static ILoggerFactory factory = NullLoggerFactory.Instance;

        public static string LogDirectory { get; private set; } = "";
        public static LogLevel MinimumLevel { get; private set; } = LogLevel.Information;
        public static bool IsFileLoggingActive { get; private set; }

        /// <summary>Set when file logging could not start; the app then runs without a log file.</summary>
        public static string? InitializationError { get; private set; }

        /// <summary>Starts file logging. Call once, first thing at startup. Never throws.</summary>
        public static void Initialize()
        {
            try
            {
                MinimumLevel = ParseLevel(Environment.GetEnvironmentVariable(LevelVariable));
                LogDirectory = AppPaths.ResolveLogDirectory();
                factory = CreateSerilogFactory(LogDirectory, MinimumLevel);
                IsFileLoggingActive = true;
            }
            catch (Exception ex)
            {
                // Logging must never stop the PLC from starting (e.g. Serilog assemblies blocked or missing).
                InitializationError = $"{ex.GetType().Name}: {ex.Message}";
                factory = NullLoggerFactory.Instance;
                TryWriteFallbackError(ex);
            }
        }

        /// <summary>Logger whose category is the short type name, e.g. "PLCManager".</summary>
        public static ILogger CreateLogger<T>() => factory.CreateLogger(typeof(T).Name);

        public static ILogger CreateLogger(string category) => factory.CreateLogger(category);

        /// <summary>Flushes and closes the log files. Safe to call more than once.</summary>
        public static void Shutdown()
        {
            var current = factory;
            factory = NullLoggerFactory.Instance;
            try
            {
                current.Dispose();
            }
            catch
            {
                // nothing left to report to
            }
        }

        // Kept separate and non-inlined so that a Serilog assembly that cannot load fails here,
        // inside Initialize's try/catch, instead of when Initialize itself is compiled.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ILoggerFactory CreateSerilogFactory(string directory, LogLevel level)
        {
            Serilog.Debugging.SelfLog.Enable(message => System.Diagnostics.Debug.WriteLine("Serilog: " + message));

            var configuration = new Serilog.LoggerConfiguration()
                .MinimumLevel.Is(ToSerilogLevel(level))
                .Enrich.With(new ThreadIdEnricher());

            // Called statically: "using Serilog" would make ILogger ambiguous in this file.
            var serilogLogger = Serilog.FileLoggerConfigurationExtensions.File(
                    configuration.WriteTo,
                    path: Path.Combine(directory, FilePrefix + ".log"),
                    outputTemplate: OutputTemplate,
                    formatProvider: CultureInfo.InvariantCulture,
                    rollingInterval: Serilog.RollingInterval.Day,
                    fileSizeLimitBytes: 10L * 1024 * 1024,
                    rollOnFileSizeLimit: true,
                    retainedFileCountLimit: 60,
                    retainedFileTimeLimit: TimeSpan.FromDays(14),
                    shared: true)
                .CreateLogger();

            return LoggerFactory.Create(builder =>
            {
                builder.SetMinimumLevel(level);
                Serilog.SerilogLoggingBuilderExtensions.AddSerilog(builder, serilogLogger, dispose: true);
            });
        }

        private static Serilog.Events.LogEventLevel ToSerilogLevel(LogLevel level) => level switch
        {
            LogLevel.Trace => Serilog.Events.LogEventLevel.Verbose,
            LogLevel.Debug => Serilog.Events.LogEventLevel.Debug,
            LogLevel.Warning => Serilog.Events.LogEventLevel.Warning,
            LogLevel.Error => Serilog.Events.LogEventLevel.Error,
            LogLevel.Critical => Serilog.Events.LogEventLevel.Fatal,
            _ => Serilog.Events.LogEventLevel.Information
        };

        private static LogLevel ParseLevel(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return LogLevel.Information;

            switch (value.Trim().ToLowerInvariant())
            {
                case "verbose":
                case "trace": return LogLevel.Trace;
                case "debug": return LogLevel.Debug;
                case "warning": return LogLevel.Warning;
                case "error": return LogLevel.Error;
                case "fatal":
                case "critical": return LogLevel.Critical;
                default: return LogLevel.Information;
            }
        }

        private static void TryWriteFallbackError(Exception ex)
        {
            try
            {
                string directory = string.IsNullOrEmpty(LogDirectory) ? AppPaths.AppDirectory : LogDirectory;
                File.AppendAllText(Path.Combine(directory, "logging-error.txt"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} File logging could not start: {ex}{Environment.NewLine}");
            }
            catch
            {
                // no writable location; run without a log
            }
        }
    }

    /// <summary>Adds the managed thread ID to every log event, to tell UI, timer and snap7 threads apart.</summary>
    internal sealed class ThreadIdEnricher : Serilog.Core.ILogEventEnricher
    {
        public void Enrich(Serilog.Events.LogEvent logEvent, Serilog.Core.ILogEventPropertyFactory propertyFactory)
        {
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("ThreadId", Environment.CurrentManagedThreadId));
        }
    }
}

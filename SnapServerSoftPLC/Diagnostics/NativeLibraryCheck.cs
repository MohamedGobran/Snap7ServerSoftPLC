using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace SnapServerSoftPLC.Diagnostics
{
    /// <summary>
    /// Checks that the native DLLs next to the exe match the process architecture. A 32-bit DLL in a
    /// 64-bit app only fails later with a bare BadImageFormatException; this names the file instead.
    /// </summary>
    internal static class NativeLibraryCheck
    {
        // Loaded from the app folder. (Development builds keep e_sqlite3.dll under runtimes\, which is fine.)
        private static readonly string[] Libraries = { "snap7.dll", "e_sqlite3.dll" };

        /// <summary>Mismatches found at startup, e.g. "e_sqlite3.dll is built for X86, but the app runs as X64".</summary>
        public static IReadOnlyList<string> Problems { get; private set; } = Array.Empty<string>();

        public static void Run(ILogger log)
        {
            var problems = new List<string>();
            var processArchitecture = RuntimeInformation.ProcessArchitecture;

            foreach (string name in Libraries)
            {
                try
                {
                    string path = Path.Combine(AppPaths.AppDirectory, name);
                    if (!File.Exists(path))
                        continue;

                    Architecture? architecture = ReadArchitecture(path);
                    if (architecture.HasValue && architecture.Value != processArchitecture)
                        problems.Add($"{name} is built for {architecture.Value}, but the app runs as {processArchitecture}");
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Could not check the architecture of {Library}", name);
                }
            }

            Problems = problems;
            foreach (string problem in problems)
            {
                log.LogError("Native library mismatch: {Problem}. Loading it will fail. Publish again and replace the whole folder on this PC.",
                    problem);
            }
        }

        /// <summary>Text for error dialogs when a mismatch was found; empty otherwise.</summary>
        public static string Hint =>
            Problems.Count == 0
                ? ""
                : "\n\nLikely cause: " + string.Join("; ", Problems) + ".\n" +
                  "Publish the app again (the publish folder is emptied first) and replace the whole folder on this PC.";

        private static Architecture? ReadArchitecture(string path)
        {
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);
            if (stream.Length < 0x40) return null;

            stream.Seek(0x3C, SeekOrigin.Begin);
            int peOffset = reader.ReadInt32();
            if (peOffset <= 0 || peOffset + 6 > stream.Length) return null;

            stream.Seek(peOffset + 4, SeekOrigin.Begin);
            return reader.ReadUInt16() switch
            {
                0x8664 => Architecture.X64,
                0x014C => Architecture.X86,
                0xAA64 => Architecture.Arm64,
                _ => null
            };
        }
    }
}

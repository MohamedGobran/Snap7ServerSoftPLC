using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Extensions.Logging;
using SnapServerSoftPLC.Diagnostics;

namespace SnapServerSoftPLC
{
    /// <summary>
    /// The main window's size, position, maximized state and splitter positions, kept in
    /// <c>window-layout.json</c> next to the exe (specs/F012-resizable-main-window).
    /// </summary>
    internal sealed class WindowLayout
    {
        public const string FileName = "window-layout.json";

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        public int Left { get; set; }
        public int Top { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Maximized { get; set; }

        /// <summary>Data Blocks pane width as a share of the data area (0..1).</summary>
        public double DataSplitRatio { get; set; }

        /// <summary>Height of the log pane in pixels.</summary>
        public int LogHeight { get; set; }

        [System.Text.Json.Serialization.JsonIgnore] // derived; not stored in the file
        public Rectangle Bounds => new(Left, Top, Width, Height);

        private static string FilePath => Path.Combine(AppPaths.AppDirectory, FileName);

        /// <summary>Reads the saved layout; null when there is none or it is unusable.</summary>
        public static WindowLayout? Load(ILogger log)
        {
            try
            {
                if (!File.Exists(FilePath))
                    return null;

                var layout = JsonSerializer.Deserialize<WindowLayout>(File.ReadAllText(FilePath));
                if (layout == null || layout.Width <= 0 || layout.Height <= 0)
                {
                    log.LogWarning("Ignoring {File}: it does not contain a usable window size", FileName);
                    return null;
                }
                return layout;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Ignoring {File}: it could not be read", FileName);
                return null;
            }
        }

        /// <summary>Writes the layout. A failure is logged and never stops the app from closing.</summary>
        public void Save(ILogger log)
        {
            try
            {
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Could not save the window layout to {File}", FileName);
            }
        }

        /// <summary>True when enough of the saved window is on a connected screen to grab it.</summary>
        public bool IsOnScreen()
        {
            return Screen.AllScreens.Any(screen =>
            {
                var visible = Rectangle.Intersect(screen.WorkingArea, Bounds);
                return visible.Width >= 100 && visible.Height >= 50;
            });
        }
    }
}

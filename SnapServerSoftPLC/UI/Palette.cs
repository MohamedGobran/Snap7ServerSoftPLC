using System.Drawing;

namespace SnapServerSoftPLC.UI
{
    /// <summary>
    /// Colours of the main window (F014). Colour carries meaning only: green = running/start,
    /// red = stop/delete/error, blue = info/simulation, amber = warning. Everything else is neutral.
    /// </summary>
    internal static class Palette
    {
        public static readonly Color Text = Color.FromArgb(50, 49, 48);          // #323130
        public static readonly Color SubtleText = Color.FromArgb(96, 94, 92);    // #605E5C
        public static readonly Color Green = Color.FromArgb(16, 124, 16);        // #107C10
        public static readonly Color Red = Color.FromArgb(196, 43, 28);          // #C42B1C
        public static readonly Color Blue = Color.FromArgb(0, 95, 184);          // #005FB8
        public static readonly Color Amber = Color.FromArgb(157, 93, 0);         // #9D5D00
        public static readonly Color Border = Color.FromArgb(209, 209, 209);     // #D1D1D1
        public static readonly Color Disabled = Color.FromArgb(161, 159, 157);   // #A19F9D
        public static readonly Color Selection = Color.FromArgb(204, 228, 247);  // #CCE4F7
        public static readonly Color Hover = Color.FromArgb(245, 245, 245);
        public static readonly Color Pressed = Color.FromArgb(230, 230, 230);
        public static readonly Color Surface = Color.White;
    }

    /// <summary>Code points in Segoe Fluent Icons / Segoe MDL2 Assets (same values in both fonts).</summary>
    internal static class Glyphs
    {
        public const string Start = "";
        public const string Stop = ""; // filled square (the outlined E71A looks like a checkbox)
        public const string Network = "";
        public const string Add = "";
        public const string Delete = "";
        public const string Edit = "";
        public const string Copy = "";
        public const string Group = "";
        public const string SetValue = "";
        public const string SimulationSettings = "";
        public const string Simulated = "";
        public const string Static = "";
        public const string DataBlock = "";
        public const string Clients = "";
        public const string Online = "";
        public const string Offline = "";
        public const string Info = "";
        public const string Warning = "";
        public const string Error = "";
        public const string Folder = "";
    }
}

using System.Drawing;
using System.Windows.Forms;

namespace SnapServerSoftPLC.UI
{
    /// <summary>
    /// Flat buttons with an icon before the text (F014). A "primary" button is filled with a
    /// meaningful colour (green Start, red Stop); all others are light with a coloured icon.
    /// Disabled buttons are drawn grey by WinForms, image included.
    /// </summary>
    internal static class ButtonStyler
    {
        private static Font? regularFont;
        private static Font? semiboldFont;

        public static void Apply(Button button, string glyph, Color iconColor, bool autoSize = true)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.TextImageRelation = TextImageRelation.ImageBeforeText;
            button.ImageAlign = ContentAlignment.MiddleCenter;
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.Padding = new Padding(IconFactory.Scale(button, 4), 0, IconFactory.Scale(button, 6), 0);
            button.Cursor = Cursors.Hand;
            if (autoSize)
            {
                button.AutoSize = true;
                button.AutoSizeMode = AutoSizeMode.GrowOnly; // keeps the designer width as the minimum
                button.MinimumSize = new Size(0, IconFactory.Scale(button, 30));
            }
            SetNormal(button, glyph, iconColor);
        }

        /// <summary>Light button: white surface, thin border, coloured icon.</summary>
        public static void SetNormal(Button button, string glyph, Color iconColor)
        {
            button.BackColor = Palette.Surface;
            button.ForeColor = Palette.Text;
            button.Font = RegularFont(button);
            button.FlatAppearance.BorderColor = Palette.Border;
            button.FlatAppearance.MouseOverBackColor = Palette.Hover;
            button.FlatAppearance.MouseDownBackColor = Palette.Pressed;
            button.Image = IconFactory.Get(glyph, iconColor, IconFactory.Scale(button, 16));
        }

        /// <summary>Filled button for the action that matters now (e.g. Start when stopped).</summary>
        public static void SetPrimary(Button button, string glyph, Color fill)
        {
            button.BackColor = fill;
            button.ForeColor = Color.White;
            button.Font = SemiboldFont(button);
            button.FlatAppearance.BorderColor = fill;
            button.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(fill, 0.08f);
            button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(fill, 0.18f);
            button.Image = IconFactory.Get(glyph, Color.White, IconFactory.Scale(button, 16));
        }

        private static Font RegularFont(Control control) =>
            regularFont ??= new Font("Segoe UI", control.Font.SizeInPoints, FontStyle.Regular);

        private static Font SemiboldFont(Control control) =>
            semiboldFont ??= new Font("Segoe UI Semibold", control.Font.SizeInPoints, FontStyle.Regular);
    }
}

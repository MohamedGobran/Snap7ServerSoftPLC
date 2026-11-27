using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace SnapServerSoftPLC.UI
{
    /// <summary>
    /// Renders icons from the Windows icon font (F014): Segoe Fluent Icons on Windows 11,
    /// Segoe MDL2 Assets on Windows 10. Without either font, <see cref="Get"/> returns null and
    /// callers show text only. Bitmaps are cached per glyph, colour and size.
    /// </summary>
    internal static class IconFactory
    {
        private static readonly string? FontName = FindIconFont();
        private static readonly Dictionary<(string Glyph, int Argb, int Size), Bitmap?> Cache = new();
        private static readonly object CacheLock = new();

        public static bool Available => FontName != null;

        /// <summary>The icon as a bitmap of <paramref name="sizePx"/> square, or null when no icon font exists.</summary>
        public static Bitmap? Get(string glyph, Color color, int sizePx)
        {
            if (FontName == null || sizePx <= 0)
                return null;

            var key = (glyph, color.ToArgb(), sizePx);
            lock (CacheLock)
            {
                if (!Cache.TryGetValue(key, out var bitmap))
                {
                    bitmap = Render(glyph, color, sizePx);
                    Cache[key] = bitmap;
                }
                return bitmap;
            }
        }

        /// <summary>A filled circle, used as the running/stopped status dot.</summary>
        public static Bitmap Dot(Color color, int sizePx)
        {
            var bitmap = new Bitmap(sizePx, sizePx, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            int inset = Math.Max(1, sizePx / 5);
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, inset, inset, sizePx - 2 * inset, sizePx - 2 * inset);
            return bitmap;
        }

        /// <summary>Scales a 96-DPI pixel size to the control's current DPI.</summary>
        public static int Scale(Control control, int pixelsAt96Dpi) =>
            (int)Math.Round(pixelsAt96Dpi * control.DeviceDpi / 96.0);

        private static Bitmap? Render(string glyph, Color color, int sizePx)
        {
            try
            {
                var bitmap = new Bitmap(sizePx, sizePx, PixelFormat.Format32bppArgb);
                using var g = Graphics.FromImage(bitmap);
                g.Clear(Color.Transparent);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using var font = new Font(FontName!, sizePx * 0.875f, FontStyle.Regular, GraphicsUnit.Pixel);
                using var brush = new SolidBrush(color);
                using var format = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(glyph, font, brush, new RectangleF(0, 0, sizePx, sizePx), format);
                return bitmap;
            }
            catch
            {
                return null; // never let an icon break the UI
            }
        }

        private static string? FindIconFont()
        {
            try
            {
                using var fonts = new InstalledFontCollection();
                var names = fonts.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (string candidate in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
                {
                    if (names.Contains(candidate))
                        return candidate;
                }
            }
            catch
            {
                // fall through: text only
            }
            return null;
        }
    }
}

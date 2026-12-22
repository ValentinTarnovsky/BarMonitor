using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BarMonitor.Ui
{
    /// <summary>
    /// Three vertical gauges side by side: the tray icon (live) and the application icon (fixed).
    /// No other dependencies, because the icon generator compiles this file on its own.
    /// </summary>
    public static class BarsGlyph
    {
        public static readonly Color[] Colors =
        {
            Color.FromArgb(255, 0x4C, 0xC2, 0xFF),
            Color.FromArgb(255, 0xC5, 0x8F, 0xFF),
            Color.FromArgb(255, 0x6C, 0xD9, 0x7E)
        };

        // Mid gray, half transparent: visible on both the dark and the light taskbar.
        private static readonly Color Track = Color.FromArgb(110, 0x90, 0x90, 0x90);

        /// <summary>Filled height in pixels, 0..height. Any use above zero shows at least one pixel.</summary>
        public static int FillHeight(double percent, int height)
        {
            if (double.IsNaN(percent) || percent <= 0) return 0;
            int px = (int)Math.Round(height * Math.Min(percent, 100) / 100.0, MidpointRounding.AwayFromZero);
            return px < 1 ? 1 : px;
        }

        /// <summary>Whole-pixel gauges that fill the area, so they stay sharp at 16 px.</summary>
        public static void Draw(Graphics g, Rectangle area, int[] fillHeights)
        {
            int n = fillHeights.Length;
            int gap = Math.Max(1, (int)Math.Round(area.Width / 14.0, MidpointRounding.AwayFromZero));
            int bar = Math.Max(1, (area.Width - gap * (n - 1)) / n);
            int left = area.X + (area.Width - bar * n - gap * (n - 1)) / 2;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (SolidBrush track = new SolidBrush(Track))
            {
                for (int i = 0; i < n; i++)
                {
                    int x = left + i * (bar + gap);
                    int fill = Math.Min(area.Height, Math.Max(0, fillHeights[i]));
                    g.FillRectangle(track, x, area.Y, bar, area.Height - fill);
                    if (fill == 0) continue;
                    using (SolidBrush b = new SolidBrush(Colors[i % Colors.Length]))
                    {
                        g.FillRectangle(b, x, area.Bottom - fill, bar, fill);
                    }
                }
            }
            g.SmoothingMode = old;
        }
    }
}

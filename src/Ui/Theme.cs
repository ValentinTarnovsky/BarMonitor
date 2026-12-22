using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BarMonitor.Model;
using BarMonitor.Monitor;

namespace BarMonitor.Ui
{
    /// <summary>
    /// Panel palette, its 96-DPI layout and the pixel fonts for one DPI. Each panel creates its own
    /// instance with ForDpi and disposes it when the panel goes away.
    /// </summary>
    public sealed class Theme : IDisposable
    {
        public static readonly Color Background = Color.FromArgb(255, 0x20, 0x20, 0x20);
        public static readonly Color Surface = Color.FromArgb(255, 0x2B, 0x2B, 0x2B);
        public static readonly Color SurfaceHover = Color.FromArgb(255, 0x35, 0x35, 0x35);
        public static readonly Color Border = Color.FromArgb(255, 0x3A, 0x3A, 0x3A);
        public static readonly Color TextPrimary = Color.FromArgb(255, 0xFF, 0xFF, 0xFF);
        public static readonly Color TextSecondary = Color.FromArgb(255, 0xA0, 0xA0, 0xA0);
        public static readonly Color TextOnAccent = Color.FromArgb(255, 0x10, 0x10, 0x10);
        public static readonly Color Accent = Color.FromArgb(255, 0x4C, 0xC2, 0xFF);
        public static readonly Color High = Color.FromArgb(255, 0xFF, 0xC1, 0x4D);
        public static readonly Color Critical = Color.FromArgb(255, 0xFF, 0x7B, 0x72);

        /// <summary>Flags for every single-line label drawn on an opaque background.</summary>
        public const TextFormatFlags TextFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        // Layout at 96 DPI, in panel client coordinates. Scale with S().
        public const int PanelWidth = 300;
        public const int PanelHeight = 534;
        public static readonly Rectangle HeaderBounds = new Rectangle(12, 10, 276, 28);
        public static readonly Rectangle FirstCardBounds = new Rectangle(12, 44, 276, 76);
        public const int CardPitch = 84;
        public static readonly Rectangle ShowLabelBounds = new Rectangle(12, 300, 276, 16);
        public static readonly Rectangle ShowChipsBounds = new Rectangle(12, 320, 276, 28);
        public static readonly Rectangle IntervalLabelBounds = new Rectangle(12, 360, 276, 16);
        public static readonly Rectangle IntervalChipsBounds = new Rectangle(12, 380, 276, 28);
        public static readonly Rectangle DividerBounds = new Rectangle(12, 420, 276, 1);
        public static readonly Rectangle HighlightBounds = new Rectangle(12, 427, 276, 30);
        public static readonly Rectangle AutostartBounds = new Rectangle(12, 457, 276, 30);
        public static readonly Rectangle SecondDividerBounds = new Rectangle(12, 494, 276, 1);
        public static readonly Rectangle LinkBounds = new Rectangle(12, 502, 276, 24);

        private Font titleFont;
        private Font figureFont;
        private Font strongFont;
        private Font textFont;
        private Font linkFont;

        private Theme(int dpi)
        {
            Dpi = dpi;
            Factor = dpi / 96.0;
            float textPx = (float)(12 * Factor);
            titleFont = CreateSemibold((float)(14 * Factor));
            figureFont = CreateSemibold((float)(20 * Factor));
            strongFont = CreateSemibold(textPx);
            textFont = new Font("Segoe UI", textPx, FontStyle.Regular, GraphicsUnit.Pixel);
            linkFont = new Font("Segoe UI", textPx, FontStyle.Underline, GraphicsUnit.Pixel);
        }

        /// <summary>New theme for the given DPI (96 when the value is not plausible).</summary>
        public static Theme ForDpi(int dpi)
        {
            if (dpi < 48 || dpi > 960) dpi = 96;
            return new Theme(dpi);
        }

        public int Dpi { get; private set; }

        /// <summary>dpi / 96.</summary>
        public double Factor { get; private set; }

        /// <summary>Segoe UI Semibold, 14 px at 96 DPI.</summary>
        public Font TitleFont
        {
            get { return titleFont; }
        }

        /// <summary>Segoe UI Semibold, 20 px at 96 DPI.</summary>
        public Font FigureFont
        {
            get { return figureFont; }
        }

        /// <summary>Segoe UI Semibold, 12 px at 96 DPI.</summary>
        public Font StrongFont
        {
            get { return strongFont; }
        }

        /// <summary>Segoe UI, 12 px at 96 DPI.</summary>
        public Font TextFont
        {
            get { return textFont; }
        }

        /// <summary>TextFont with an underline (hovered link).</summary>
        public Font LinkFont
        {
            get { return linkFont; }
        }

        public static Color MetricColor(Metric metric)
        {
            return BarsGlyph.Colors[(int)metric];
        }

        /// <summary>Color of a figure on the dark background.</summary>
        public static Color LevelColor(UsageLevel level)
        {
            switch (level)
            {
                case UsageLevel.High: return High;
                case UsageLevel.Critical: return Critical;
                default: return TextPrimary;
            }
        }

        /// <summary>Scales a 96-DPI length to this theme's DPI.</summary>
        public int S(int value)
        {
            return Scale(value, Dpi);
        }

        /// <summary>Scales a 96-DPI rectangle edge by edge, so neighbours stay adjacent.</summary>
        public Rectangle S(Rectangle r)
        {
            return Rectangle.FromLTRB(S(r.Left), S(r.Top), S(r.Right), S(r.Bottom));
        }

        public float Sf(float value)
        {
            return (float)(value * Factor);
        }

        /// <summary>Scales a 96-DPI length to the given DPI, rounding half away from zero.</summary>
        public static int Scale(int value, int dpi)
        {
            return (int)Math.Round(value * (double)dpi / 96.0, MidpointRounding.AwayFromZero);
        }

        /// <summary>Anti-aliasing with pixel-edge coordinates (a pixel covers [i, i + 1)).</summary>
        public static void HighQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Fill(Graphics g, Rectangle bounds, Color color)
        {
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillRectangle(b, bounds);
            }
        }

        public static void FillCircle(Graphics g, Color color, PointF center, float radius)
        {
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillEllipse(b, center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
            }
        }

        public static void FillRounded(Graphics g, RectangleF r, float radius, Color color)
        {
            using (GraphicsPath path = RoundedRect(r, radius))
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillPath(b, path);
            }
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.01f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Single-line GDI text on an opaque background color.</summary>
        public static void DrawText(Graphics g, string text, Font font, Rectangle bounds, Color color, Color back, TextFormatFlags extra)
        {
            if (string.IsNullOrEmpty(text) || bounds.Width <= 0 || bounds.Height <= 0) return;
            TextRenderer.DrawText(g, text, font, bounds, color, back, TextFlags | extra);
        }

        public static int MeasureWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFlags).Width;
        }

        public void Dispose()
        {
            if (textFont == null) return;
            titleFont.Dispose();
            figureFont.Dispose();
            strongFont.Dispose();
            textFont.Dispose();
            linkFont.Dispose();
            textFont = null;
        }

        private static Font CreateSemibold(float px)
        {
            Font f = new Font("Segoe UI Semibold", px, FontStyle.Regular, GraphicsUnit.Pixel);
            if (string.Equals(f.Name, "Segoe UI Semibold", StringComparison.OrdinalIgnoreCase)) return f;
            f.Dispose();
            return new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel);
        }
    }
}

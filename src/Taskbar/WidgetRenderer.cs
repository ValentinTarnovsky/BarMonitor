using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using BarMonitor.Model;
using BarMonitor.Ui;

namespace BarMonitor.Taskbar
{
    /// <summary>One figure of the widget: the percentage with its name underneath.</summary>
    public struct WidgetCell
    {
        public string Value;
        public string Label;
        public UsageLevel Level;
    }

    /// <summary>
    /// Draws the taskbar widget on a transparent bitmap, in the two-line style of the clock. Owns the
    /// fonts for one DPI.
    /// </summary>
    public sealed class WidgetRenderer : IDisposable
    {
        // 96-DPI layout.
        private const int SidePadding = 6;
        private const int CellPadding = 5;
        private const int MinCellWidth = 40;
        private const int LineHeight = 16;
        private const int HoverInset = 4;
        private const int HoverRadius = 4;
        private const float FontPx = 12f;
        private const string WidestValue = "100%";

        private readonly int dpi;
        private readonly Font valueFont;
        private readonly Font labelFont;
        private readonly StringFormat centered;

        public WidgetRenderer(int dpi)
        {
            this.dpi = dpi;
            float px = FontPx * dpi / 96f;
            valueFont = CreateFont("Segoe UI Variable Text Semibold", "Segoe UI Semibold", px);
            labelFont = CreateFont("Segoe UI Variable Text", "Segoe UI", px);
            centered = new StringFormat(StringFormat.GenericTypographic);
            centered.Alignment = StringAlignment.Center;
            centered.LineAlignment = StringAlignment.Center;
            centered.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
        }

        public int Dpi
        {
            get { return dpi; }
        }

        /// <summary>
        /// Total width. Every cell reserves room for "100%", so the widget never moves while the
        /// figures change.
        /// </summary>
        public int MeasureWidth(IList<WidgetCell> cells)
        {
            if (cells.Count == 0) return 0;
            int width = 2 * S(SidePadding);
            using (Bitmap bmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                foreach (WidgetCell cell in cells) width += CellWidth(g, cell);
            }
            return width;
        }

        /// <summary>Premultiplied 32-bit bitmap for UpdateLayeredWindow. The caller owns it.</summary>
        public Bitmap Render(IList<WidgetCell> cells, Size size, bool lightTaskbar, bool hover, bool pressed)
        {
            Bitmap bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    // Alpha 1 is invisible but still catches the mouse; alpha 0 would let clicks through.
                    g.Clear(Color.FromArgb(1, 0, 0, 0));
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    if (hover || pressed) DrawHover(g, size, lightTaskbar, pressed);

                    int x = S(SidePadding);
                    int line = S(LineHeight);
                    int top = (size.Height - 2 * line) / 2;
                    foreach (WidgetCell cell in cells)
                    {
                        int w = CellWidth(g, cell);
                        using (SolidBrush value = new SolidBrush(ValueColor(cell.Level, lightTaskbar)))
                        using (SolidBrush label = new SolidBrush(LabelColor(lightTaskbar)))
                        {
                            g.DrawString(cell.Value, valueFont, value, new RectangleF(x, top, w, line), centered);
                            g.DrawString(cell.Label, labelFont, label, new RectangleF(x, top + line, w, line), centered);
                        }
                        x += w;
                    }
                }
                return bmp;
            }
            catch
            {
                bmp.Dispose();
                throw;
            }
        }

        private void DrawHover(Graphics g, Size size, bool light, bool pressed)
        {
            int alpha = light ? (pressed ? 90 : 140) : (pressed ? 12 : 22);
            int inset = S(HoverInset);
            RectangleF r = new RectangleF(0, inset, size.Width, size.Height - 2 * inset);
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Theme.RoundedRect(r, S(HoverRadius)))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
            {
                g.FillPath(b, path);
            }
            g.SmoothingMode = old;
        }

        private static Color ValueColor(UsageLevel level, bool light)
        {
            switch (level)
            {
                case UsageLevel.High: return light ? Color.FromArgb(255, 0x9A, 0x5B, 0x00) : Theme.High;
                case UsageLevel.Critical: return light ? Color.FromArgb(255, 0xC4, 0x2B, 0x1C) : Theme.Critical;
                default: return light ? Color.FromArgb(255, 0x1A, 0x1A, 0x1A) : Color.White;
            }
        }

        private static Color LabelColor(bool light)
        {
            return light ? Color.FromArgb(200, 0, 0, 0) : Color.FromArgb(200, 255, 255, 255);
        }

        private int CellWidth(Graphics g, WidgetCell cell)
        {
            float value = g.MeasureString(WidestValue, valueFont, PointF.Empty, centered).Width;
            float label = g.MeasureString(cell.Label, labelFont, PointF.Empty, centered).Width;
            return Math.Max(S(MinCellWidth), (int)Math.Ceiling(Math.Max(value, label)) + 2 * S(CellPadding));
        }

        private int S(int value)
        {
            return Theme.Scale(value, dpi);
        }

        /// <summary>The Windows 11 taskbar font when GDI+ can see it, otherwise classic Segoe UI.</summary>
        private static Font CreateFont(string preferred, string fallback, float px)
        {
            Font f = new Font(preferred, px, FontStyle.Regular, GraphicsUnit.Pixel);
            if (string.Equals(f.Name, preferred, StringComparison.OrdinalIgnoreCase)) return f;
            f.Dispose();
            return new Font(fallback, px, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public void Dispose()
        {
            valueFont.Dispose();
            labelFont.Dispose();
            centered.Dispose();
        }
    }
}

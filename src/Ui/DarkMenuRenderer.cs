using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BarMonitor.Ui
{
    /// <summary>
    /// Dark ToolStrip renderer for the tray menu. Text, arrows and check
    /// marks are drawn light, because the stock ones are dark and vanish on a dark background.
    /// </summary>
    public sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly Color DisabledText = Color.FromArgb(255, 0x8C, 0x8C, 0x8C);

        public DarkMenuRenderer()
            : base(new DarkMenuColors())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Color color = e.Item != null && !e.Item.Enabled ? DisabledText : Theme.TextPrimary;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, color, e.TextFormat);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item != null && !e.Item.Enabled ? DisabledText : Theme.TextPrimary;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = e.ImageRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            SmoothingMode oldSmoothing = g.SmoothingMode;
            PixelOffsetMode oldOffset = g.PixelOffsetMode;
            try
            {
                Theme.HighQuality(g);
                float w = r.Width;
                float h = r.Height;
                PointF[] pts =
                {
                    new PointF(r.X + w * 0.22f, r.Y + h * 0.52f),
                    new PointF(r.X + w * 0.42f, r.Y + h * 0.72f),
                    new PointF(r.X + w * 0.80f, r.Y + h * 0.30f)
                };
                using (Pen p = new Pen(Theme.TextPrimary, Math.Max(1.5f, w / 10f)))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, pts);
                }
            }
            finally
            {
                g.SmoothingMode = oldSmoothing;
                g.PixelOffsetMode = oldOffset;
            }
        }
    }

    /// <summary>Palette for DarkMenuRenderer.</summary>
    public sealed class DarkMenuColors : ProfessionalColorTable
    {
        private static readonly Color Hover = Color.FromArgb(255, 0x3A, 0x3A, 0x3A);

        public DarkMenuColors()
        {
            UseSystemColors = false;
        }

        public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Hover; } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return Hover; } }
        public override Color MenuItemPressedGradientMiddle { get { return Hover; } }
        public override Color MenuItemPressedGradientEnd { get { return Hover; } }
        public override Color MenuStripGradientBegin { get { return Theme.Surface; } }
        public override Color MenuStripGradientEnd { get { return Theme.Surface; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Surface; } }
        public override Color CheckBackground { get { return Hover; } }
        public override Color CheckSelectedBackground { get { return Hover; } }
        public override Color CheckPressedBackground { get { return Hover; } }
        public override Color ButtonSelectedBorder { get { return Hover; } }
        public override Color ToolStripBorder { get { return Theme.Border; } }
    }
}

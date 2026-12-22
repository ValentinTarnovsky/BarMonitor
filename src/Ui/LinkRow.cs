using System;
using System.Drawing;
using System.Windows.Forms;

namespace BarMonitor.Ui
{
    /// <summary>A text link, underlined while the mouse is over it. Use the Click event.</summary>
    public sealed class LinkRow : PanelControl
    {
        private readonly string label;
        private bool hot;

        public LinkRow(Theme theme, string label)
            : base(theme)
        {
            this.label = label;
            Cursor = Cursors.Hand;
        }

        protected override void Draw(Graphics g)
        {
            Theme.DrawText(g, label, hot ? Theme.LinkFont : Theme.TextFont, ClientRectangle,
                Theme.Accent, Theme.Background, TextFormatFlags.Default);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hot = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hot = false;
            Invalidate();
        }
    }
}

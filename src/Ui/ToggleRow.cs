using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BarMonitor.Ui
{
    /// <summary>A label with a Windows 11 style switch at the right. The whole row is clickable.</summary>
    public sealed class ToggleRow : PanelControl
    {
        private const int SwitchWidth = 40;
        private const int SwitchHeight = 20;
        private const int KnobSize = 12;

        private readonly string label;
        private bool isOn;

        /// <summary>Raised on user clicks only; the argument is the new state.</summary>
        public event Action<bool> Toggled;

        public ToggleRow(Theme theme, string label)
            : base(theme)
        {
            this.label = label;
            Cursor = Cursors.Hand;
        }

        /// <summary>Sets the state without raising Toggled.</summary>
        public bool Checked
        {
            get { return isOn; }
            set
            {
                if (isOn == value) return;
                isOn = value;
                Invalidate();
            }
        }

        protected override void Draw(Graphics g)
        {
            int w = Theme.S(SwitchWidth);
            int h = Theme.S(SwitchHeight);
            RectangleF track = new RectangleF(Width - w, (Height - h) / 2, w, h);
            float knob = Theme.Sf(KnobSize) / 2f;
            float cy = track.Y + track.Height / 2f;
            if (isOn)
            {
                Theme.FillRounded(g, track, track.Height / 2f, Theme.Accent);
                Theme.FillCircle(g, Theme.TextOnAccent, new PointF(track.Right - track.Height / 2f, cy), knob);
            }
            else
            {
                float px = Math.Max(1f, Theme.Sf(1));
                RectangleF stroke = new RectangleF(track.X + px / 2f, track.Y + px / 2f, track.Width - px, track.Height - px);
                using (GraphicsPath path = Theme.RoundedRect(stroke, stroke.Height / 2f))
                using (Pen p = new Pen(Theme.TextSecondary, px))
                {
                    g.DrawPath(p, path);
                }
                Theme.FillCircle(g, Theme.TextSecondary, new PointF(track.X + track.Height / 2f, cy), knob);
            }
            Theme.DrawText(g, label, Theme.TextFont, new Rectangle(0, 0, Width - w - Theme.S(8), Height),
                Theme.TextPrimary, Theme.Background, TextFormatFlags.Default);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Checked = !isOn;
            Action<bool> handler = Toggled;
            if (handler != null) handler(isOn);
        }
    }
}

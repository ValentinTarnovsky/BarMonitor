using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BarMonitor.Ui
{
    /// <summary>
    /// A row of equal buttons that are on or off. The owner decides what a click means (several on
    /// at once, or exactly one) and pushes the result back with SetChecked.
    /// </summary>
    public sealed class ChipGroup : PanelControl
    {
        private const int Gap = 6;
        private const int Radius = 5;

        private readonly string[] labels;
        private readonly bool[] on;
        private int hot = -1;

        /// <summary>The index of the clicked chip.</summary>
        public event Action<int> ChipClicked;

        public ChipGroup(Theme theme, string[] labels)
            : base(theme)
        {
            if (labels == null) throw new ArgumentNullException("labels");
            this.labels = labels;
            on = new bool[labels.Length];
            Cursor = Cursors.Hand;
        }

        public void SetChecked(int index, bool value)
        {
            if (on[index] == value) return;
            on[index] = value;
            Invalidate();
        }

        public bool IsChecked(int index)
        {
            return on[index];
        }

        internal Rectangle ChipBounds(int index)
        {
            int gap = Theme.S(Gap);
            int total = Width - gap * (labels.Length - 1);
            // From the running total, so rounding never leaves the last chip short.
            int left = total * index / labels.Length + gap * index;
            int right = total * (index + 1) / labels.Length + gap * index;
            return Rectangle.FromLTRB(left, 0, right, Height);
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                if (ChipBounds(i).Contains(p)) return i;
            }
            return -1;
        }

        protected override void Draw(Graphics g)
        {
            float radius = Theme.Sf(Radius);
            float px = Math.Max(1f, Theme.Sf(1));
            for (int i = 0; i < labels.Length; i++)
            {
                Rectangle r = ChipBounds(i);
                Color back = on[i] ? Theme.Accent : (i == hot ? Theme.SurfaceHover : Theme.Surface);
                Theme.FillRounded(g, r, radius, back);
                if (!on[i])
                {
                    RectangleF stroke = new RectangleF(r.X + px / 2f, r.Y + px / 2f, r.Width - px, r.Height - px);
                    using (GraphicsPath path = Theme.RoundedRect(stroke, radius - px / 2f))
                    using (Pen p = new Pen(Theme.Border, px))
                    {
                        g.DrawPath(p, path);
                    }
                }
                Theme.DrawText(g, labels[i], on[i] ? Theme.StrongFont : Theme.TextFont, r,
                    on[i] ? Theme.TextOnAccent : Theme.TextPrimary, back, TextFormatFlags.HorizontalCenter);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetHot(HitTest(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHot(-1);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int index = HitTest(e.Location);
            Action<int> handler = ChipClicked;
            if (index >= 0 && handler != null) handler(index);
        }

        private void SetHot(int index)
        {
            if (index == hot) return;
            hot = index;
            Invalidate();
        }
    }
}

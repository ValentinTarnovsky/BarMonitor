using System.Drawing;

namespace BarMonitor.Model
{
    /// <summary>Where the popup goes next to the taskbar. Pure; every value is in physical pixels.</summary>
    public static class PopupPlacement
    {
        private enum Edge
        {
            Bottom,
            Top,
            Left,
            Right
        }

        /// <param name="anchor">Cursor position at click time.</param>
        /// <param name="screenBounds">Bounds of the monitor that holds the anchor.</param>
        /// <param name="workingArea">Working area of that monitor (bounds minus the taskbar).</param>
        public static Rectangle Compute(Point anchor, Rectangle screenBounds, Rectangle workingArea, Size popupSize, int margin)
        {
            Rectangle b = screenBounds;
            Rectangle wa = workingArea;
            int w = popupSize.Width;
            int h = popupSize.Height;
            int m = margin < 0 ? 0 : margin;
            int x;
            int y;
            switch (TaskbarEdge(b, wa))
            {
                case Edge.Top:
                    x = Clamp(anchor.X - w / 2, wa.Left + m, wa.Right - w - m);
                    y = wa.Top + m;
                    break;
                case Edge.Left:
                    x = wa.Left + m;
                    y = Clamp(anchor.Y - h / 2, wa.Top + m, wa.Bottom - h - m);
                    break;
                case Edge.Right:
                    // A popup wider than the area pins to the left edge instead of going off screen.
                    x = MaxOf(wa.Right - w - m, wa.Left + m);
                    y = Clamp(anchor.Y - h / 2, wa.Top + m, wa.Bottom - h - m);
                    break;
                default:
                    x = Clamp(anchor.X - w / 2, wa.Left + m, wa.Right - w - m);
                    y = MaxOf(wa.Bottom - h - m, wa.Top + m);
                    break;
            }
            // Never above or left of the monitor, even if the working area is inconsistent.
            if (x < b.Left) x = b.Left;
            if (y < b.Top) y = b.Top;
            return new Rectangle(x, y, w, h);
        }

        /// <summary>
        /// Anchor used when there was no click (--show, IPC): the bottom-right pixel of the primary
        /// working area, so the point still lies on that monitor.
        /// </summary>
        public static Point DefaultAnchor(Rectangle primaryWorkingArea)
        {
            return new Point(primaryWorkingArea.Right - 1, primaryWorkingArea.Bottom - 1);
        }

        private static Edge TaskbarEdge(Rectangle b, Rectangle wa)
        {
            if (wa.Bottom < b.Bottom) return Edge.Bottom;
            if (wa.Top > b.Top) return Edge.Top;
            if (wa.Left > b.Left) return Edge.Left;
            if (wa.Right < b.Right) return Edge.Right;
            return Edge.Bottom; // auto-hide taskbar: working area equals the bounds
        }

        /// <summary>When hi is below lo (popup larger than the area) lo wins: pin to top-left.</summary>
        private static int Clamp(int value, int lo, int hi)
        {
            if (value > hi) value = hi;
            if (value < lo) value = lo;
            return value;
        }

        private static int MaxOf(int a, int b)
        {
            return a > b ? a : b;
        }
    }
}

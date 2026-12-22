using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using BarMonitor.App;
using BarMonitor.Interop;
using BarMonitor.Monitor;

namespace BarMonitor.Ui
{
    /// <summary>
    /// Draws the live tray icon and owns the HICON behind NotifyIcon.Icon. Dispose the NotifyIcon
    /// (or hide it) first, then this.
    /// </summary>
    public sealed class TrayIconRenderer : IDisposable
    {
        private readonly NotifyIcon notifyIcon;
        private readonly int[] lastFill = new int[UsageSample.MetricCount];
        private int lastSize;
        private Icon curIcon;
        private IntPtr curHandle = IntPtr.Zero;
        private bool disposed;

        public TrayIconRenderer(NotifyIcon notifyIcon)
        {
            if (notifyIcon == null) throw new ArgumentNullException("notifyIcon");
            this.notifyIcon = notifyIcon;
        }

        /// <summary>Swaps the icon only when a gauge moved by at least one pixel. Never throws.</summary>
        public void Update(UsageSample sample)
        {
            if (disposed) return;
            try
            {
                int size = TraySize();
                int[] fill = FillHeights(sample, size);
                bool same = curHandle != IntPtr.Zero && size == lastSize;
                for (int i = 0; same && i < fill.Length; i++) same = fill[i] == lastFill[i];
                if (same) return;
                using (Bitmap bmp = Render(size, fill))
                {
                    IntPtr h = bmp.GetHicon();
                    Icon next;
                    try
                    {
                        next = Icon.FromHandle(h);
                        // NotifyIcon keeps using the current icon: swap first, then free the old one.
                        notifyIcon.Icon = next;
                    }
                    catch
                    {
                        NativeMethods.DestroyIcon(h);
                        throw;
                    }
                    FreeCurrent();
                    curIcon = next;
                    curHandle = h;
                }
                lastSize = size;
                Array.Copy(fill, lastFill, fill.Length);
            }
            catch (Exception ex)
            {
                Log.Error("Tray icon update failed", ex);
            }
        }

        internal static int[] FillHeights(UsageSample sample, int size)
        {
            int height = GlyphArea(size).Height;
            int[] fill = new int[UsageSample.MetricCount];
            for (int i = 0; i < fill.Length; i++) fill[i] = BarsGlyph.FillHeight(sample.Percent((Metric)i), height);
            return fill;
        }

        /// <summary>The icon on a transparent size x size bitmap. The caller owns it.</summary>
        internal static Bitmap Render(int size, int[] fillHeights)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                BarsGlyph.Draw(g, GlyphArea(size), fillHeights);
            }
            return bmp;
        }

        private static Rectangle GlyphArea(int size)
        {
            int pad = Math.Max(1, size / 16);
            return new Rectangle(pad, pad, size - 2 * pad, size - 2 * pad);
        }

        /// <summary>Small icon size: 16 scaled by the primary monitor DPI.</summary>
        private static int TraySize()
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            int dpi = NativeMethods.GetDpiForPoint(new Point(b.X + b.Width / 2, b.Y + b.Height / 2));
            return Math.Max(16, Theme.Scale(16, dpi));
        }

        private void FreeCurrent()
        {
            if (curHandle == IntPtr.Zero) return;
            curIcon.Dispose();
            NativeMethods.DestroyIcon(curHandle);
            curIcon = null;
            curHandle = IntPtr.Zero;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            FreeCurrent();
        }
    }
}

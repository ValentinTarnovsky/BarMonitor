using System;
using System.Drawing;
using BarMonitor.Interop;

namespace BarMonitor.Taskbar
{
    /// <summary>Where the primary taskbar and its notification area are right now, in physical pixels.</summary>
    public sealed class TaskbarLayout
    {
        private const string TaskbarClass = "Shell_TrayWnd";
        private const string NotifyAreaClass = "TrayNotifyWnd";

        public IntPtr Handle;
        public Rectangle Bounds;

        /// <summary>From the overflow arrow to the end of the bar.</summary>
        public Rectangle NotifyArea;
        public int Dpi;

        /// <summary>Null while there is no taskbar (Explorer restarting) or it cannot host the widget.</summary>
        public static TaskbarLayout Find()
        {
            IntPtr bar = NativeMethods.FindWindow(TaskbarClass, null);
            if (bar == IntPtr.Zero) return null;
            IntPtr notify = NativeMethods.FindWindowEx(bar, IntPtr.Zero, NotifyAreaClass, null);
            if (notify == IntPtr.Zero) return null;
            NativeMethods.RECT barRect;
            NativeMethods.RECT notifyRect;
            if (!NativeMethods.GetWindowRect(bar, out barRect) || !NativeMethods.GetWindowRect(notify, out notifyRect)) return null;
            TaskbarLayout layout = new TaskbarLayout();
            layout.Handle = bar;
            layout.Bounds = barRect.ToRectangle();
            layout.NotifyArea = notifyRect.ToRectangle();
            layout.Dpi = (int)NativeMethods.GetDpiForWindow(bar);
            if (layout.Dpi <= 0) layout.Dpi = 96;
            return layout;
        }

        /// <summary>
        /// Widget rectangle relative to the taskbar: full height, right edge against the overflow
        /// arrow. Empty on a vertical taskbar or when it does not fit.
        /// </summary>
        public static Rectangle PlaceWidget(Rectangle bar, Rectangle notifyArea, int width, int gap)
        {
            if (width <= 0 || bar.Height <= 0 || bar.Height >= bar.Width) return Rectangle.Empty;
            int left = notifyArea.Left - bar.Left - gap - width;
            if (left < 0) return Rectangle.Empty;
            return new Rectangle(left, 0, width, bar.Height);
        }
    }
}

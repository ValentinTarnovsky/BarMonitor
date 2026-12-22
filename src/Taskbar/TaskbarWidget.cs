using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using BarMonitor.App;
using BarMonitor.Interop;
using BarMonitor.Model;
using BarMonitor.Monitor;
using BarMonitor.Ui;
using Microsoft.Win32;

namespace BarMonitor.Taskbar
{
    /// <summary>
    /// The figures next to the overflow arrow. It is a layered child window of the taskbar, so it
    /// hides, moves and stacks with it (auto-hide, full screen games) without any extra work. Windows
    /// 11 has no official way to add content there, so a slow timer keeps it in place: it follows
    /// the notification area as icons come and go and comes back after Explorer restarts.
    /// </summary>
    public sealed class TaskbarWidget : NativeWindow, IDisposable
    {
        private const int SyncMs = 250;
        private const int Gap = 2;                       // at 96 DPI
        private const int WS_EX_NOPARENTNOTIFY = 0x4;
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string LightTaskbarValue = "SystemUsesLightTheme";

        private readonly UsageModel model;
        private readonly Timer timer;
        private readonly List<WidgetCell> cells = new List<WidgetCell>(UsageSample.MetricCount);
        private WidgetRenderer renderer;
        private IntPtr parent;
        private Rectangle placed;
        private Rectangle screenBounds;
        private string drawnKey;
        private bool hover;
        private bool pressed;
        private bool syncing;
        private bool createFailed;
        private bool reachable = true;
        private bool disposed;

        /// <summary>Left click; the argument is the top center of the widget, in screen pixels.</summary>
        public event Action<Point> Clicked;

        /// <summary>Right click, at the cursor.</summary>
        public event Action<Point> MenuRequested;

        /// <summary>IsReachable changed.</summary>
        public event EventHandler ReachableChanged;

        public TaskbarWidget(UsageModel model)
        {
            if (model == null) throw new ArgumentNullException("model");
            this.model = model;
            model.SampleChanged += OnModelChanged;
            model.SettingsChanged += OnModelChanged;
            timer = new Timer();
            timer.Interval = SyncMs;
            timer.Tick += OnModelChanged;
            timer.Start();
            Sync();
        }

        /// <summary>
        /// False when there is nothing to click in the taskbar: every figure is off, or it does not
        /// fit. Stays as it was while Explorer restarts, because the widget comes back by itself.
        /// </summary>
        public bool IsReachable
        {
            get { return reachable; }
        }

        private void OnModelChanged(object sender, EventArgs e)
        {
            Sync();
        }

        /// <summary>Creates, moves, redraws or removes the window so it matches the model and the taskbar.</summary>
        private void Sync()
        {
            // Window calls below can pump messages and re-enter through the timer.
            if (disposed || syncing) return;
            syncing = true;
            bool before = reachable;
            try
            {
                SyncCore();
            }
            catch (Exception ex)
            {
                Log.Error("Taskbar widget update failed", ex);
            }
            finally
            {
                syncing = false;
            }
            EventHandler handler = ReachableChanged;
            if (reachable != before && handler != null) handler(this, EventArgs.Empty);
        }

        private void SyncCore()
        {
            CollectCells(model, cells);
            if (cells.Count == 0)
            {
                Remove();
                reachable = false;
                return;
            }
            TaskbarLayout bar = TaskbarLayout.Find();
            if (bar == null)
            {
                Remove();
                return;
            }
            if (Handle != IntPtr.Zero && parent != bar.Handle) Remove();
            if (renderer == null || renderer.Dpi != bar.Dpi)
            {
                if (renderer != null) renderer.Dispose();
                renderer = new WidgetRenderer(bar.Dpi);
                drawnKey = null;
            }

            Rectangle target = TaskbarLayout.PlaceWidget(bar.Bounds, bar.NotifyArea,
                renderer.MeasureWidth(cells), Theme.Scale(Gap, bar.Dpi));
            if (target.IsEmpty)
            {
                Remove();
                reachable = false;
                return;
            }
            reachable = Handle != IntPtr.Zero || Create(bar.Handle, target);
            if (!reachable) return;

            screenBounds = new Rectangle(bar.Bounds.X + target.X, bar.Bounds.Y + target.Y, target.Width, target.Height);
            bool resized = target.Size != placed.Size;
            bool onTop = NativeMethods.GetWindow(bar.Handle, NativeMethods.GW_CHILD) == Handle;
            if (target != placed || !onTop)
            {
                NativeMethods.SetWindowPos(Handle, IntPtr.Zero, target.X, target.Y, target.Width, target.Height,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                placed = target;
            }

            bool light = IsTaskbarLight();
            string key = DrawKey(light);
            if (!resized && key == drawnKey) return;
            using (Bitmap bmp = renderer.Render(cells, target.Size, light, hover, pressed))
            {
                if (Push(bmp)) drawnKey = key;
            }
        }

        /// <summary>The figures to show, in display order.</summary>
        internal static void CollectCells(UsageModel model, List<WidgetCell> result)
        {
            result.Clear();
            for (int i = 0; i < UsageSample.MetricCount; i++)
            {
                Metric metric = (Metric)i;
                if (!model.IsShown(metric)) continue;
                WidgetCell cell = new WidgetCell();
                cell.Label = Strings.Name(metric);
                cell.Value = UsageText.Percent(model.Sample.Percent(metric));
                cell.Level = model.Level(metric);
                result.Add(cell);
            }
        }

        /// <summary>Everything that changes the picture; equal keys mean no redraw is needed.</summary>
        private string DrawKey(bool light)
        {
            StringBuilder sb = new StringBuilder(64);
            sb.Append(light ? 'L' : 'D').Append(hover ? 'h' : '-').Append(pressed ? 'p' : '-');
            foreach (WidgetCell c in cells) sb.Append('|').Append(c.Label).Append(c.Value).Append((int)c.Level);
            return sb.ToString();
        }

        private bool Create(IntPtr taskbar, Rectangle target)
        {
            CreateParams cp = new CreateParams();
            cp.Caption = AppConstants.AppName;
            cp.Parent = taskbar;
            cp.X = target.X;
            cp.Y = target.Y;
            cp.Width = target.Width;
            cp.Height = target.Height;
            cp.Style = NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_CLIPSIBLINGS;
            cp.ExStyle = NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW
                | NativeMethods.WS_EX_NOACTIVATE | WS_EX_NOPARENTNOTIFY;
            try
            {
                CreateHandle(cp);
            }
            catch (Exception ex)
            {
                // Retried on every tick, so only the first failure of a series is logged.
                if (!createFailed) Log.Error("Could not create the taskbar widget", ex);
                createFailed = true;
                return false;
            }
            createFailed = false;
            parent = taskbar;
            placed = Rectangle.Empty;
            drawnKey = null;
            hover = false;
            pressed = false;
            Log.Info("Widget created in the taskbar at " + target);
            return true;
        }

        private void Remove()
        {
            if (Handle != IntPtr.Zero) DestroyHandle();
            parent = IntPtr.Zero;
            placed = Rectangle.Empty;
            drawnKey = null;
        }

        private bool Push(Bitmap bmp)
        {
            IntPtr dc = NativeMethods.CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            IntPtr bits = IntPtr.Zero;
            IntPtr old = IntPtr.Zero;
            try
            {
                bits = bmp.GetHbitmap(Color.FromArgb(0));
                old = NativeMethods.SelectObject(dc, bits);
                NativeMethods.SIZE size = new NativeMethods.SIZE(bmp.Width, bmp.Height);
                NativeMethods.POINT origin = new NativeMethods.POINT(0, 0);
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;
                bool ok = NativeMethods.UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size,
                    dc, ref origin, 0, ref blend, NativeMethods.ULW_ALPHA);
                if (!ok)
                {
                    Log.Warn("UpdateLayeredWindow failed, error "
                        + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
                }
                return ok;
            }
            finally
            {
                if (old != IntPtr.Zero) NativeMethods.SelectObject(dc, old);
                if (bits != IntPtr.Zero) NativeMethods.DeleteObject(bits);
                NativeMethods.DeleteDC(dc);
            }
        }

        private static bool IsTaskbarLight()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, false))
            {
                object value = key == null ? null : key.GetValue(LightTaskbarValue);
                return value is int && (int)value != 0;
            }
        }

        protected override void WndProc(ref Message m)
        {
            try
            {
                switch (m.Msg)
                {
                    case NativeMethods.WM_MOUSEACTIVATE:
                        // A click must not steal the focus, or the open panel would close and reopen.
                        m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
                        return;
                    case NativeMethods.WM_SETCURSOR:
                        Cursor.Current = Cursors.Default;
                        m.Result = (IntPtr)1;
                        return;
                    case NativeMethods.WM_MOUSEMOVE:
                        if (!hover)
                        {
                            hover = true;
                            TrackLeave(m.HWnd);
                            Sync();
                        }
                        break;
                    case NativeMethods.WM_MOUSELEAVE:
                        hover = false;
                        pressed = false;
                        Sync();
                        break;
                    case NativeMethods.WM_LBUTTONDOWN:
                        pressed = true;
                        Sync();
                        break;
                    case NativeMethods.WM_LBUTTONUP:
                        if (pressed)
                        {
                            pressed = false;
                            Sync();
                            Raise(Clicked, new Point(screenBounds.X + screenBounds.Width / 2, screenBounds.Y));
                        }
                        break;
                    case NativeMethods.WM_RBUTTONUP:
                        // Not passed on: the default handler would also open the taskbar's own menu.
                        Raise(MenuRequested, Cursor.Position);
                        return;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Taskbar widget message 0x" + m.Msg.ToString("X4", CultureInfo.InvariantCulture) + " failed", ex);
            }
            base.WndProc(ref m);
        }

        private static void TrackLeave(IntPtr hwnd)
        {
            NativeMethods.TRACKMOUSEEVENT e = new NativeMethods.TRACKMOUSEEVENT();
            e.cbSize = Marshal.SizeOf(typeof(NativeMethods.TRACKMOUSEEVENT));
            e.dwFlags = NativeMethods.TME_LEAVE;
            e.hwndTrack = hwnd;
            NativeMethods.TrackMouseEvent(ref e);
        }

        private static void Raise(Action<Point> handler, Point p)
        {
            if (handler != null) handler(p);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            model.SampleChanged -= OnModelChanged;
            model.SettingsChanged -= OnModelChanged;
            timer.Dispose();
            Remove();
            if (renderer != null) renderer.Dispose();
        }
    }
}

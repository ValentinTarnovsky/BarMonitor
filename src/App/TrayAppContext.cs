using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using BarMonitor.Interop;
using BarMonitor.Model;
using BarMonitor.Monitor;
using BarMonitor.Taskbar;
using BarMonitor.Ui;

namespace BarMonitor.App
{
    /// <summary>
    /// The running app: the taskbar widget with its menu, the panel on demand and the hidden IPC
    /// window. The tray icon is only a fallback for when the widget cannot be clicked. Owns every
    /// long-lived object and tears them down in a fixed order.
    /// </summary>
    public sealed class TrayAppContext : ApplicationContext
    {
        private const string LogFileName = "BarMonitor.log";
        private const int ReopenGuardMs = 400;
        private const int PanelMargin = 12;          // at 96 DPI
        private const int ErrorCancelled = 1223;

        private readonly LaunchOptions options;
        private readonly SynchronizationContext ui;
        private readonly SingleInstance instance;

        private SettingsStore store;
        private Settings settings;
        private Autostart autostart;
        private UsageModel model;
        private UsageSampler sampler;
        private UiCallbacks callbacks;
        private MessageWindow messageWindow;
        private NotifyIcon notifyIcon;
        private TrayIconRenderer iconRenderer;
        private TrayMenu trayMenu;
        private TaskbarWidget widget;

        private PanelForm panel;
        private bool suppressOpen;
        private long lastPanelCloseMs = -10 * ReopenGuardMs;
        private bool exiting;

        /// <param name="ui">The UI thread's context (installed by Program before Application.Run).</param>
        /// <param name="instance">The owned instance mutex; disposed on exit, on this thread.</param>
        public TrayAppContext(LaunchOptions options, SynchronizationContext ui, SingleInstance instance)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (ui == null) throw new ArgumentNullException("ui");
            this.options = options;
            this.ui = ui;
            this.instance = instance;
            try
            {
                Build();
            }
            catch
            {
                // Do not leave a ghost tray icon, the widget or the IPC window behind.
                TearDown();
                throw;
            }
        }

        private void Build()
        {
            store = new SettingsStore(AppPaths.SettingsDir);
            settings = store.Load();
            if (settings.VerboseLog && !Log.IsVerbose) Log.Init(AppPaths.LogDir, LogFileName, true);
            Log.Info("Settings: " + store.FilePath);

            autostart = Autostart.CreateDefault();
            model = new UsageModel(settings, CpuReader.ReadName(), store.Save);
            model.SampleChanged += OnSampleChanged;
            model.SettingsChanged += OnSettingsChanged;

            callbacks = new UiCallbacks();
            // Deferred: the menu is still closing while its item's Click runs.
            callbacks.OpenPanel = () => Post(() => ShowPanel(Cursor.Position));
            callbacks.OpenTaskManager = OpenTaskManager;
            callbacks.IsAutostartEnabled = autostart.IsEnabled;
            callbacks.SetAutostart = SetAutostart;
            callbacks.Exit = () => Post(ExitThread);

            messageWindow = new MessageWindow(AppConstants.IpcWindowTitle);
            messageWindow.CommandReceived += OnIpcCommand;

            notifyIcon = new NotifyIcon();
            iconRenderer = new TrayIconRenderer(notifyIcon);
            notifyIcon.MouseDown += OnTrayMouseDown;
            notifyIcon.MouseClick += OnTrayMouseClick;
            trayMenu = new TrayMenu(model, callbacks);
            notifyIcon.ContextMenuStrip = trayMenu.Strip;

            widget = new TaskbarWidget(model);
            widget.Clicked += OnWidgetClicked;
            widget.MenuRequested += OnWidgetMenu;
            widget.ReachableChanged += (s, e) => UpdateTrayIcon();
            UpdateTrayIcon();

            sampler = new UsageSampler(ui, settings.IntervalMs, model.Push);
            sampler.Start();

            InitAutostartOnFirstRun();
            if (options.Show) Post(() => ShowPanel(DefaultAnchor()));
            Log.Info("Ready");
        }

        private void InitAutostartOnFirstRun()
        {
            if (settings.AutostartInitialized) return;
            // A private data folder (tests, portable use) always looks like a first run: it must
            // not write the real Run key.
            if (!string.IsNullOrEmpty(options.DataDir)) return;
            if (autostart.HasExistingEntry())
            {
                // Fresh or lost settings must not undo an earlier choice, Task Manager's included.
                Log.Info("First run: an autostart entry already exists, leaving it as it is");
            }
            else
            {
                autostart.Enable();
            }
            settings.AutostartInitialized = true;
            store.Save(settings);
        }

        private void SetAutostart(bool enable)
        {
            if (enable) autostart.Enable();
            else autostart.Disable();
        }

        private void OnSampleChanged(object sender, EventArgs e)
        {
            UpdateTrayIcon();
        }

        /// <summary>Shows the tray icon only while the widget is not there to be clicked.</summary>
        private void UpdateTrayIcon()
        {
            if (exiting) return;
            bool needed = !widget.IsReachable;
            if (needed)
            {
                // The icon must exist before Visible = true, or the shell shows an empty slot.
                iconRenderer.Update(model.Sample);
                string text = UsageText.Tooltip(model.Sample);
                if (notifyIcon.Text != text) notifyIcon.Text = text;
            }
            if (notifyIcon.Visible != needed) notifyIcon.Visible = needed;
        }

        private void OnSettingsChanged(object sender, EventArgs e)
        {
            if (sampler != null) sampler.SetInterval(settings.IntervalMs);
        }

        private static void OpenTaskManager()
        {
            try
            {
                // Through the shell: Task Manager may ask for elevation.
                using (Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true })) { }
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode != ErrorCancelled) Log.Error("Could not open Task Manager", ex);
            }
        }

        // ---- clicks ----------------------------------------------------------------------------

        private void OnTrayMouseDown(object sender, MouseEventArgs e)
        {
            // The click that closes the panel (by deactivating it) must not reopen it.
            if (e.Button == MouseButtons.Left && e.Clicks <= 1) suppressOpen = IsPanelOpenOrJustClosed();
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            bool close = suppressOpen;
            suppressOpen = false;
            if (close) ClosePanel();
            else ShowPanel(Cursor.Position);
        }

        private void OnWidgetClicked(Point anchor)
        {
            // Deferred: not from inside the widget's own window procedure.
            Post(delegate
            {
                if (IsPanelOpenOrJustClosed()) ClosePanel();
                else ShowPanel(anchor);
            });
        }

        private void OnWidgetMenu(Point cursor)
        {
            Post(delegate
            {
                // Without a foreground window of ours the menu would stay open after a click elsewhere.
                NativeMethods.SetForegroundWindow(messageWindow.Handle);
                trayMenu.Strip.Show(cursor, ToolStripDropDownDirection.AboveLeft);
            });
        }

        // ---- panel -----------------------------------------------------------------------------

        private static Point DefaultAnchor()
        {
            return PopupPlacement.DefaultAnchor(Screen.PrimaryScreen.WorkingArea);
        }

        private bool IsPanelOpenOrJustClosed()
        {
            return (panel != null && !panel.IsDisposed && panel.Visible)
                || Clock.NowMs - lastPanelCloseMs < ReopenGuardMs;
        }

        private void ShowPanel(Point anchor)
        {
            if (exiting) return;
            ClosePanel();
            int dpi = NativeMethods.GetDpiForPoint(anchor);
            Screen screen = Screen.FromPoint(anchor);
            Rectangle rect = PopupPlacement.Compute(anchor, screen.Bounds, screen.WorkingArea,
                PanelForm.GetSize(dpi), Theme.Scale(PanelMargin, dpi));
            PanelForm form = new PanelForm(model, callbacks, dpi, rect);
            form.FormClosed += OnPanelClosed;
            panel = form;
            form.ShowInFront();
        }

        private void ClosePanel()
        {
            if (panel != null && !panel.IsDisposed) panel.Close();
        }

        private void OnPanelClosed(object sender, FormClosedEventArgs e)
        {
            lastPanelCloseMs = Clock.NowMs;
            PanelForm form = (PanelForm)sender;
            form.FormClosed -= OnPanelClosed;
            if (panel == form) panel = null;
            // Not inside its own FormClosed: dispose once the close has fully unwound.
            Post(form.Dispose);
        }

        // ---- IPC, exit -------------------------------------------------------------------------

        private void OnIpcCommand(string text)
        {
            IpcCommand command;
            if (!CommandLine.TryParseIpc(text, out command))
            {
                Log.Warn("IPC: ignored invalid command \"" + ConsoleHelper.ToAscii(text) + "\"");
                return;
            }
            Log.Info("IPC: " + command);
            // MessageWindow already deferred this out of its WndProc.
            if (command == IpcCommand.Exit) ExitThread();
            else ShowPanel(DefaultAnchor());
        }

        private void Post(Action action)
        {
            ui.Post(delegate
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Log.Error("Deferred action failed", ex);
                }
            }, null);
        }

        protected override void ExitThreadCore()
        {
            if (!exiting)
            {
                Log.Info("Exiting");
                TearDown();
            }
            base.ExitThreadCore();
        }

        /// <summary>Fixed teardown order; every step tolerates a partly built context.</summary>
        private void TearDown()
        {
            if (exiting) return;
            exiting = true;
            Step("tray icon", delegate
            {
                if (notifyIcon == null) return;
                notifyIcon.Visible = false;
                notifyIcon.Dispose();
            });
            Step("widget", delegate { if (widget != null) widget.Dispose(); });
            Step("panel", delegate { if (panel != null) panel.Dispose(); });
            Step("tray menu", delegate { if (trayMenu != null) trayMenu.Dispose(); });
            Step("tray icon renderer", delegate { if (iconRenderer != null) iconRenderer.Dispose(); });
            Step("sampler", delegate { if (sampler != null) sampler.Dispose(); });
            Step("message window", delegate { if (messageWindow != null) messageWindow.Dispose(); });
            Step("instance", delegate { if (instance != null) instance.Dispose(); });
        }

        private static void Step(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.Error("Teardown: " + what + " failed", ex);
            }
        }
    }
}

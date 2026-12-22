using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using BarMonitor.App;
using BarMonitor.Interop;
using BarMonitor.Model;
using BarMonitor.Monitor;

namespace BarMonitor.Ui
{
    /// <summary>What the panel and the menu need from the app beyond the model. Null members are skipped.</summary>
    public sealed class UiCallbacks
    {
        public Action OpenPanel;
        public Action OpenTaskManager;
        public Func<bool> IsAutostartEnabled;
        public Action<bool> SetAutostart;
        public Action Exit;
    }

    /// <summary>
    /// The borderless dark panel: live figures with their graphs, and every setting. Created for
    /// each show and bound to the model until it is closed.
    /// </summary>
    public sealed class PanelForm : Form
    {
        private const int ForegroundPollMs = 250;

        private readonly UsageModel model;
        private readonly UiCallbacks callbacks;
        private readonly Theme theme;
        private readonly MetricCard[] cards = new MetricCard[UsageSample.MetricCount];
        private readonly ChipGroup showChips;
        private readonly ChipGroup intervalChips;
        private readonly ToggleRow highlight;
        private readonly ToggleRow autostart;
        private readonly LinkRow taskManager;
        private readonly Timer foregroundTimer = new Timer();
        private IntPtr foregroundAtOpen;
        private bool closing;

        /// <summary>Offscreen renders and tests: show without taking activation, never close by itself.</summary>
        internal bool Offscreen;

        /// <param name="dpi">Effective DPI of the target monitor.</param>
        /// <param name="bounds">Final bounds in physical pixels (see GetSize).</param>
        public PanelForm(UsageModel model, UiCallbacks callbacks, int dpi, Rectangle bounds)
        {
            if (model == null) throw new ArgumentNullException("model");
            if (callbacks == null) throw new ArgumentNullException("callbacks");
            this.model = model;
            this.callbacks = callbacks;
            theme = Theme.ForDpi(dpi);

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Theme.Background;
            Text = Strings.PanelTitle;
            Bounds = bounds;

            for (int i = 0; i < cards.Length; i++)
            {
                Rectangle r = Theme.FirstCardBounds;
                r.Offset(0, i * Theme.CardPitch);
                cards[i] = new MetricCard(theme, model, (Metric)i);
                cards[i].Bounds = theme.S(r);
                Controls.Add(cards[i]);
            }

            showChips = new ChipGroup(theme, new[] { Strings.Cpu, Strings.Memory, Strings.Gpu });
            showChips.Bounds = theme.S(Theme.ShowChipsBounds);
            showChips.ChipClicked += i => Guard("show metric", () => model.SetShown((Metric)i, !model.IsShown((Metric)i)));

            intervalChips = new ChipGroup(theme, Array.ConvertAll(Settings.Intervals,
                ms => UsageText.Interval(ms, CultureInfo.CurrentCulture)));
            intervalChips.Bounds = theme.S(Theme.IntervalChipsBounds);
            intervalChips.ChipClicked += i => Guard("interval", () => model.SetInterval(Settings.Intervals[i]));

            highlight = new ToggleRow(theme, Strings.HighlightHigh);
            highlight.Bounds = theme.S(Theme.HighlightBounds);
            highlight.Toggled += on => Guard("highlight", () => model.SetHighlightHigh(on));

            autostart = new ToggleRow(theme, Strings.Autostart);
            autostart.Bounds = theme.S(Theme.AutostartBounds);
            autostart.Toggled += on => Guard("autostart", () => ChangeAutostart(on));

            taskManager = new LinkRow(theme, Strings.OpenTaskManager);
            taskManager.Bounds = theme.S(Theme.LinkBounds);
            taskManager.Click += (s, e) => Guard("task manager", () => { if (callbacks.OpenTaskManager != null) callbacks.OpenTaskManager(); });

            Controls.AddRange(new Control[] { showChips, intervalChips, highlight, autostart, taskManager });
            ReadSettings();
            Guard("autostart state", () => autostart.Checked = callbacks.IsAutostartEnabled != null && callbacks.IsAutostartEnabled());
            ResumeLayout(false);

            foregroundTimer.Interval = ForegroundPollMs;
            foregroundTimer.Tick += OnForegroundTick;
            model.SampleChanged += OnSampleChanged;
            model.SettingsChanged += OnSettingsChanged;
        }

        /// <summary>Panel size in physical pixels at the given DPI.</summary>
        public static Size GetSize(int dpi)
        {
            if (dpi < 48 || dpi > 960) dpi = 96;
            return new Size(Theme.Scale(Theme.PanelWidth, dpi), Theme.Scale(Theme.PanelHeight, dpi));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW;   // not in Alt-Tab
                cp.ClassStyle |= 0x20000;                       // CS_DROPSHADOW
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return Offscreen; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Windows 11 only; older systems reject the attributes, which is fine.
            int corner = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            int border = 0x003A3A3A;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_BORDER_COLOR, ref border, sizeof(int));
        }

        /// <summary>
        /// Shows the panel in front. Windows may refuse the foreground (--show from a script, for
        /// example) and then Deactivate never comes, so the foreground is watched instead.
        /// </summary>
        public void ShowInFront()
        {
            Show();
            Activate();
            NativeMethods.SetForegroundWindow(Handle);
            foregroundAtOpen = NativeMethods.GetForegroundWindow();
            if (foregroundAtOpen != Handle) foregroundTimer.Start();
        }

        private void OnForegroundTick(object sender, EventArgs e)
        {
            IntPtr now = NativeMethods.GetForegroundWindow();
            if (now == IntPtr.Zero || now == foregroundAtOpen) return;
            foregroundTimer.Stop();
            // Either it got the foreground after all (Deactivate takes over) or another window did.
            if (now != Handle) CloseLater();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            CloseLater();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                CloseLater();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                // Moved to a monitor with another DPI: the next show builds a panel for it.
                m.Result = IntPtr.Zero;
                CloseLater();
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                model.SampleChanged -= OnSampleChanged;
                model.SettingsChanged -= OnSettingsChanged;
                foregroundTimer.Dispose();
            }
            base.Dispose(disposing);
            if (disposing) theme.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            try
            {
                Graphics g = e.Graphics;
                Label(g, Strings.PanelTitle, theme.TitleFont, Theme.HeaderBounds, Theme.TextPrimary, TextFormatFlags.Default);
                Label(g, UsageText.HistorySpan(model.IntervalMs), theme.TextFont, Theme.HeaderBounds, Theme.TextSecondary, TextFormatFlags.Right);
                Label(g, Strings.ShowInBar, theme.TextFont, Theme.ShowLabelBounds, Theme.TextSecondary, TextFormatFlags.Default);
                Label(g, Strings.RefreshEvery, theme.TextFont, Theme.IntervalLabelBounds, Theme.TextSecondary, TextFormatFlags.Default);
                Theme.Fill(g, theme.S(Theme.DividerBounds), Theme.Border);
                Theme.Fill(g, theme.S(Theme.SecondDividerBounds), Theme.Border);
            }
            catch (Exception ex)
            {
                Log.Error("Panel paint failed", ex);
            }
        }

        private void Label(Graphics g, string text, Font font, Rectangle bounds96, Color color, TextFormatFlags extra)
        {
            Theme.DrawText(g, text, font, theme.S(bounds96), color, Theme.Background, extra);
        }

        private void OnSampleChanged(object sender, EventArgs e)
        {
            foreach (MetricCard card in cards) card.Invalidate();
        }

        private void OnSettingsChanged(object sender, EventArgs e)
        {
            ReadSettings();
            Invalidate(true);
        }

        private void ReadSettings()
        {
            for (int i = 0; i < UsageSample.MetricCount; i++) showChips.SetChecked(i, model.IsShown((Metric)i));
            for (int i = 0; i < Settings.Intervals.Length; i++) intervalChips.SetChecked(i, Settings.Intervals[i] == model.IntervalMs);
            highlight.Checked = model.HighlightHigh;
        }

        private void ChangeAutostart(bool on)
        {
            if (callbacks.SetAutostart != null) callbacks.SetAutostart(on);
            // Shows what the registry really holds, in case the write failed.
            if (callbacks.IsAutostartEnabled != null) autostart.Checked = callbacks.IsAutostartEnabled();
        }

        private void CloseLater()
        {
            if (Offscreen || closing || IsDisposed || !IsHandleCreated) return;
            BeginInvoke(new MethodInvoker(delegate
            {
                if (!IsDisposed && !closing) Close();
            }));
        }

        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.Error("Panel: " + what + " failed", ex);
            }
        }
    }
}

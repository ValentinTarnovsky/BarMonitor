using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using BarMonitor.App;
using BarMonitor.Model;
using BarMonitor.Monitor;

namespace BarMonitor.Ui
{
    /// <summary>Dark context menu of the widget (and of the fallback tray icon), refreshed every time it opens.</summary>
    public sealed class TrayMenu : IDisposable
    {
        private readonly UsageModel model;
        private readonly UiCallbacks callbacks;
        private readonly ContextMenuStrip strip;
        private readonly Font boldFont;
        private readonly ToolStripMenuItem[] showItems = new ToolStripMenuItem[UsageSample.MetricCount];
        private readonly ToolStripMenuItem[] intervalItems = new ToolStripMenuItem[Settings.Intervals.Length];
        private readonly ToolStripMenuItem highlightItem;
        private readonly ToolStripMenuItem autostartItem;
        private bool disposed;

        public TrayMenu(UsageModel model, UiCallbacks callbacks)
        {
            if (model == null) throw new ArgumentNullException("model");
            if (callbacks == null) throw new ArgumentNullException("callbacks");
            this.model = model;
            this.callbacks = callbacks;

            DarkMenuRenderer renderer = new DarkMenuRenderer();
            strip = new ContextMenuStrip();
            strip.Renderer = renderer;

            ToolStripMenuItem open = Item(Strings.MenuOpen, () => Call(callbacks.OpenPanel));
            boldFont = new Font(strip.Font, FontStyle.Bold);
            open.Font = boldFont;

            ToolStripMenuItem show = new ToolStripMenuItem(Strings.ShowInBar);
            show.DropDown.Renderer = renderer;
            for (int i = 0; i < showItems.Length; i++)
            {
                Metric metric = (Metric)i;
                showItems[i] = Item(Strings.Name(metric), () => model.SetShown(metric, !model.IsShown(metric)));
                show.DropDownItems.Add(showItems[i]);
            }

            ToolStripMenuItem interval = new ToolStripMenuItem(Strings.RefreshEvery);
            interval.DropDown.Renderer = renderer;
            for (int i = 0; i < intervalItems.Length; i++)
            {
                int ms = Settings.Intervals[i];
                intervalItems[i] = Item(UsageText.Interval(ms, CultureInfo.CurrentCulture), () => model.SetInterval(ms));
                interval.DropDownItems.Add(intervalItems[i]);
            }

            highlightItem = Item(Strings.HighlightHigh, () => model.SetHighlightHigh(!model.HighlightHigh));
            autostartItem = Item(Strings.Autostart, () =>
            {
                if (callbacks.SetAutostart != null) callbacks.SetAutostart(!autostartItem.Checked);
            });

            strip.Items.AddRange(new ToolStripItem[]
            {
                open,
                Item(Strings.OpenTaskManager, () => Call(callbacks.OpenTaskManager)),
                new ToolStripSeparator(),
                show,
                interval,
                highlightItem,
                new ToolStripSeparator(),
                autostartItem,
                new ToolStripSeparator(),
                Item(Strings.MenuExit, () => Call(callbacks.Exit))
            });
            strip.Opening += OnOpening;
        }

        /// <summary>The menu to assign to NotifyIcon.ContextMenuStrip.</summary>
        public ContextMenuStrip Strip
        {
            get { return strip; }
        }

        /// <summary>Re-reads the model and the autostart state (done on every Opening).</summary>
        internal void RefreshItems()
        {
            for (int i = 0; i < showItems.Length; i++) showItems[i].Checked = model.IsShown((Metric)i);
            for (int i = 0; i < intervalItems.Length; i++) intervalItems[i].Checked = Settings.Intervals[i] == model.IntervalMs;
            highlightItem.Checked = model.HighlightHigh;
            autostartItem.Checked = callbacks.IsAutostartEnabled != null && callbacks.IsAutostartEnabled();
        }

        private void OnOpening(object sender, CancelEventArgs e)
        {
            try
            {
                RefreshItems();
            }
            catch (Exception ex)
            {
                Log.Error("Tray menu refresh failed", ex);
            }
        }

        private static ToolStripMenuItem Item(string text, Action action)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Click += delegate
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Log.Error("Tray menu: \"" + ConsoleHelper.ToAscii(text) + "\" failed", ex);
                }
            };
            return item;
        }

        private static void Call(Action action)
        {
            if (action != null) action();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            strip.Opening -= OnOpening;
            strip.Dispose();
            boldFont.Dispose();
        }
    }
}

using System;
using BarMonitor.Monitor;

namespace BarMonitor.Model
{
    /// <summary>
    /// State behind the widget, the tray icon, the menu and the panel: the last sample, its history
    /// and the settings. UI thread only.
    /// </summary>
    public sealed class UsageModel
    {
        private readonly Settings settings;
        private readonly Action<Settings> save;
        private readonly UsageHistory[] history = new UsageHistory[UsageSample.MetricCount];

        /// <summary>A new sample arrived.</summary>
        public event EventHandler SampleChanged;

        /// <summary>The user changed what is shown, the interval or the highlight.</summary>
        public event EventHandler SettingsChanged;

        /// <param name="save">Persists the settings after each change; null keeps them in memory.</param>
        public UsageModel(Settings settings, string cpuName, Action<Settings> save)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            this.settings = settings;
            this.save = save;
            CpuName = cpuName ?? string.Empty;
            Sample = new UsageSample();
            for (int i = 0; i < history.Length; i++) history[i] = new UsageHistory();
        }

        /// <summary>Never null; all NaN before the first reading.</summary>
        public UsageSample Sample { get; private set; }

        public string CpuName { get; private set; }

        public int IntervalMs
        {
            get { return settings.IntervalMs; }
        }

        public bool HighlightHigh
        {
            get { return settings.HighlightHigh; }
        }

        public UsageHistory History(Metric metric)
        {
            return history[(int)metric];
        }

        public bool IsShown(Metric metric)
        {
            return settings.IsShown(metric);
        }

        /// <summary>Alert level of the current reading; always Normal when the highlight is off.</summary>
        public UsageLevel Level(Metric metric)
        {
            return settings.HighlightHigh ? UsageText.Level(Sample.Percent(metric)) : UsageLevel.Normal;
        }

        public void Push(UsageSample sample)
        {
            if (sample == null) return;
            Sample = sample;
            for (int i = 0; i < history.Length; i++) history[i].Add(sample.Percent((Metric)i));
            EventHandler handler = SampleChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void SetShown(Metric metric, bool shown)
        {
            if (settings.IsShown(metric) == shown) return;
            settings.SetShown(metric, shown);
            Commit();
        }

        public void SetInterval(int ms)
        {
            if (Array.IndexOf(Settings.Intervals, ms) < 0 || settings.IntervalMs == ms) return;
            settings.IntervalMs = ms;
            // Old points are spaced differently: keeping them would make the time label wrong.
            foreach (UsageHistory h in history) h.Clear();
            Commit();
        }

        public void SetHighlightHigh(bool on)
        {
            if (settings.HighlightHigh == on) return;
            settings.HighlightHigh = on;
            Commit();
        }

        private void Commit()
        {
            if (save != null) save(settings);
            EventHandler handler = SettingsChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}

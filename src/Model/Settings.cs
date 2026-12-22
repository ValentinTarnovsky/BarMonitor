using System;
using BarMonitor.Monitor;

namespace BarMonitor.Model
{
    /// <summary>
    /// Persisted user settings (settings.json). Plain read-write properties so JavaScriptSerializer
    /// can map them; it runs the constructor first, so keys missing from an older file keep the
    /// defaults set there.
    /// </summary>
    public sealed class Settings
    {
        private const int CurrentSchemaVersion = 1;
        private const int DefaultIntervalMs = 1000;

        /// <summary>Refresh intervals offered in the panel and the menu.</summary>
        public static readonly int[] Intervals = { 500, 1000, 2000, 5000 };

        public Settings()
        {
            SchemaVersion = CurrentSchemaVersion;
            ShowCpu = true;
            ShowMemory = true;
            ShowGpu = true;
            IntervalMs = DefaultIntervalMs;
            HighlightHigh = true;
        }

        public int SchemaVersion { get; set; }

        /// <summary>What the taskbar widget shows. With all three off the widget is not drawn.</summary>
        public bool ShowCpu { get; set; }
        public bool ShowMemory { get; set; }
        public bool ShowGpu { get; set; }

        /// <summary>One of Intervals.</summary>
        public int IntervalMs { get; set; }

        /// <summary>Amber and red figures when the use is high.</summary>
        public bool HighlightHigh { get; set; }

        /// <summary>True once the first run decided about the Run key, so a user choice is never overridden.</summary>
        public bool AutostartInitialized { get; set; }

        public bool VerboseLog { get; set; }

        public bool IsShown(Metric metric)
        {
            switch (metric)
            {
                case Metric.Cpu: return ShowCpu;
                case Metric.Memory: return ShowMemory;
                default: return ShowGpu;
            }
        }

        public void SetShown(Metric metric, bool shown)
        {
            switch (metric)
            {
                case Metric.Cpu: ShowCpu = shown; break;
                case Metric.Memory: ShowMemory = shown; break;
                default: ShowGpu = shown; break;
            }
        }

        /// <summary>Normalizes every field in place. Never throws.</summary>
        public void Validate()
        {
            if (SchemaVersion < CurrentSchemaVersion) SchemaVersion = CurrentSchemaVersion;
            if (Array.IndexOf(Intervals, IntervalMs) < 0) IntervalMs = DefaultIntervalMs;
        }
    }
}

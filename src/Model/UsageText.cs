using System;
using System.Globalization;
using BarMonitor.Monitor;
using BarMonitor.Ui;

namespace BarMonitor.Model
{
    public enum UsageLevel
    {
        Normal,
        High,
        Critical
    }

    /// <summary>How readings turn into text and alert levels. Pure.</summary>
    public static class UsageText
    {
        public const int HighPercent = 80;
        public const int CriticalPercent = 90;

        private const int NotifyIconMaxChars = 63;      // NotifyIcon.Text throws above this
        private const double Gb = 1024.0 * 1024 * 1024;

        /// <summary>"14%", or "-" when it cannot be read.</summary>
        public static string Percent(double value)
        {
            return double.IsNaN(value) ? "-" : Rounded(value).ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>Based on the rounded figure, so the color always agrees with the number on screen.</summary>
        public static UsageLevel Level(double value)
        {
            if (double.IsNaN(value)) return UsageLevel.Normal;
            int rounded = Rounded(value);
            if (rounded >= CriticalPercent) return UsageLevel.Critical;
            return rounded >= HighPercent ? UsageLevel.High : UsageLevel.Normal;
        }

        /// <summary>"8,6 de 31,9 GB" in the given culture.</summary>
        public static string Gigabytes(ulong used, ulong total, CultureInfo culture)
        {
            return string.Format(culture, Strings.GigabytesFormat, used / Gb, total / Gb);
        }

        /// <summary>Second line of a panel card.</summary>
        public static string Detail(Metric metric, UsageSample s, string cpuName, CultureInfo culture)
        {
            switch (metric)
            {
                case Metric.Cpu:
                    return cpuName ?? string.Empty;
                case Metric.Memory:
                    return s.MemoryTotalBytes == 0 ? string.Empty : Gigabytes(s.MemoryUsedBytes, s.MemoryTotalBytes, culture);
                default:
                    if (double.IsNaN(s.GpuPercent) && s.GpuName == null) return Strings.GpuUnavailable;
                    string name = s.GpuName ?? string.Empty;
                    if (s.GpuMemoryTotalBytes == 0) return name;
                    return name + " - " + Gigabytes(s.GpuMemoryUsedBytes, s.GpuMemoryTotalBytes, culture);
            }
        }

        /// <summary>"CPU 14%  Memoria 27%  GPU 3%".</summary>
        public static string Tooltip(UsageSample s)
        {
            string text = string.Format(CultureInfo.InvariantCulture, "{0} {1}  {2} {3}  {4} {5}",
                Strings.Cpu, Percent(s.CpuPercent), Strings.Memory, Percent(s.MemoryPercent), Strings.Gpu, Percent(s.GpuPercent));
            return text.Length > NotifyIconMaxChars ? text.Substring(0, NotifyIconMaxChars) : text;
        }

        /// <summary>Time covered by the graphs: "Último minuto", "Últimos 30 segundos", "Últimos 5 minutos".</summary>
        public static string HistorySpan(int intervalMs)
        {
            int seconds = intervalMs * UsageHistory.Capacity / 1000;
            if (seconds == 60) return Strings.LastMinute;
            return seconds < 60
                ? string.Format(CultureInfo.InvariantCulture, Strings.LastSecondsFormat, seconds)
                : string.Format(CultureInfo.InvariantCulture, Strings.LastMinutesFormat, seconds / 60);
        }

        /// <summary>"0,5 s", "1 s".</summary>
        public static string Interval(int ms, CultureInfo culture)
        {
            return (ms / 1000.0).ToString("0.#", culture) + " s";
        }

        private static int Rounded(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}

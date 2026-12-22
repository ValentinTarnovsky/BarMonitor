namespace BarMonitor.Monitor
{
    public enum Metric
    {
        Cpu = 0,
        Memory = 1,
        Gpu = 2
    }

    /// <summary>One reading of everything the app shows. Written once by the sampler, then read-only.</summary>
    public sealed class UsageSample
    {
        public const int MetricCount = 3;

        /// <summary>0..100, or NaN when it cannot be read.</summary>
        public double CpuPercent = double.NaN;
        public double MemoryPercent = double.NaN;
        public double GpuPercent = double.NaN;

        public ulong MemoryUsedBytes;
        public ulong MemoryTotalBytes;

        /// <summary>Null when there is no hardware GPU or no counters for it.</summary>
        public string GpuName;
        public ulong GpuMemoryUsedBytes;

        /// <summary>0 when the GPU has no meaningful memory of its own (integrated graphics).</summary>
        public ulong GpuMemoryTotalBytes;

        public double Percent(Metric metric)
        {
            switch (metric)
            {
                case Metric.Cpu: return CpuPercent;
                case Metric.Memory: return MemoryPercent;
                default: return GpuPercent;
            }
        }
    }
}

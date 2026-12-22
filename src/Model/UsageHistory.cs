namespace BarMonitor.Model
{
    /// <summary>The last readings of one metric, oldest first. Fixed size, no allocations after creation.</summary>
    public sealed class UsageHistory
    {
        public const int Capacity = 60;

        private readonly double[] values = new double[Capacity];
        private int start;
        private int count;

        public int Count
        {
            get { return count; }
        }

        /// <summary>0 is the oldest reading, Count - 1 the newest. NaN where nothing could be read.</summary>
        public double this[int index]
        {
            get { return values[(start + index) % Capacity]; }
        }

        public void Add(double value)
        {
            if (count < Capacity)
            {
                values[(start + count) % Capacity] = value;
                count++;
                return;
            }
            values[start] = value;
            start = (start + 1) % Capacity;
        }

        public void Clear()
        {
            start = 0;
            count = 0;
        }
    }
}

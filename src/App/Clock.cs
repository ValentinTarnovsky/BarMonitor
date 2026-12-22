using System.Diagnostics;

namespace BarMonitor.App
{
    /// <summary>
    /// Monotonic milliseconds since process start. Environment.TickCount wraps after 24.9 days and
    /// this app stays up for weeks.
    /// </summary>
    public static class Clock
    {
        private static readonly Stopwatch Watch = Stopwatch.StartNew();

        public static long NowMs
        {
            get { return Watch.ElapsedMilliseconds; }
        }
    }
}

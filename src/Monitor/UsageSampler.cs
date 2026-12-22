using System;
using System.Threading;
using BarMonitor.App;

namespace BarMonitor.Monitor
{
    /// <summary>
    /// Reads everything on its own thread and posts the result to the UI thread. The widget lives
    /// inside the taskbar and shares its input queue, so the UI thread must never wait on a counter.
    /// </summary>
    public sealed class UsageSampler : IDisposable
    {
        private const int PrimeMs = 300;
        private const int StopTimeoutMs = 2000;

        private readonly SynchronizationContext ui;
        private readonly Action<UsageSample> onSample;
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Thread thread;
        private volatile int intervalMs;
        private volatile bool stopping;
        private UsageSample latest;
        private int postPending;

        /// <param name="onSample">Called on the UI thread.</param>
        public UsageSampler(SynchronizationContext ui, int intervalMs, Action<UsageSample> onSample)
        {
            if (ui == null) throw new ArgumentNullException("ui");
            if (onSample == null) throw new ArgumentNullException("onSample");
            this.ui = ui;
            this.onSample = onSample;
            this.intervalMs = intervalMs;
            thread = new Thread(Loop);
            thread.Name = "usage sampler";
            thread.IsBackground = true;
        }

        public void Start()
        {
            thread.Start();
        }

        /// <summary>Applies right away, without waiting for the previous interval to end.</summary>
        public void SetInterval(int ms)
        {
            if (ms == intervalMs) return;
            intervalMs = ms;
            wake.Set();
        }

        private void Loop()
        {
            CpuReader cpu = new CpuReader();
            using (GpuReader gpu = new GpuReader())
            {
                // CPU and GPU are measured between two reads: the first one only sets the baseline.
                bool primed = false;
                while (!stopping)
                {
                    try
                    {
                        UsageSample s = new UsageSample();
                        s.CpuPercent = cpu.Read();
                        MemoryReader.Read(s);
                        gpu.Read(s);
                        if (primed) Post(s);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Usage read failed", ex);
                    }
                    int wait = primed ? intervalMs : PrimeMs;
                    primed = true;
                    wake.WaitOne(wait);
                }
            }
        }

        private void Post(UsageSample s)
        {
            Interlocked.Exchange(ref latest, s);
            // A busy UI thread gets the newest sample once, not a backlog.
            if (Interlocked.Exchange(ref postPending, 1) == 1) return;
            ui.Post(delegate
            {
                Interlocked.Exchange(ref postPending, 0);
                if (stopping) return;
                try
                {
                    onSample(Interlocked.CompareExchange(ref latest, null, null));
                }
                catch (Exception ex)
                {
                    Log.Error("Usage update failed", ex);
                }
            }, null);
        }

        public void Dispose()
        {
            if (stopping) return;
            stopping = true;
            wake.Set();
            // The event is only closed once the loop is done with it.
            if (!thread.IsAlive || thread.Join(StopTimeoutMs)) wake.Dispose();
            else Log.Warn("The usage sampler did not stop in time");
        }
    }
}

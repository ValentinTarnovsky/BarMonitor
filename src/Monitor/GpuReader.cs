using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using BarMonitor.App;

namespace BarMonitor.Monitor
{
    /// <summary>
    /// GPU use from the Windows "GPU Engine" performance counters, so it works with any vendor. Same
    /// rule as Task Manager: add up the processes on each engine (3D, copy, video...) and show the
    /// busiest engine. Not thread-safe: one thread owns it.
    /// </summary>
    public sealed class GpuReader : IDisposable
    {
        private const string EnginePath = @"\GPU Engine(*)\Utilization Percentage";
        private const string MemoryPath = @"\GPU Adapter Memory(*)\Dedicated Usage";
        private const int PDH_FMT_DOUBLE = 0x00000200;
        private const int PDH_MORE_DATA = unchecked((int)0x800007D2);
        private const uint PDH_CSTATUS_NEW_DATA = 1;     // 0 = valid data, 1 = valid new data
        private const ulong MinDedicatedBytes = 512UL * 1024 * 1024;
        private const long RetryMs = 30000;

        // PDH_FMT_COUNTERVALUE_ITEM_W in a 64-bit process: name pointer, status, double.
        private const int ItemSize = 24;
        private const int StatusOffset = 8;
        private const int ValueOffset = 16;

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern int PdhOpenQuery(string source, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern int PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        private static extern int PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern int PdhGetFormattedCounterArray(IntPtr counter, int format, ref int bufferSize, out int itemCount, IntPtr items);

        [DllImport("pdh.dll")]
        private static extern int PdhCloseQuery(IntPtr query);

        private readonly Dictionary<string, double> engines = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private IntPtr query;
        private IntPtr engineCounter;
        private IntPtr memoryCounter;
        private IntPtr buffer;
        private int bufferSize;
        private GpuAdapter main;
        private long nextOpenMs;
        private long nextAdapterScanMs;
        private bool disposed;

        /// <summary>Fills the GPU fields. The first call after opening only primes the counters.</summary>
        public void Read(UsageSample sample)
        {
            if (disposed) return;
            if (query == IntPtr.Zero && !Open()) return;
            if (PdhCollectQueryData(query) != 0) return;

            engines.Clear();
            bool any = ForEach(engineCounter, delegate(string name, double value)
            {
                string key = EngineKey(name);
                if (key == null) return;
                double sum;
                engines.TryGetValue(key, out sum);
                engines[key] = sum + value;
            });
            if (any) sample.GpuPercent = Busiest(engines.Values);

            string mainKey = main == null ? null : main.LuidKey;
            bool mainSeen = false;
            double used = 0;
            ForEach(memoryCounter, delegate(string name, double value)
            {
                if (mainKey == null || !name.StartsWith(mainKey, StringComparison.OrdinalIgnoreCase)) return;
                mainSeen = true;
                used += value;
            });
            if (!mainSeen) RescanAdapters();
            if (main == null) return;
            sample.GpuName = main.Name;
            if (!mainSeen || main.DedicatedBytes < MinDedicatedBytes) return;
            sample.GpuMemoryUsedBytes = (ulong)Math.Max(0, used);
            sample.GpuMemoryTotalBytes = main.DedicatedBytes;
        }

        /// <summary>
        /// "pid_10164_luid_0x00000000_0x0000F6AA_phys_0_eng_0_engtype_3D" to the part from "luid_"
        /// on, which identifies one engine of one GPU across processes.
        /// </summary>
        internal static string EngineKey(string instance)
        {
            if (instance == null) return null;
            int i = instance.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
            return i < 0 ? null : instance.Substring(i);
        }

        internal static double Busiest(IEnumerable<double> engineTotals)
        {
            double max = 0;
            foreach (double v in engineTotals)
            {
                if (v > max) max = v;
            }
            return max > 100 ? 100 : max;
        }

        private bool Open()
        {
            if (Clock.NowMs < nextOpenMs) return false;
            nextOpenMs = Clock.NowMs + RetryMs;
            try
            {
                int rc = PdhOpenQuery(null, IntPtr.Zero, out query);
                if (rc == 0) rc = PdhAddEnglishCounter(query, EnginePath, IntPtr.Zero, out engineCounter);
                if (rc != 0)
                {
                    Log.Warn("GPU counters are not available, PDH error 0x" + rc.ToString("X8", CultureInfo.InvariantCulture));
                    Close();
                    return false;
                }
                // The memory figure is a bonus: usage still works without it.
                if (PdhAddEnglishCounter(query, MemoryPath, IntPtr.Zero, out memoryCounter) != 0) memoryCounter = IntPtr.Zero;
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("GPU counters failed to open", ex);
                Close();
                return false;
            }
        }

        private void RescanAdapters()
        {
            // A driver update or a GPU reset hands out new LUIDs, so the list is not read only once.
            if (Clock.NowMs < nextAdapterScanMs) return;
            nextAdapterScanMs = Clock.NowMs + RetryMs;
            GpuAdapter found = GpuAdapters.PickMain(GpuAdapters.List());
            if (found == null) return;
            if (main == null || main.LuidKey != found.LuidKey) Log.Info("GPU: " + found.Name + " " + found.LuidKey);
            main = found;
        }

        /// <summary>Calls the action for every instance with valid data. False when there is none.</summary>
        private bool ForEach(IntPtr counter, Action<string, double> action)
        {
            if (counter == IntPtr.Zero) return false;
            int count;
            int size = bufferSize;
            int rc = PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE, ref size, out count, buffer);
            for (int attempt = 0; rc == PDH_MORE_DATA && attempt < 3; attempt++)
            {
                // Some slack, because processes come and go between the two calls.
                Grow(size + 4096);
                size = bufferSize;
                rc = PdhGetFormattedCounterArray(counter, PDH_FMT_DOUBLE, ref size, out count, buffer);
            }
            if (rc != 0) return false;
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                IntPtr item = IntPtr.Add(buffer, i * ItemSize);
                if ((uint)Marshal.ReadInt32(item, StatusOffset) > PDH_CSTATUS_NEW_DATA) continue;
                string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item));
                if (name == null) continue;
                any = true;
                action(name, BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, ValueOffset)));
            }
            return any;
        }

        private void Grow(int size)
        {
            if (size <= bufferSize) return;
            if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            buffer = IntPtr.Zero;
            bufferSize = 0;
            buffer = Marshal.AllocHGlobal(size);
            bufferSize = size;
        }

        private void Close()
        {
            if (query != IntPtr.Zero) PdhCloseQuery(query);
            query = IntPtr.Zero;
            engineCounter = IntPtr.Zero;
            memoryCounter = IntPtr.Zero;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Close();
            if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            buffer = IntPtr.Zero;
            bufferSize = 0;
        }
    }
}

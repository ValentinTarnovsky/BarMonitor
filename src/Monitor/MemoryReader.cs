using System.Runtime.InteropServices;

namespace BarMonitor.Monitor
{
    /// <summary>Physical memory in use, the same figure as Task Manager.</summary>
    public static class MemoryReader
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);

        /// <summary>Fills the memory fields; leaves them untouched on failure.</summary>
        public static void Read(UsageSample sample)
        {
            MEMORYSTATUSEX status = new MEMORYSTATUSEX();
            status.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            if (!GlobalMemoryStatusEx(ref status) || status.ullTotalPhys == 0) return;
            sample.MemoryTotalBytes = status.ullTotalPhys;
            sample.MemoryUsedBytes = status.ullTotalPhys - status.ullAvailPhys;
            sample.MemoryPercent = 100.0 * sample.MemoryUsedBytes / sample.MemoryTotalBytes;
        }
    }
}

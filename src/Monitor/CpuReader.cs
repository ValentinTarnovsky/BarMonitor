using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using BarMonitor.App;
using Microsoft.Win32;

namespace BarMonitor.Monitor
{
    /// <summary>
    /// Total CPU use between two reads, from GetSystemTimes. This is the "standard" processor time
    /// that Task Manager shows in current Windows 11 builds.
    /// </summary>
    public sealed class CpuReader
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        private bool primed;
        private long lastIdle;
        private long lastKernel;
        private long lastUser;

        /// <summary>0..100 since the previous call; NaN on the first call or on failure.</summary>
        public double Read()
        {
            long idle;
            long kernel;
            long user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return double.NaN;
            double percent = primed
                ? Percent(idle - lastIdle, kernel - lastKernel, user - lastUser)
                : double.NaN;
            primed = true;
            lastIdle = idle;
            lastKernel = kernel;
            lastUser = user;
            return percent;
        }

        /// <summary>Kernel time already includes idle time, so the total is kernel + user.</summary>
        internal static double Percent(long idle, long kernel, long user)
        {
            long total = kernel + user;
            if (total <= 0) return double.NaN;
            double value = 100.0 * (total - idle) / total;
            return value < 0 ? 0 : value > 100 ? 100 : value;
        }

        /// <summary>Marketing name without the noise, for example "Intel Core i7-11700F".</summary>
        public static string ReadName()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", false))
                {
                    return CleanName(key == null ? null : key.GetValue("ProcessorNameString") as string);
                }
            }
            catch (Exception ex)
            {
                Log.Warn("CPU name unknown: " + ex.Message);
                return string.Empty;
            }
        }

        internal static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string s = Regex.Replace(raw, @"\((R|TM|C)\)", " ", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"^\s*\d+th Gen\s+", " ", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"@.*$", " ");
            s = Regex.Replace(s, @"\b(CPU|Processor|\d+-Core)\b", " ", RegexOptions.IgnoreCase);
            return Regex.Replace(s, @"\s+", " ").Trim();
        }
    }
}

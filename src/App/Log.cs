using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace BarMonitor.App
{
    /// <summary>
    /// Small thread-safe file logger. Never throws.
    /// </summary>
    public static class Log
    {
        private const long MaxBytes = 1024 * 1024;
        private static readonly object Gate = new object();
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private static string filePath;
        private static bool verbose;

        /// <param name="directory">Folder for the log file. Created when missing.</param>
        /// <param name="fileName">For example "BarMonitor.log".</param>
        /// <param name="debugEnabled">True writes Debug lines too.</param>
        public static void Init(string directory, string fileName, bool debugEnabled)
        {
            lock (Gate)
            {
                verbose = debugEnabled;
                try
                {
                    Directory.CreateDirectory(directory);
                    filePath = Path.Combine(directory, fileName);
                }
                catch (Exception)
                {
                    filePath = null;
                }
            }
        }

        public static bool IsVerbose
        {
            get { return verbose; }
        }

        public static string FilePath
        {
            get { return filePath; }
        }

        public static void Debug(string message)
        {
            if (verbose) Write("DEBUG", message, null);
        }

        public static void Info(string message)
        {
            Write("INFO", message, null);
        }

        public static void Warn(string message)
        {
            Write("WARN", message, null);
        }

        public static void Error(string message)
        {
            Write("ERROR", message, null);
        }

        public static void Error(string message, Exception ex)
        {
            Write("ERROR", message, ex);
        }

        public static void Fatal(string message, Exception ex)
        {
            Write("FATAL", message, ex);
        }

        private static void Write(string level, string message, Exception ex)
        {
            string path = filePath;
            if (path == null) return;
            string line = string.Format(CultureInfo.InvariantCulture, "{0} [{1}] {2} {3}",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                Thread.CurrentThread.ManagedThreadId, level, message ?? string.Empty);
            if (ex != null) line = line + Environment.NewLine + ex;
            lock (Gate)
            {
                try
                {
                    Rotate(path);
                    File.AppendAllText(path, line + Environment.NewLine, Utf8);
                }
                catch (Exception)
                {
                    // Logging must never take the app down.
                }
            }
        }

        private static void Rotate(string path)
        {
            FileInfo info = new FileInfo(path);
            if (!info.Exists || info.Length < MaxBytes) return;
            string old = Path.ChangeExtension(path, ".old.log");
            if (File.Exists(old)) File.Delete(old);
            File.Move(path, old);
        }
    }
}

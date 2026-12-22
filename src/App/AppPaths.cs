using System;
using System.IO;
using System.Reflection;

namespace BarMonitor.App
{
    /// <summary>
    /// Where the app keeps its files. Call Configure once at startup, before anything reads a path.
    /// </summary>
    public static class AppPaths
    {
        private static string overrideDir;

        /// <param name="dataDirOverride">Folder from --data-dir, or null.</param>
        public static void Configure(string dataDirOverride)
        {
            overrideDir = string.IsNullOrEmpty(dataDirOverride) ? null : Path.GetFullPath(dataDirOverride);
        }

        /// <summary>Folder of settings.json (roaming profile).</summary>
        public static string SettingsDir
        {
            get
            {
                if (overrideDir != null) return overrideDir;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppConstants.AppName);
            }
        }

        /// <summary>Folder for logs and other machine-local state.</summary>
        public static string LocalDir
        {
            get
            {
                if (overrideDir != null) return overrideDir;
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppConstants.AppName);
            }
        }

        public static string LogDir
        {
            get { return Path.Combine(LocalDir, "logs"); }
        }

        /// <summary>Full path of the running exe.</summary>
        public static string ExePath
        {
            get
            {
                Assembly entry = Assembly.GetEntryAssembly();
                return entry != null ? entry.Location : Assembly.GetExecutingAssembly().Location;
            }
        }
    }
}

using System;
using System.IO;
using Microsoft.Win32;

namespace BarMonitor.App
{
    /// <summary>
    /// "Start with Windows" through the HKCU Run key, honoring the StartupApproved flag that Task
    /// Manager writes when the user disables a startup entry. Never throws; failures are logged.
    /// </summary>
    public sealed class Autostart
    {
        private const string RealRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RealApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string AutostartSwitch = "--autostart";

        private readonly string runKeyPath;
        private readonly string approvedKeyPath;
        private readonly string valueName;
        private readonly string exePath;

        /// <param name="runKeyPath">Run key, relative to HKCU.</param>
        /// <param name="approvedKeyPath">StartupApproved key, relative to HKCU.</param>
        public Autostart(string runKeyPath, string approvedKeyPath, string valueName, string exePath)
        {
            if (runKeyPath == null) throw new ArgumentNullException("runKeyPath");
            if (approvedKeyPath == null) throw new ArgumentNullException("approvedKeyPath");
            if (valueName == null) throw new ArgumentNullException("valueName");
            if (exePath == null) throw new ArgumentNullException("exePath");
            this.runKeyPath = runKeyPath;
            this.approvedKeyPath = approvedKeyPath;
            this.valueName = valueName;
            this.exePath = exePath;
        }

        /// <summary>The real Run and StartupApproved keys, for the running exe.</summary>
        public static Autostart CreateDefault()
        {
            return new Autostart(RealRunKeyPath, RealApprovedKeyPath, AppConstants.RunValueName, AppPaths.ExePath);
        }

        /// <summary>
        /// True only when the Run value points at this exe and Task Manager has not disabled it
        /// (StartupApproved absent, or bit 0 of its first byte clear).
        /// </summary>
        public bool IsEnabled()
        {
            try
            {
                string data;
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(runKeyPath, false))
                {
                    if (run == null) return false;
                    data = run.GetValue(valueName) as string;
                }
                string path = QuotedPath(data);
                if (path == null || !SamePath(path, exePath)) return false;

                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(approvedKeyPath, false))
                {
                    if (approved == null) return true;
                    byte[] state = approved.GetValue(valueName) as byte[];
                    return state == null || state.Length == 0 || (state[0] & 0x01) == 0;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Autostart: cannot read " + runKeyPath, ex);
                return false;
            }
        }

        /// <summary>
        /// True when a Run value or a StartupApproved value already exists for this name, which
        /// means someone already decided (Task Manager keeps a "disabled" flag even without a Run
        /// value). Read-only; false when the keys cannot be read.
        /// </summary>
        public bool HasExistingEntry()
        {
            try
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(runKeyPath, false))
                {
                    if (run != null && run.GetValue(valueName) != null) return true;
                }
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(approvedKeyPath, false))
                {
                    return approved != null && approved.GetValue(valueName) != null;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Autostart: cannot read " + runKeyPath, ex);
                return false;
            }
        }

        /// <summary>Writes the Run value and clears a Task Manager "disabled" flag.</summary>
        public void Enable()
        {
            try
            {
                using (RegistryKey run = Registry.CurrentUser.CreateSubKey(runKeyPath))
                {
                    if (run == null)
                    {
                        Log.Error("Autostart: cannot open " + runKeyPath);
                        return;
                    }
                    run.SetValue(valueName, "\"" + exePath + "\" " + AutostartSwitch, RegistryValueKind.String);
                }
                DeleteApprovedValue();
                Log.Info("Autostart: enabled for " + exePath);
            }
            catch (Exception ex)
            {
                Log.Error("Autostart: enable failed", ex);
            }
        }

        /// <summary>Deletes the Run value and the StartupApproved value.</summary>
        public void Disable()
        {
            try
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(runKeyPath, true))
                {
                    if (run != null) run.DeleteValue(valueName, false);
                }
                DeleteApprovedValue();
                Log.Info("Autostart: disabled");
            }
            catch (Exception ex)
            {
                Log.Error("Autostart: disable failed", ex);
            }
        }

        private void DeleteApprovedValue()
        {
            using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(approvedKeyPath, true))
            {
                if (approved != null) approved.DeleteValue(valueName, false);
            }
        }

        /// <summary>The path between the leading pair of quotes, or null when the data is not quoted.</summary>
        private static string QuotedPath(string data)
        {
            if (data == null) return null;
            string s = data.Trim();
            if (s.Length < 2 || s[0] != '"') return null;
            int end = s.IndexOf('"', 1);
            if (end <= 1) return null;
            return s.Substring(1, end - 1);
        }

        private static bool SamePath(string a, string b)
        {
            return string.Equals(NormalizePath(a), NormalizePath(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePath(string p)
        {
            string trimmed = p.Trim();
            try
            {
                return Path.GetFullPath(trimmed);
            }
            catch (Exception)
            {
                return trimmed;
            }
        }
    }
}

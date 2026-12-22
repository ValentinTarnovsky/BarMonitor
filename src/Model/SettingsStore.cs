using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using BarMonitor.App;

namespace BarMonitor.Model
{
    /// <summary>
    /// Reads and writes settings.json in one folder. Saves are atomic (temp file plus replace, with
    /// a .bak of the previous file) and a damaged file is set aside instead of crashing the app.
    /// </summary>
    public sealed class SettingsStore
    {
        private const string FileName = "settings.json";
        private const string CorruptPrefix = "settings.corrupt-";
        private const string CorruptSuffix = ".json";
        private const string StampFormat = "yyyyMMdd-HHmmss";
        private const int MaxCorruptFiles = 3;
        private const int IoRetries = 3;
        private const int IoRetryDelayMs = 50;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly string directory;
        private readonly string filePath;

        private enum ReadResult
        {
            Ok,
            /// <summary>Empty or not a settings object: set it aside.</summary>
            Corrupt,
            /// <summary>Could not be opened (locked, no access): leave it alone.</summary>
            Unreadable
        }

        /// <param name="directory">Folder of settings.json. Created on the first save.</param>
        public SettingsStore(string directory)
        {
            if (directory == null) throw new ArgumentNullException("directory");
            this.directory = directory;
            filePath = Path.Combine(directory, FileName);
        }

        /// <summary>Full path of settings.json.</summary>
        public string FilePath
        {
            get { return filePath; }
        }

        private string TempPath
        {
            get { return filePath + ".tmp"; }
        }

        private string BackupPath
        {
            get { return filePath + ".bak"; }
        }

        /// <summary>Never throws; always returns a validated object (defaults when nothing usable exists).</summary>
        public Settings Load()
        {
            try
            {
                return LoadCore();
            }
            catch (Exception ex)
            {
                Log.Error("Settings: load failed, using defaults", ex);
                return Defaults();
            }
        }

        /// <summary>Never throws; failures are logged and the previous file stays in place.</summary>
        public void Save(Settings settings)
        {
            if (settings == null)
            {
                Log.Warn("Settings: Save(null) ignored");
                return;
            }
            string tmp = TempPath;
            try
            {
                Directory.CreateDirectory(directory);
                string json = FormatJson(new JavaScriptSerializer().Serialize(settings));
                byte[] bytes = Utf8NoBom.GetBytes(json + "\r\n");
                using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                Commit(tmp);
                Log.Debug("Settings: saved " + filePath);
            }
            catch (Exception ex)
            {
                Log.Error("Settings: save failed for " + filePath, ex);
                TryDelete(tmp);
            }
        }

        private Settings LoadCore()
        {
            if (!File.Exists(filePath))
            {
                Log.Info("Settings: no file at " + filePath + ", using defaults");
                return Defaults();
            }

            Settings settings;
            ReadResult main = TryRead(filePath, out settings);
            if (main == ReadResult.Ok) return settings;
            if (main == ReadResult.Corrupt) Quarantine();

            if (File.Exists(BackupPath))
            {
                if (TryRead(BackupPath, out settings) == ReadResult.Ok)
                {
                    Log.Warn("Settings: loaded the backup " + BackupPath);
                    // The damaged file was moved away; put the good copy back so the next start finds it.
                    if (main == ReadResult.Corrupt) RestoreFromBackup();
                    return settings;
                }
                Log.Warn("Settings: the backup is not usable either");
            }
            Log.Warn("Settings: using defaults");
            return Defaults();
        }

        private static ReadResult TryRead(string path, out Settings settings)
        {
            settings = null;
            string text;
            try
            {
                text = ReadAllTextWithRetry(path);
            }
            catch (Exception ex)
            {
                Log.Error("Settings: cannot read " + path, ex);
                return ReadResult.Unreadable;
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                Log.Warn("Settings: " + path + " is empty");
                return ReadResult.Corrupt;
            }
            try
            {
                settings = new JavaScriptSerializer().Deserialize<Settings>(text);
            }
            catch (Exception ex)
            {
                Log.Warn("Settings: cannot parse " + path + ": " + ex.Message);
                settings = null;
                return ReadResult.Corrupt;
            }
            if (settings == null)
            {
                Log.Warn("Settings: " + path + " holds no settings object");
                return ReadResult.Corrupt;
            }
            settings.Validate();
            return ReadResult.Ok;
        }

        private static string ReadAllTextWithRetry(string path)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    // Detects and strips a BOM, in case the file was edited by hand.
                    return File.ReadAllText(path, Utf8NoBom);
                }
                catch (IOException)
                {
                    if (attempt >= IoRetries) throw;
                    Thread.Sleep(IoRetryDelayMs);
                }
            }
        }

        private void Commit(string tmp)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(filePath)) File.Replace(tmp, filePath, BackupPath, true);
                    else File.Move(tmp, filePath);
                    return;
                }
                catch (IOException ex)
                {
                    if (attempt >= IoRetries)
                    {
                        Log.Warn("Settings: replace failed, copying instead: " + ex.Message);
                        break;
                    }
                    Thread.Sleep(IoRetryDelayMs);
                }
            }
            File.Copy(tmp, filePath, true);
            TryDelete(tmp);
        }

        /// <summary>Moves the damaged settings.json aside and keeps only the newest few.</summary>
        private void Quarantine()
        {
            try
            {
                string stamp = DateTime.Now.ToString(StampFormat, CultureInfo.InvariantCulture);
                string target = Path.Combine(directory, CorruptPrefix + stamp + CorruptSuffix);
                for (int n = 2; File.Exists(target); n++)
                {
                    target = Path.Combine(directory,
                        CorruptPrefix + stamp + "-" + n.ToString(CultureInfo.InvariantCulture) + CorruptSuffix);
                }
                File.Move(filePath, target);
                Log.Warn("Settings: moved the damaged file to " + target);
            }
            catch (Exception ex)
            {
                Log.Error("Settings: could not move the damaged file aside", ex);
            }
            PruneCorruptFiles();
        }

        private void PruneCorruptFiles()
        {
            try
            {
                List<string> files = new List<string>();
                foreach (string f in Directory.GetFiles(directory, CorruptPrefix + "*" + CorruptSuffix))
                {
                    string name = Path.GetFileName(f);
                    if (name.StartsWith(CorruptPrefix, StringComparison.OrdinalIgnoreCase)
                        && name.EndsWith(CorruptSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        files.Add(f);
                    }
                }
                files.Sort(delegate(string a, string b) { return string.CompareOrdinal(CorruptSortKey(b), CorruptSortKey(a)); });
                for (int i = MaxCorruptFiles; i < files.Count; i++)
                {
                    TryDelete(files[i]);
                    Log.Info("Settings: deleted the old damaged file " + files[i]);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Settings: could not prune damaged files", ex);
            }
        }

        /// <summary>Sortable key: the time stamp, then the collision number (none = 0).</summary>
        private static string CorruptSortKey(string path)
        {
            string name = Path.GetFileName(path);
            string stem = name.Substring(CorruptPrefix.Length, name.Length - CorruptPrefix.Length - CorruptSuffix.Length);
            int n = 0;
            if (stem.Length > StampFormat.Length + 1 && stem[StampFormat.Length] == '-')
            {
                int parsed;
                if (int.TryParse(stem.Substring(StampFormat.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out parsed))
                {
                    n = parsed;
                    stem = stem.Substring(0, StampFormat.Length);
                }
            }
            return stem + "#" + n.ToString("D6", CultureInfo.InvariantCulture);
        }

        private void RestoreFromBackup()
        {
            try
            {
                File.Copy(BackupPath, filePath, false);
                Log.Info("Settings: restored " + filePath + " from the backup");
            }
            catch (Exception ex)
            {
                Log.Error("Settings: could not restore " + filePath + " from the backup", ex);
            }
        }

        private static Settings Defaults()
        {
            Settings s = new Settings();
            s.Validate();
            return s;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                Log.Warn("Settings: could not delete " + path + ": " + ex.Message);
            }
        }

        /// <summary>Indents compact JSON by 2 spaces, leaving string contents untouched.</summary>
        internal static string FormatJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return json ?? string.Empty;
            StringBuilder sb = new StringBuilder(json.Length * 2);
            int depth = 0;
            bool inString = false;
            bool escaped = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (inString)
                {
                    sb.Append(ch);
                    if (escaped) escaped = false;
                    else if (ch == '\\') escaped = true;
                    else if (ch == '"') inString = false;
                    continue;
                }
                switch (ch)
                {
                    case '"':
                        inString = true;
                        sb.Append(ch);
                        break;
                    case '{':
                    case '[':
                        {
                            char close = ch == '{' ? '}' : ']';
                            int next = i + 1;
                            while (next < json.Length && char.IsWhiteSpace(json[next])) next++;
                            if (next < json.Length && json[next] == close)
                            {
                                // Keep empty containers on one line: [] and {}.
                                sb.Append(ch).Append(close);
                                i = next;
                                break;
                            }
                            sb.Append(ch);
                            depth++;
                            NewLine(sb, depth);
                            break;
                        }
                    case '}':
                    case ']':
                        if (depth > 0) depth--;
                        NewLine(sb, depth);
                        sb.Append(ch);
                        break;
                    case ',':
                        sb.Append(ch);
                        NewLine(sb, depth);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        if (!char.IsWhiteSpace(ch)) sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        private static void NewLine(StringBuilder sb, int depth)
        {
            sb.Append("\r\n");
            sb.Append(' ', depth * 2);
        }
    }
}

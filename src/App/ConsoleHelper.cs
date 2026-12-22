using System;
using System.IO;
using System.Text;
using BarMonitor.Interop;

namespace BarMonitor.App
{
    /// <summary>
    /// Console output for a GUI-subsystem exe (--selftest, --help). Output is ASCII only,
    /// because the console code page is not UTF-8. Anything important is also written to a report
    /// file by the caller, since a detached GUI exe may have no console at all.
    /// </summary>
    public static class ConsoleHelper
    {
        private static bool attached;

        /// <summary>Attaches to the parent console when there is one. Safe to call more than once.</summary>
        public static void Attach()
        {
            if (attached) return;
            attached = true;
            try
            {
                if (!NativeMethods.AttachConsole(NativeMethods.ATTACH_PARENT_PROCESS)) return;
                StreamWriter writer = new StreamWriter(Console.OpenStandardOutput(), new ASCIIEncoding());
                writer.AutoFlush = true;
                Console.SetOut(writer);
            }
            catch (Exception)
            {
                // No console: the report file is the fallback.
            }
        }

        public static void WriteLine(string text)
        {
            try
            {
                Console.Out.WriteLine(ToAscii(text));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>Replaces accented letters with plain ones and anything else non-ASCII with '?'.</summary>
        public static string ToAscii(string text)
        {
            if (text == null) return string.Empty;
            string decomposed = text.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(decomposed.Length);
            foreach (char ch in decomposed)
            {
                System.Globalization.UnicodeCategory cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                sb.Append(ch < 128 ? ch : '?');
            }
            return sb.ToString();
        }
    }
}

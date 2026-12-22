using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BarMonitor.Diagnostics
{
    /// <summary>
    /// Minimal assertion helper for --selftest.
    ///
    /// Convention: tests are public static methods named Test_Something taking one TestContext,
    /// inside a public static class whose name ends with "Tests" in this namespace. The runner
    /// finds them by reflection, so each group adds its own class without touching the runner.
    /// </summary>
    public sealed class TestContext
    {
        private readonly List<string> lines = new List<string>();
        private string tempDir;
        private string currentTest = string.Empty;

        public int Passed { get; private set; }
        public int Failed { get; private set; }

        public IList<string> Lines
        {
            get { return lines; }
        }

        /// <summary>Called by the runner before each test method.</summary>
        public void Begin(string testName)
        {
            currentTest = testName;
        }

        public void Check(bool condition, string what)
        {
            if (condition)
            {
                Passed++;
            }
            else
            {
                Failed++;
                lines.Add("FAIL " + currentTest + ": " + what);
            }
        }

        public void AreEqual(object expected, object actual, string what)
        {
            bool same = object.Equals(expected, actual);
            Check(same, same ? what : string.Format(CultureInfo.InvariantCulture,
                "{0} (expected <{1}> but was <{2}>)", what, expected, actual));
        }

        public void Near(double expected, double actual, double tolerance, string what)
        {
            bool ok = Math.Abs(expected - actual) <= tolerance;
            Check(ok, ok ? what : string.Format(CultureInfo.InvariantCulture,
                "{0} (expected {1} +/- {2} but was {3})", what, expected, tolerance, actual));
        }

        /// <summary>Records an unexpected exception as a failure.</summary>
        public void Fail(string what)
        {
            Check(false, what);
        }

        public void Note(string text)
        {
            lines.Add("NOTE " + currentTest + ": " + text);
        }

        /// <summary>A private scratch folder, created on first use and removed by the runner.</summary>
        public string TempDir
        {
            get
            {
                if (tempDir == null)
                {
                    tempDir = Path.Combine(Path.GetTempPath(), "BarMonitor.SelfTest." + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(tempDir);
                }
                return tempDir;
            }
        }

        public void Cleanup()
        {
            if (tempDir == null) return;
            try { Directory.Delete(tempDir, true); }
            catch (Exception) { }
            tempDir = null;
        }
    }
}

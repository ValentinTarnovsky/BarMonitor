using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BarMonitor.App;

namespace BarMonitor.Diagnostics
{
    /// <summary>
    /// Runner for --selftest. Finds every public static class named *Tests in this namespace and
    /// calls each public static Test_* method that takes one TestContext.
    /// </summary>
    public static class SelfTest
    {
        private const string TestNamespace = "BarMonitor.Diagnostics";
        private const string ClassSuffix = "Tests";
        private const string MethodPrefix = "Test_";

        /// <summary>Runs every test, writes the report, returns the number of failed checks (0 = success).</summary>
        public static int Run()
        {
            TestContext ctx = new TestContext();
            List<string> report = new List<string>();
            try
            {
                RunAll(ctx, report);
            }
            catch (Exception ex)
            {
                ctx.Begin("SelfTest.Run");
                ctx.Fail("runner failed: " + Describe(ex));
            }
            finally
            {
                ctx.Cleanup();
            }

            report.AddRange(ctx.Lines);
            string summary = string.Format(CultureInfo.InvariantCulture, "SELFTEST passed={0} failed={1}", ctx.Passed, ctx.Failed);
            report.Add(summary);

            ConsoleHelper.Attach();
            string reportPath = WriteReport(report);
            foreach (string line in ctx.Lines)
            {
                if (line.StartsWith("FAIL", StringComparison.Ordinal)) ConsoleHelper.WriteLine(line);
            }
            if (reportPath != null) ConsoleHelper.WriteLine("Report: " + reportPath);
            ConsoleHelper.WriteLine(summary);
            return ctx.Failed;
        }

        private static void RunAll(TestContext ctx, List<string> report)
        {
            int methodCount = 0;
            foreach (Type type in FindTestClasses())
            {
                foreach (MethodInfo method in FindTestMethods(type))
                {
                    methodCount++;
                    string name = type.Name + "." + method.Name;
                    ctx.Begin(name);
                    int passedBefore = ctx.Passed;
                    int failedBefore = ctx.Failed;
                    try
                    {
                        method.Invoke(null, new object[] { ctx });
                    }
                    catch (TargetInvocationException ex)
                    {
                        ctx.Fail("exception: " + Describe(ex.InnerException ?? ex));
                    }
                    catch (Exception ex)
                    {
                        ctx.Fail("exception: " + Describe(ex));
                    }
                    int failed = ctx.Failed - failedBefore;
                    int checks = ctx.Passed - passedBefore + failed;
                    report.Add(failed == 0
                        ? string.Format(CultureInfo.InvariantCulture, "ok   {0} ({1} checks)", name, checks)
                        : string.Format(CultureInfo.InvariantCulture, "FAIL {0} ({1} checks, {2} failed)", name, checks, failed));
                }
            }
            // An empty run must not look like a pass.
            ctx.Begin("SelfTest.Discovery");
            ctx.Check(methodCount > 0, "at least one test method found");
        }

        private static List<Type> FindTestClasses()
        {
            Type[] types;
            try
            {
                types = typeof(SelfTest).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types;
            }
            List<Type> result = new List<Type>();
            foreach (Type t in types)
            {
                // IsPublic is false for nested types, so only top-level public classes qualify.
                if (t == null || !t.IsPublic || !t.IsClass || !t.IsAbstract || !t.IsSealed) continue;
                if (t.Namespace != TestNamespace || !t.Name.EndsWith(ClassSuffix, StringComparison.Ordinal)) continue;
                result.Add(t);
            }
            result.Sort(delegate(Type a, Type b) { return string.CompareOrdinal(a.Name, b.Name); });
            return result;
        }

        private static List<MethodInfo> FindTestMethods(Type type)
        {
            List<MethodInfo> result = new List<MethodInfo>();
            foreach (MethodInfo m in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (!m.Name.StartsWith(MethodPrefix, StringComparison.Ordinal) || m.IsGenericMethodDefinition) continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length != 1 || ps[0].ParameterType != typeof(TestContext)) continue;
                result.Add(m);
            }
            result.Sort(delegate(MethodInfo a, MethodInfo b) { return string.CompareOrdinal(a.Name, b.Name); });
            return result;
        }

        /// <summary>One line: exception type, message and the innermost frame that threw.</summary>
        private static string Describe(Exception ex)
        {
            string text = ex.GetType().Name + ": " + (ex.Message ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
            string[] frames = (ex.StackTrace ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (frames.Length > 0) text += " (" + frames[0].Trim() + ")";
            return text;
        }

        /// <summary>Writes %LOCALAPPDATA%\BarMonitor\logs\selftest.txt; returns its path or null.</summary>
        private static string WriteReport(List<string> lines)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppConstants.AppName, "logs");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "selftest.txt");
                File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
                return path;
            }
            catch (Exception ex)
            {
                ConsoleHelper.WriteLine("Could not write the self test report: " + ex.Message);
                return null;
            }
        }
    }
}

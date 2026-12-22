using System;
using System.IO;

namespace BarMonitor.App
{
    /// <summary>Commands one instance forwards to the running one.</summary>
    public enum IpcCommand
    {
        Show,
        Exit
    }

    /// <summary>Command line parsing and the IPC text format.</summary>
    public static class CommandLine
    {
        private const int MaxIpcLength = 64;
        private const int MaxEchoLength = 80;

        private static readonly string Usage = string.Join("\r\n", new[]
        {
            "BarMonitor - CPU, memory and GPU usage in the Windows taskbar.",
            "",
            "Usage: BarMonitor.exe [options]",
            "",
            "  --show               Open the panel",
            "  --exit               Quit the running instance",
            "  --autostart          Start without opening the panel (Run key)",
            "  --log                Write debug lines to the log",
            "  --data-dir PATH      Keep settings and logs in PATH",
            "  --selftest           Run the automatic checks (report in logs\\selftest.txt)",
            "  --render DIR         Render the widget, panel, menu and icons to PNG files in DIR",
            "  --help, -h, /?       Show this text",
            "",
            "Switches are case-insensitive and also work with one dash (-show).",
            "If the app is already running, --show and --exit go to it."
        });

        /// <summary>ASCII help text for --help.</summary>
        public static string UsageText
        {
            get { return Usage; }
        }

        /// <summary>Never throws; invalid input sets LaunchOptions.Error (ASCII).</summary>
        public static LaunchOptions Parse(string[] args)
        {
            LaunchOptions o = new LaunchOptions();
            if (args == null) return o;
            bool sawHelp = false;
            for (int i = 0; i < args.Length; i++)
            {
                string raw = args[i] ?? string.Empty;
                string name = SwitchName(raw);
                if (name == null) return Fail(o, "Unexpected argument: " + Echo(raw));
                string value;
                switch (name)
                {
                    case "autostart":
                        o.Autostart = true;
                        break;
                    case "show":
                        o.Show = true;
                        break;
                    case "exit":
                        o.Exit = true;
                        break;
                    case "log":
                        o.Verbose = true;
                        break;
                    case "data-dir":
                        if (!TakeValue(args, ref i, out value)) return MissingValue(o, raw);
                        // AppPaths.Configure would throw before any handler exists.
                        if (!IsValidDirectoryPath(value)) return Fail(o, "Invalid --data-dir: " + Echo(value));
                        o.DataDir = value;
                        break;
                    case "selftest":
                        o.Mode = LaunchMode.SelfTest;
                        break;
                    case "render":
                        if (!TakeValue(args, ref i, out value)) return MissingValue(o, raw);
                        if (!IsValidDirectoryPath(value)) return Fail(o, "Invalid --render folder: " + Echo(value));
                        o.Mode = LaunchMode.Render;
                        o.RenderDir = value;
                        break;
                    case "help":
                    case "h":
                    case "?":
                        sawHelp = true;
                        break;
                    default:
                        return Fail(o, "Unknown switch: " + Echo(raw));
                }
            }
            if (sawHelp) o.Mode = LaunchMode.Help;
            return o;
        }

        /// <summary>
        /// Command to forward to an already running instance, or null when there is nothing to
        /// forward (--autostart alone, another mode, or invalid options). A plain start means "show".
        /// </summary>
        public static string ToIpcCommand(LaunchOptions options)
        {
            if (options == null || options.Error != null || options.Mode != LaunchMode.Tray) return null;
            if (options.Exit) return "exit";
            if (options.Autostart && !options.Show) return null;
            return "show";
        }

        /// <summary>Strict parser for "show" and "exit"; case and surrounding white space are ignored.</summary>
        public static bool TryParseIpc(string text, out IpcCommand command)
        {
            command = IpcCommand.Show;
            if (text == null || text.Length > MaxIpcLength) return false;
            switch (text.Trim().ToLowerInvariant())
            {
                case "show":
                    return true;
                case "exit":
                    command = IpcCommand.Exit;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Lower-case switch name without its dashes, "?" for "/?", null for a non-switch.</summary>
        private static string SwitchName(string raw)
        {
            if (raw == "/?") return "?";
            string name;
            if (raw.StartsWith("--", StringComparison.Ordinal)) name = raw.Substring(2);
            else if (raw.StartsWith("-", StringComparison.Ordinal)) name = raw.Substring(1);
            else return null;
            return name.ToLowerInvariant();
        }

        /// <summary>Consumes the next argument as the value, unless it is absent, blank or a switch.</summary>
        private static bool TakeValue(string[] args, ref int i, out string value)
        {
            value = null;
            if (i + 1 >= args.Length) return false;
            string next = args[i + 1];
            if (next == null || next.Trim().Length == 0) return false;
            if (next.Length > 1 && next[0] == '-') return false;
            value = next;
            i++;
            return true;
        }

        private static LaunchOptions Fail(LaunchOptions o, string error)
        {
            o.Error = error;
            return o;
        }

        private static LaunchOptions MissingValue(LaunchOptions o, string rawSwitch)
        {
            return Fail(o, "Missing value for " + Echo(rawSwitch));
        }

        /// <summary>User text made safe for an ASCII error line.</summary>
        private static string Echo(string text)
        {
            string ascii = ConsoleHelper.ToAscii(text);
            return ascii.Length > MaxEchoLength ? ascii.Substring(0, MaxEchoLength) + "..." : ascii;
        }

        private static bool IsValidDirectoryPath(string path)
        {
            try
            {
                Path.GetFullPath(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}

namespace BarMonitor.App
{
    public enum LaunchMode
    {
        /// <summary>Normal tray app (or a forwarder when another instance is already running).</summary>
        Tray,
        /// <summary>Automatic checks (--selftest).</summary>
        SelfTest,
        /// <summary>Offscreen render of the widget, panel, menu and icons to PNG files (--render DIR).</summary>
        Render,
        Help
    }

    /// <summary>Parsed command line. Plain data, filled by CommandLine.Parse.</summary>
    public sealed class LaunchOptions
    {
        public LaunchMode Mode = LaunchMode.Tray;

        /// <summary>Started by the Windows Run key at logon (--autostart).</summary>
        public bool Autostart;

        /// <summary>Open the panel (--show).</summary>
        public bool Show;

        /// <summary>Ask the running instance to quit (--exit).</summary>
        public bool Exit;

        /// <summary>Debug-level logging (--log).</summary>
        public bool Verbose;

        /// <summary>Overrides the settings and log folders (--data-dir).</summary>
        public string DataDir;

        /// <summary>Output folder for --render.</summary>
        public string RenderDir;

        /// <summary>Non-null when the arguments are invalid; the text explains why (ASCII, for the console).</summary>
        public string Error;
    }
}

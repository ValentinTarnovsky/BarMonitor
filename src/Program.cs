using System;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using BarMonitor.App;
using BarMonitor.Diagnostics;

namespace BarMonitor
{
    /// <summary>Entry point: picks the mode from the command line and returns the exit code.</summary>
    public static class Program
    {
        private const string LogFile = "BarMonitor.log";
        private const int ExitStartupFailed = 1;
        private const int ExitBadArguments = 2;
        private const int ExitWaitMs = 10000;
        private const int ExitWaitPollMs = 100;

        // Static on purpose: a mutex referenced only by a local can be collected in Release builds.
        private static SingleInstance instance;

        [STAThread]
        public static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // The app is meant to stay up for weeks, so UI exceptions are logged, not fatal.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            LaunchOptions opts = CommandLine.Parse(args);
            if (opts.Error != null)
            {
                ConsoleHelper.Attach();
                ConsoleHelper.WriteLine(opts.Error);
                ConsoleHelper.WriteLine(string.Empty);
                ConsoleHelper.WriteLine(CommandLine.UsageText);
                return ExitBadArguments;
            }

            AppPaths.Configure(opts.DataDir);
            switch (opts.Mode)
            {
                case LaunchMode.Help:
                    ConsoleHelper.Attach();
                    ConsoleHelper.WriteLine(CommandLine.UsageText);
                    return 0;
                case LaunchMode.SelfTest:
                    return SelfTest.Run();
                case LaunchMode.Render:
                    ConsoleHelper.Attach();
                    return RenderDump.Run(opts.RenderDir);
                default:
                    return RunTray(opts);
            }
        }

        private static int RunTray(LaunchOptions opts)
        {
            Log.Init(AppPaths.LogDir, LogFile, opts.Verbose);
            Log.Info(string.Format(CultureInfo.InvariantCulture, "Start {0} {1}",
                AppConstants.AppName, typeof(Program).Assembly.GetName().Version));

            instance = SingleInstance.Acquire();
            if (!instance.IsFirst)
            {
                ReleaseInstance();
                string command = CommandLine.ToIpcCommand(opts);
                if (command == null) return 0;
                int rc = SingleInstance.Forward(command);
                if (rc == 0 && opts.Exit) WaitForInstanceExit();
                return rc;
            }
            if (opts.Exit)
            {
                Log.Info("--exit: no instance is running");
                ReleaseInstance();
                return 0;
            }

            // With no form yet there is no context; the sampler needs one to post its readings.
            WindowsFormsSynchronizationContext ui = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(ui);
            TrayAppContext context;
            try
            {
                context = new TrayAppContext(opts, ui, instance);
            }
            catch (Exception ex)
            {
                Log.Fatal("Startup failed", ex);
                ReleaseInstance();
                return ExitStartupFailed;
            }
            Application.Run(context);
            Log.Info("Exited");
            return 0;
        }

        /// <summary>
        /// The first instance needs a moment to tear down after "exit". Returning only once it has
        /// released the mutex keeps a start that follows right away from forwarding into a dying process.
        /// </summary>
        private static void WaitForInstanceExit()
        {
            long deadline = Clock.NowMs + ExitWaitMs;
            while (Clock.NowMs < deadline)
            {
                using (SingleInstance probe = SingleInstance.Acquire())
                {
                    if (probe.IsFirst) return;
                }
                Thread.Sleep(ExitWaitPollMs);
            }
            Log.Warn("--exit: the running instance is still shutting down after the wait");
        }

        private static void ReleaseInstance()
        {
            SingleInstance i = instance;
            instance = null;
            if (i != null) i.Dispose();
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Log.Error("Unhandled UI exception (the app keeps running)", e.Exception);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Log.Fatal("Unhandled exception", e.ExceptionObject as Exception);
        }
    }
}

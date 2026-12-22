using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using BarMonitor.App;
using BarMonitor.Model;
using BarMonitor.Monitor;
using BarMonitor.Taskbar;

namespace BarMonitor.Diagnostics
{
    /// <summary>Texts, history, settings, command line and placement.</summary>
    public static class ModelTests
    {
        private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-AR");

        public static void Test_Percent(TestContext t)
        {
            t.AreEqual("14%", UsageText.Percent(14.4), "rounds down");
            t.AreEqual("15%", UsageText.Percent(14.5), "rounds half up");
            t.AreEqual("-", UsageText.Percent(double.NaN), "unknown");
        }

        public static void Test_Level(TestContext t)
        {
            t.AreEqual(UsageLevel.Normal, UsageText.Level(79.4), "79.4 reads 79%");
            t.AreEqual(UsageLevel.High, UsageText.Level(79.5), "79.5 reads 80%");
            t.AreEqual(UsageLevel.Critical, UsageText.Level(90), "90%");
            t.AreEqual(UsageLevel.Normal, UsageText.Level(double.NaN), "unknown");
        }

        public static void Test_Details(TestContext t)
        {
            UsageSample s = new UsageSample();
            t.AreEqual("Sin datos de la GPU", UsageText.Detail(Metric.Gpu, s, null, Spanish), "no GPU");
            s.MemoryUsedBytes = (ulong)(8.6 * (1 << 30));
            s.MemoryTotalBytes = 32UL << 30;
            t.AreEqual("8,6 de 32,0 GB", UsageText.Detail(Metric.Memory, s, null, Spanish), "memory");
            s.GpuPercent = 5;
            s.GpuName = "UHD Graphics 770";
            t.AreEqual("UHD Graphics 770", UsageText.Detail(Metric.Gpu, s, null, Spanish), "integrated GPU without memory");
            s.GpuMemoryUsedBytes = 2UL << 30;
            s.GpuMemoryTotalBytes = 8UL << 30;
            t.AreEqual("UHD Graphics 770 - 2,0 de 8,0 GB", UsageText.Detail(Metric.Gpu, s, null, Spanish), "GPU with memory");
        }

        public static void Test_Tooltip(TestContext t)
        {
            UsageSample s = new UsageSample();
            s.CpuPercent = 14;
            s.MemoryPercent = 27;
            t.AreEqual("CPU 14%  Memoria 27%  GPU -", UsageText.Tooltip(s), "text");
            s.CpuPercent = s.MemoryPercent = s.GpuPercent = 100;
            t.Check(UsageText.Tooltip(s).Length <= 63, "fits NotifyIcon.Text");
        }

        public static void Test_Intervals(TestContext t)
        {
            t.AreEqual("0,5 s", UsageText.Interval(500, Spanish), "half a second");
            t.AreEqual("2 s", UsageText.Interval(2000, Spanish), "two seconds");
            t.AreEqual("Últimos 30 segundos", UsageText.HistorySpan(500), "30 s");
            t.AreEqual("Último minuto", UsageText.HistorySpan(1000), "1 min");
            t.AreEqual("Últimos 5 minutos", UsageText.HistorySpan(5000), "5 min");
        }

        public static void Test_History(TestContext t)
        {
            UsageHistory h = new UsageHistory();
            for (int i = 0; i < UsageHistory.Capacity + 5; i++) h.Add(i);
            t.AreEqual(UsageHistory.Capacity, h.Count, "never grows past its capacity");
            t.Near(5, h[0], 0, "oldest");
            t.Near(UsageHistory.Capacity + 4, h[h.Count - 1], 0, "newest");
            h.Clear();
            h.Add(9);
            t.AreEqual(1, h.Count, "count after clear");
            t.Near(9, h[0], 0, "first value after clear");
        }

        public static void Test_ModelSettings(TestContext t)
        {
            int saves = 0;
            int events = 0;
            UsageModel m = new UsageModel(new Settings(), "cpu", delegate { saves++; });
            m.SettingsChanged += delegate { events++; };
            m.SetShown(Metric.Gpu, true);
            t.AreEqual(0, saves, "no change, no save");
            m.SetShown(Metric.Gpu, false);
            t.Check(!m.IsShown(Metric.Gpu) && m.IsShown(Metric.Cpu), "only the GPU is hidden");
            m.SetInterval(1234);
            t.AreEqual(1000, m.IntervalMs, "unknown interval rejected");
            m.Push(new UsageSample());
            m.SetInterval(2000);
            t.AreEqual(0, m.History(Metric.Cpu).Count, "a new interval restarts the graphs");
            t.AreEqual(2, saves, "saved once per change");
            t.AreEqual(2, events, "one event per change");
        }

        public static void Test_HighlightSwitch(TestContext t)
        {
            UsageModel m = new UsageModel(new Settings(), "cpu", null);
            m.Push(new UsageSample { CpuPercent = 95 });
            t.AreEqual(UsageLevel.Critical, m.Level(Metric.Cpu), "on by default");
            m.SetHighlightHigh(false);
            t.AreEqual(UsageLevel.Normal, m.Level(Metric.Cpu), "off");
        }

        public static void Test_SettingsRoundTrip(TestContext t)
        {
            SettingsStore store = new SettingsStore(Path.Combine(t.TempDir, "roundtrip"));
            t.Check(store.Load().ShowGpu, "defaults without a file");
            Settings s = new Settings();
            s.ShowGpu = false;
            s.IntervalMs = 5000;
            s.HighlightHigh = false;
            store.Save(s);
            Settings back = store.Load();
            t.Check(back.ShowCpu && back.ShowMemory && !back.ShowGpu, "what is shown");
            t.AreEqual(5000, back.IntervalMs, "interval");
            t.Check(!back.HighlightHigh, "highlight");
        }

        public static void Test_SettingsDamaged(TestContext t)
        {
            string dir = Path.Combine(t.TempDir, "damaged");
            Directory.CreateDirectory(dir);
            SettingsStore store = new SettingsStore(dir);
            File.WriteAllText(store.FilePath, "{ \"IntervalMs\": 7, \"ShowCpu\": false }");
            Settings s = store.Load();
            t.AreEqual(1000, s.IntervalMs, "invalid interval replaced");
            t.Check(!s.ShowCpu && s.ShowGpu, "present keys kept, missing keys default");
            File.WriteAllText(store.FilePath, "not json");
            t.Check(store.Load().ShowCpu, "garbage gives defaults");
            t.AreEqual(1, Directory.GetFiles(dir, "settings.corrupt-*.json").Length, "the damaged file is kept aside");
        }

        public static void Test_CommandLine(TestContext t)
        {
            t.AreEqual("show", CommandLine.ToIpcCommand(CommandLine.Parse(new string[0])), "a plain second start opens the panel");
            t.Check(CommandLine.ToIpcCommand(CommandLine.Parse(new[] { "--autostart" })) == null, "autostart forwards nothing");
            t.AreEqual("exit", CommandLine.ToIpcCommand(CommandLine.Parse(new[] { "-EXIT" })), "one dash, any case");
            t.AreEqual(LaunchMode.Render, CommandLine.Parse(new[] { "--render", "out" }).Mode, "render");
            t.Check(CommandLine.Parse(new[] { "--render" }).Error != null, "render needs a folder");
            t.Check(CommandLine.Parse(new[] { "--nope" }).Error != null, "unknown switch");
            IpcCommand c;
            t.Check(CommandLine.TryParseIpc(" Exit ", out c) && c == IpcCommand.Exit, "IPC exit");
            t.Check(!CommandLine.TryParseIpc("format c:", out c), "IPC garbage");
        }

        public static void Test_WidgetPlacement(TestContext t)
        {
            Rectangle bar = new Rectangle(0, 1032, 1920, 48);
            Rectangle notify = new Rectangle(1642, 1032, 278, 48);
            t.AreEqual(new Rectangle(1490, 0, 150, 48), TaskbarLayout.PlaceWidget(bar, notify, 150, 2), "left of the arrow, relative to the bar");
            bar.Offset(-1920, 0);
            notify.Offset(-1920, 0);
            t.AreEqual(new Rectangle(1490, 0, 150, 48), TaskbarLayout.PlaceWidget(bar, notify, 150, 2), "primary monitor at negative coordinates");
            t.Check(TaskbarLayout.PlaceWidget(new Rectangle(0, 0, 60, 1080), new Rectangle(0, 900, 60, 180), 150, 2).IsEmpty, "vertical taskbar");
            t.Check(TaskbarLayout.PlaceWidget(new Rectangle(0, 0, 300, 48), new Rectangle(100, 0, 200, 48), 150, 2).IsEmpty, "no room");
        }

        public static void Test_PanelPlacement(TestContext t)
        {
            Rectangle screen = new Rectangle(0, 0, 1920, 1080);
            Rectangle area = new Rectangle(0, 0, 1920, 1032);
            Size size = new Size(300, 534);
            t.AreEqual(new Rectangle(1415, 486, 300, 534), PopupPlacement.Compute(new Point(1565, 1032), screen, area, size, 12), "centered above the widget");
            t.AreEqual(1920 - 300 - 12, PopupPlacement.Compute(new Point(1919, 1070), screen, area, size, 12).X, "kept on screen");
        }
    }
}

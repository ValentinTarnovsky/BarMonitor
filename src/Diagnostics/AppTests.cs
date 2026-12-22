using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using BarMonitor.App;
using BarMonitor.Interop;
using BarMonitor.Model;
using BarMonitor.Taskbar;
using BarMonitor.Ui;
using Microsoft.Win32;

namespace BarMonitor.Diagnostics
{
    /// <summary>Registry, IPC and drawing. Uses private names and keys, never the real ones.</summary>
    public static class AppTests
    {
        public static void Test_Autostart(TestContext t)
        {
            string root = @"Software\BarMonitor.SelfTest." + Guid.NewGuid().ToString("N");
            try
            {
                Autostart a = new Autostart(root + @"\Run", root + @"\Approved", "BarMonitor", @"C:\x y\BarMonitor.exe");
                t.Check(!a.IsEnabled() && !a.HasExistingEntry(), "nothing at first");
                a.Enable();
                t.Check(a.IsEnabled(), "enabled");
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(root + @"\Approved"))
                {
                    k.SetValue("BarMonitor", new byte[] { 3, 0, 0, 0 }, RegistryValueKind.Binary);
                }
                t.Check(!a.IsEnabled(), "disabled from Task Manager");
                a.Enable();
                t.Check(a.IsEnabled(), "enabled again");
                a.Disable();
                t.Check(!a.IsEnabled() && !a.HasExistingEntry(), "disabled leaves nothing");
            }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(root, false);
            }
        }

        public static void Test_Ipc(TestContext t)
        {
            string title = "BarMonitor.SelfTest." + Guid.NewGuid().ToString("N");
            string received = null;
            using (MessageWindow window = new MessageWindow(title))
            {
                window.CommandReceived += text => received = text;
                t.AreEqual(0, SingleInstance.ForwardTo(title, "show", 0), "accepted");
                for (int i = 0; i < 5; i++) Application.DoEvents();
            }
            t.AreEqual("show", received, "command delivered");
            t.AreEqual(3, SingleInstance.ForwardTo(title, "show", 0), "nobody listening");
        }

        public static void Test_WidgetWidthIsStable(TestContext t)
        {
            using (WidgetRenderer r = new WidgetRenderer(96))
            {
                List<WidgetCell> low = Cells(1, 1, 1);
                List<WidgetCell> high = Cells(100, 100, 100);
                t.AreEqual(r.MeasureWidth(low), r.MeasureWidth(high), "same width at 1% and 100%");
                low.RemoveAt(2);
                t.Check(r.MeasureWidth(low) < r.MeasureWidth(high), "narrower with two figures");
                t.AreEqual(0, r.MeasureWidth(new List<WidgetCell>()), "nothing to show");
            }
        }

        public static void Test_WidgetCatchesTheMouseEverywhere(TestContext t)
        {
            using (WidgetRenderer r = new WidgetRenderer(96))
            {
                List<WidgetCell> cells = Cells(14, 27, 3);
                Size size = new Size(r.MeasureWidth(cells), 48);
                using (Bitmap bmp = r.Render(cells, size, false, false, false))
                {
                    int holes = 0;
                    int solid = 0;
                    for (int y = 0; y < size.Height; y++)
                    {
                        for (int x = 0; x < size.Width; x++)
                        {
                            int a = bmp.GetPixel(x, y).A;
                            if (a == 0) holes++;
                            if (a > 200) solid++;
                        }
                    }
                    t.AreEqual(0, holes, "no click-through pixels");
                    t.Check(solid > 50, "text was drawn");
                }
            }
        }

        public static void Test_NoHandleLeaks(TestContext t)
        {
            UsageModel model = RenderDump.DemoModel(50, 50, 50);
            string file = Path.Combine(t.TempDir, "panel.png");
            RenderDump.RenderPanel(model, 96, file);
            IntPtr self = Process.GetCurrentProcess().Handle;
            int gdi = NativeMethods.GetGuiResources(self, NativeMethods.GR_GDIOBJECTS);
            int user = NativeMethods.GetGuiResources(self, NativeMethods.GR_USEROBJECTS);
            using (NotifyIcon hidden = new NotifyIcon())
            using (TrayIconRenderer icon = new TrayIconRenderer(hidden))
            {
                for (int i = 0; i < 30; i++)
                {
                    RenderDump.RenderPanel(model, 96, file);
                    icon.Update(new Monitor.UsageSample { CpuPercent = i * 3, MemoryPercent = 100 - i * 3, GpuPercent = i });
                }
            }
            t.Near(gdi, NativeMethods.GetGuiResources(self, NativeMethods.GR_GDIOBJECTS), 10, "GDI objects after 30 panels and icons");
            t.Near(user, NativeMethods.GetGuiResources(self, NativeMethods.GR_USEROBJECTS), 10, "USER objects after 30 panels and icons");
        }

        private static List<WidgetCell> Cells(double cpu, double memory, double gpu)
        {
            List<WidgetCell> cells = new List<WidgetCell>();
            TaskbarWidget.CollectCells(RenderDump.DemoModel(cpu, memory, gpu), cells);
            return cells;
        }
    }
}

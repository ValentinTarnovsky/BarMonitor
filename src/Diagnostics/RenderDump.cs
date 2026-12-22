using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using BarMonitor.App;
using BarMonitor.Model;
using BarMonitor.Monitor;
using BarMonitor.Taskbar;
using BarMonitor.Ui;

namespace BarMonitor.Diagnostics
{
    /// <summary>
    /// --render DIR: draws the widget, the panel, the menu and the tray icons to PNG files with made-up
    /// readings. Windows are shown far offscreen without activation and closed again.
    /// </summary>
    public static class RenderDump
    {
        private static readonly Color DarkTaskbar = Color.FromArgb(255, 0x1C, 0x1C, 0x1C);
        private static readonly Color LightTaskbar = Color.FromArgb(255, 0xEE, 0xEE, 0xEE);
        private const int TaskbarHeight = 48;

        /// <summary>Writes the PNG files into the folder (created when missing). 0 = ok.</summary>
        public static int Run(string directory)
        {
            try
            {
                string dir = Path.GetFullPath(directory);
                Directory.CreateDirectory(dir);
                RenderPanel(DemoModel(14, 27, 38), 96, Path.Combine(dir, "panel.png"));
                RenderPanel(DemoModel(14, 27, 38), 144, Path.Combine(dir, "panel-144dpi.png"));
                RenderPanel(EmptyModel(), 96, Path.Combine(dir, "panel-empty.png"));
                RenderWidget(DemoModel(14, 27, 38), 192, false, false, Path.Combine(dir, "widget.png"));
                RenderWidgetStates(Path.Combine(dir, "widget-states.png"));
                RenderTrayIcons(Path.Combine(dir, "tray-icons.png"));
                RenderMenu(DemoModel(14, 27, 38), Path.Combine(dir, "menu.png"));
                ConsoleHelper.WriteLine("Render written to " + dir);
                return 0;
            }
            catch (Exception ex)
            {
                ConsoleHelper.WriteLine("Render failed: " + ex);
                return 1;
            }
        }

        /// <summary>A full minute of plausible readings that ends on the given figures.</summary>
        internal static UsageModel DemoModel(double cpu, double memory, double gpu)
        {
            UsageModel m = new UsageModel(new Settings(), "Intel Core i7-11700F", null);
            Random random = new Random(7);
            for (int i = 0; i < UsageHistory.Capacity; i++)
            {
                double t = i / (double)(UsageHistory.Capacity - 1);
                bool last = i == UsageHistory.Capacity - 1;
                double burst = Math.Exp(-Math.Pow((t - 0.45) / 0.09, 2));
                UsageSample s = new UsageSample();
                s.CpuPercent = last ? cpu : Clamp(cpu + 45 * burst + random.Next(-5, 9));
                s.MemoryPercent = last ? memory : Clamp(memory - 4 + 4 * t);
                s.GpuPercent = last ? gpu : Clamp(gpu * (0.4 + 0.6 * t) + 35 * burst + random.Next(-4, 5));
                s.MemoryTotalBytes = 32UL << 30;
                s.MemoryUsedBytes = (ulong)(s.MemoryTotalBytes * s.MemoryPercent / 100);
                s.GpuName = "GeForce RTX 5060 Ti";
                s.GpuMemoryTotalBytes = 8UL << 30;
                s.GpuMemoryUsedBytes = (ulong)(s.GpuMemoryTotalBytes * 0.31);
                m.Push(s);
            }
            return m;
        }

        /// <summary>The first instant after startup: nothing has been read yet.</summary>
        internal static UsageModel EmptyModel()
        {
            return new UsageModel(new Settings(), string.Empty, null);
        }

        internal static void RenderPanel(UsageModel model, int dpi, string path)
        {
            Size size = PanelForm.GetSize(dpi);
            UiCallbacks callbacks = new UiCallbacks();
            callbacks.IsAutostartEnabled = () => true;
            using (PanelForm form = new PanelForm(model, callbacks, dpi, new Rectangle(new Point(-32000, -32000), size)))
            {
                form.Offscreen = true;
                form.Show();
                Pump();
                // 24 bpp: GDI text leaves the alpha channel of a 32 bpp target at zero.
                using (Bitmap bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb))
                {
                    form.DrawToBitmap(bmp, new Rectangle(Point.Empty, size));
                    bmp.Save(path, ImageFormat.Png);
                }
            }
            Pump();
        }

        private static void RenderWidget(UsageModel model, int dpi, bool light, bool hover, string path)
        {
            using (Bitmap widget = DrawWidget(model, dpi, light, hover))
            {
                widget.Save(path, ImageFormat.Png);
            }
        }

        private static Bitmap DrawWidget(UsageModel model, int dpi, bool light, bool hover)
        {
            List<WidgetCell> cells = new List<WidgetCell>();
            TaskbarWidget.CollectCells(model, cells);
            using (WidgetRenderer renderer = new WidgetRenderer(dpi))
            {
                Size size = new Size(renderer.MeasureWidth(cells), Theme.Scale(TaskbarHeight, dpi));
                Bitmap canvas = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(canvas))
                using (Bitmap widget = renderer.Render(cells, size, light, hover, false))
                {
                    g.Clear(light ? LightTaskbar : DarkTaskbar);
                    g.DrawImageUnscaled(widget, 0, 0);
                }
                return canvas;
            }
        }

        /// <summary>Dark and light rows: normal, hover, high and critical, unknown.</summary>
        private static void RenderWidgetStates(string path)
        {
            UsageModel[] models = { DemoModel(14, 27, 38), DemoModel(14, 27, 38), DemoModel(100, 85, 93), EmptyModel() };
            const int pitch = 180;
            using (Bitmap canvas = new Bitmap(pitch * models.Length, TaskbarHeight * 2, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(canvas))
                {
                    Theme.Fill(g, new Rectangle(0, 0, canvas.Width, TaskbarHeight), DarkTaskbar);
                    Theme.Fill(g, new Rectangle(0, TaskbarHeight, canvas.Width, TaskbarHeight), LightTaskbar);
                    for (int row = 0; row < 2; row++)
                    {
                        for (int i = 0; i < models.Length; i++)
                        {
                            using (Bitmap widget = DrawWidget(models[i], 96, row == 1, i == 1))
                            {
                                g.DrawImageUnscaled(widget, i * pitch, row * TaskbarHeight);
                            }
                        }
                    }
                }
                canvas.Save(path, ImageFormat.Png);
            }
        }

        private static void RenderTrayIcons(string path)
        {
            double[][] levels = { new double[] { 0, 0, 0 }, new double[] { 3, 27, 1 }, new double[] { 50, 60, 70 }, new double[] { 100, 100, 100 } };
            const int cell = 80;
            using (Bitmap canvas = new Bitmap(cell * levels.Length, cell, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(canvas))
                {
                    g.Clear(DarkTaskbar);
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    for (int i = 0; i < levels.Length; i++)
                    {
                        UsageSample s = new UsageSample();
                        s.CpuPercent = levels[i][0];
                        s.MemoryPercent = levels[i][1];
                        s.GpuPercent = levels[i][2];
                        using (Bitmap icon = TrayIconRenderer.Render(16, TrayIconRenderer.FillHeights(s, 16)))
                        {
                            g.DrawImage(icon, new Rectangle(i * cell + 8, 8, 64, 64));
                        }
                    }
                }
                canvas.Save(path, ImageFormat.Png);
            }
        }

        private static void RenderMenu(UsageModel model, string path)
        {
            UiCallbacks callbacks = new UiCallbacks();
            callbacks.IsAutostartEnabled = () => true;
            using (TrayMenu menu = new TrayMenu(model, callbacks))
            {
                menu.RefreshItems();
                ContextMenuStrip strip = menu.Strip;
                strip.PerformLayout();
                using (Bitmap bmp = new Bitmap(strip.Width, strip.Height, PixelFormat.Format24bppRgb))
                {
                    strip.DrawToBitmap(bmp, new Rectangle(Point.Empty, strip.Size));
                    bmp.Save(path, ImageFormat.Png);
                }
            }
        }

        private static double Clamp(double v)
        {
            return v < 0 ? 0 : v > 100 ? 100 : v;
        }

        private static void Pump()
        {
            for (int i = 0; i < 5; i++) Application.DoEvents();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using BarMonitor.Monitor;

namespace BarMonitor.Diagnostics
{
    /// <summary>Counter math, and one real reading on this PC.</summary>
    public static class MonitorTests
    {
        public static void Test_CpuPercent(TestContext t)
        {
            t.Near(25, CpuReader.Percent(750, 800, 200), 0.001, "kernel time includes idle time");
            t.Near(0, CpuReader.Percent(1000, 1000, 0), 0.001, "fully idle");
            t.Near(100, CpuReader.Percent(0, 400, 600), 0.001, "fully busy");
            t.Near(0, CpuReader.Percent(1001, 1000, 0), 0.001, "never negative");
            t.Check(double.IsNaN(CpuReader.Percent(0, 0, 0)), "no time elapsed is unknown, not zero");
        }

        public static void Test_CpuName(TestContext t)
        {
            t.AreEqual("Intel Core i7-11700F", CpuReader.CleanName("11th Gen Intel(R) Core(TM) i7-11700F @ 2.50GHz"), "Intel");
            t.AreEqual("AMD Ryzen 7 5800X", CpuReader.CleanName("AMD Ryzen 7 5800X 8-Core Processor             "), "AMD");
            t.AreEqual("Intel Core i5-4460", CpuReader.CleanName("Intel(R) Core(TM) i5-4460  CPU @ 3.20GHz"), "older Intel");
            t.AreEqual(string.Empty, CpuReader.CleanName(null), "missing");
        }

        public static void Test_GpuKeys(TestContext t)
        {
            t.AreEqual("luid_0x00000000_0x0000F6AA_phys_0_eng_0_engtype_3D",
                GpuReader.EngineKey("pid_10164_luid_0x00000000_0x0000F6AA_phys_0_eng_0_engtype_3D"), "engine key drops the process");
            t.Check(GpuReader.EngineKey("_Total") == null, "instances without a LUID are ignored");
            t.Check(GpuReader.EngineKey("pid_1_luid_0x00000000_0x0000F6AA_phys_0_eng_0_engtype_3D")
                .StartsWith(GpuAdapters.FormatLuid(0, 0xF6AA), StringComparison.OrdinalIgnoreCase), "DXGI and counter LUIDs match");
        }

        public static void Test_GpuBusiest(TestContext t)
        {
            t.Near(42, GpuReader.Busiest(new double[] { 3, 42, 17 }), 0.001, "the busiest engine wins, engines are not added up");
            t.Near(100, GpuReader.Busiest(new double[] { 104.2 }), 0.001, "capped at 100");
            t.Near(0, GpuReader.Busiest(new double[0]), 0.001, "no engines");
        }

        public static void Test_GpuNames(TestContext t)
        {
            t.AreEqual("GeForce RTX 5060 Ti", GpuAdapters.CleanName("NVIDIA GeForce RTX 5060 Ti"), "NVIDIA");
            t.AreEqual("Radeon RX 7800 XT", GpuAdapters.CleanName("AMD Radeon RX 7800 XT"), "AMD");
            t.AreEqual("Intel UHD Graphics 770", GpuAdapters.CleanName("Intel(R) UHD Graphics 770"), "Intel");
        }

        public static void Test_MainGpuIsTheOneWithMostMemory(TestContext t)
        {
            GpuAdapter integrated = new GpuAdapter { Name = "integrated", DedicatedBytes = 128UL << 20 };
            GpuAdapter discrete = new GpuAdapter { Name = "discrete", DedicatedBytes = 8UL << 30 };
            t.AreEqual("discrete", GpuAdapters.PickMain(new List<GpuAdapter> { integrated, discrete }).Name, "discrete card");
            t.Check(GpuAdapters.PickMain(new List<GpuAdapter>()) == null, "no GPU");
        }

        public static void Test_RealReadings(TestContext t)
        {
            CpuReader cpu = new CpuReader();
            t.Check(double.IsNaN(cpu.Read()), "the first CPU read only sets the baseline");
            using (GpuReader gpu = new GpuReader())
            {
                gpu.Read(new UsageSample());
                Thread.Sleep(300);
                UsageSample s = new UsageSample();
                s.CpuPercent = cpu.Read();
                MemoryReader.Read(s);
                gpu.Read(s);
                t.Check(s.CpuPercent >= 0 && s.CpuPercent <= 100, "CPU in range: " + s.CpuPercent);
                t.Check(s.MemoryPercent > 0 && s.MemoryPercent < 100, "memory in range: " + s.MemoryPercent);
                t.Check(s.MemoryUsedBytes < s.MemoryTotalBytes, "memory used below total");
                // A PC without GPU counters (virtual machine, old driver) is a supported case.
                if (double.IsNaN(s.GpuPercent)) t.Note("no GPU counters on this PC");
                else t.Check(s.GpuPercent >= 0 && s.GpuPercent <= 100, "GPU in range: " + s.GpuPercent);
            }
        }
    }
}

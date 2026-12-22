using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using BarMonitor.App;

namespace BarMonitor.Monitor
{
    public sealed class GpuAdapter
    {
        public string Name;
        public ulong DedicatedBytes;

        /// <summary>Same text the performance counters use: "luid_0x00000000_0x0000F6AA".</summary>
        public string LuidKey;
    }

    /// <summary>Lists the hardware GPUs through DXGI, for their name, memory size and LUID.</summary>
    public static class GpuAdapters
    {
        private const uint SoftwareAdapterFlag = 2;
        private const int MaxAdapters = 32;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_ADAPTER_DESC1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideoMemory;
            public UIntPtr DedicatedSystemMemory;
            public UIntPtr SharedSystemMemory;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }

        // Only the methods used here have real signatures; the rest just hold their vtable slot.
        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIFactory1
        {
            void SetPrivateData();
            void SetPrivateDataInterface();
            void GetPrivateData();
            void GetParent();
            void EnumAdapters();
            void MakeWindowAssociation();
            void GetWindowAssociation();
            void CreateSwapChain();
            void CreateSoftwareAdapter();
            [PreserveSig]
            int EnumAdapters1(uint index, out IDXGIAdapter1 adapter);
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter1
        {
            void SetPrivateData();
            void SetPrivateDataInterface();
            void GetPrivateData();
            void GetParent();
            void EnumOutputs();
            void GetDesc();
            void CheckInterfaceSupport();
            [PreserveSig]
            int GetDesc1(out DXGI_ADAPTER_DESC1 desc);
        }

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IDXGIFactory1 factory);

        /// <summary>Never throws; an empty list means no hardware GPU was found.</summary>
        public static List<GpuAdapter> List()
        {
            List<GpuAdapter> result = new List<GpuAdapter>();
            IDXGIFactory1 factory = null;
            try
            {
                Guid iid = typeof(IDXGIFactory1).GUID;
                if (CreateDXGIFactory1(ref iid, out factory) != 0 || factory == null) return result;
                for (uint i = 0; i < MaxAdapters; i++)
                {
                    IDXGIAdapter1 adapter;
                    if (factory.EnumAdapters1(i, out adapter) != 0 || adapter == null) break;
                    try
                    {
                        DXGI_ADAPTER_DESC1 desc;
                        if (adapter.GetDesc1(out desc) != 0 || (desc.Flags & SoftwareAdapterFlag) != 0) continue;
                        GpuAdapter item = new GpuAdapter();
                        item.Name = CleanName(desc.Description);
                        item.DedicatedBytes = desc.DedicatedVideoMemory.ToUInt64();
                        item.LuidKey = FormatLuid(desc.LuidHigh, desc.LuidLow);
                        result.Add(item);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(adapter);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("DXGI adapter list failed: " + ex.Message);
            }
            finally
            {
                if (factory != null) Marshal.ReleaseComObject(factory);
            }
            return result;
        }

        /// <summary>The adapter with the most memory of its own: the discrete card when there is one.</summary>
        public static GpuAdapter PickMain(IList<GpuAdapter> adapters)
        {
            GpuAdapter best = null;
            foreach (GpuAdapter a in adapters)
            {
                if (best == null || a.DedicatedBytes > best.DedicatedBytes) best = a;
            }
            return best;
        }

        internal static string FormatLuid(int high, uint low)
        {
            return string.Format(CultureInfo.InvariantCulture, "luid_0x{0:X8}_0x{1:X8}", high, low);
        }

        /// <summary>"NVIDIA GeForce RTX 5060 Ti" to "GeForce RTX 5060 Ti"; "AMD Radeon(TM) ..." to "Radeon ...".</summary>
        internal static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string s = raw.Replace("(R)", string.Empty).Replace("(TM)", string.Empty).Trim();
            if (s.StartsWith("NVIDIA GeForce", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
            else if (s.StartsWith("AMD Radeon", StringComparison.OrdinalIgnoreCase)) s = s.Substring(4);
            return s;
        }
    }
}

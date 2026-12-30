using System.Runtime.InteropServices;

namespace NebulaFastVideoEncoder.Core;

public sealed record GraphicsCard(string Name, GpuVendor? Vendor, string Driver);

/// <summary>Windows'un gördüğü ekran kartları (DXGI). Yalnızca durum göstermek içindir; kodlayabildiğine deneme karar verir.</summary>
public static unsafe class GraphicsCards
{
    public static List<GraphicsCard> List()
    {
        var cards = new List<GraphicsCard>();
        var factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
        if (CreateDXGIFactory1(in factoryId, out var factory) < 0) return cards;
        try
        {
            // Sıra numaraları IDXGIFactory ve IDXGIAdapter arayüzlerindeki yerlerdir.
            var enumerate = (delegate* unmanaged<nint, uint, nint*, int>)Method(factory, 7);
            nint adapter;
            for (uint i = 0; enumerate(factory, i, &adapter) >= 0; i++)
            {
                try
                {
                    Description d;
                    if (((delegate* unmanaged<nint, Description*, int>)Method(adapter, 8))(adapter, &d) < 0) continue;
                    GpuVendor? vendor = d.VendorId switch { 0x10DE => GpuVendor.Nvidia, 0x8086 => GpuVendor.Intel, 0x1002 or 0x1022 => GpuVendor.Amd, _ => null };
                    if (vendor is null) continue; // Microsoft'un yazılım kartı
                    var deviceId = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"); // IDXGIDevice
                    long version;
                    bool known = ((delegate* unmanaged<nint, Guid*, long*, int>)Method(adapter, 9))(adapter, &deviceId, &version) >= 0;
                    cards.Add(new(new string(d.Name).Trim(), vendor, known ? DriverText(vendor.Value, version) : ""));
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
        return cards.Distinct().ToList();
    }

    /// <summary>NVIDIA sürümü sitesindeki yazımıyla verir: 32.0.15.7283 → 572.83.</summary>
    public static string DriverText(GpuVendor vendor, long version)
    {
        int Part(int shift) => (int)(version >> shift & 0xFFFF);
        return vendor == GpuVendor.Nvidia ? $"{Part(16) % 10}{Part(0) / 100:00}.{Part(0) % 100:00}" : $"{Part(48)}.{Part(32)}.{Part(16)}.{Part(0)}";
    }

    private static nint Method(nint instance, int index) => (*(nint**)instance)[index];

    [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(in Guid id, out nint factory);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Description
    {
        public fixed char Name[128];
        public uint VendorId, DeviceId, SubSysId, Revision;
        public nuint VideoMemory, SystemMemory, SharedMemory;
        public long Luid;
    }
}

using System.Runtime.InteropServices;

internal static class OfflineReplayReadiness
{
    private const uint TbsTpmNotFound = 0x8028400F;

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfo
    {
        internal uint StructureVersion, TpmVersion, InterfaceType, ImplementationRevision;
    }

    [DllImport("tbs.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint Tbsi_GetDeviceInfo(uint size, out DeviceInfo info);

    internal sealed record Finding(string Device, string Freshness, string? TbsStatus = null);

    internal static Finding Probe()
    {
        try
        {
            uint status = Tbsi_GetDeviceInfo((uint)Marshal.SizeOf<DeviceInfo>(), out var device);
            return status switch
            {
                0 when device.TpmVersion == 2 => new("Tpm20Detected", "Unestablished"),
                0 => new("UnsupportedTpmVersion", "Unestablished"),
                TbsTpmNotFound => new("TpmNotFound", "Unestablished"),
                _ => new("DeviceInfoUnavailable", "Unestablished", $"0x{status:X8}")
            };
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return new("TbsUnavailable", "Unestablished");
        }
    }
}

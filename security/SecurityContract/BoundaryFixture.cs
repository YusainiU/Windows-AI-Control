using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;

internal static class BoundaryFixture
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfoNative
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInfoNative info);
    internal static (uint Volume, ulong Index) Inspect(SafeFileHandle handle)
    {
        if (!GetFileInformationByHandle(handle, out var info))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (info.Links != 1 || (info.Attributes & (uint)(FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
            throw new IOException("Unexpected file type or link count");
        return (info.Volume, ((ulong)info.IndexHigh << 32) | info.IndexLow);
    }
    internal static (uint Volume, ulong Index) InspectDirectory(SafeFileHandle handle)
    {
        if (!GetFileInformationByHandle(handle, out var info))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if ((info.Attributes & (uint)FileAttributes.Directory) == 0 ||
            (info.Attributes & (uint)FileAttributes.ReparsePoint) != 0)
            throw new IOException("Unexpected directory type");
        return (info.Volume, ((ulong)info.IndexHigh << 32) | info.IndexLow);
    }
    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CreateHardLink(string link, string existing, IntPtr reserved);
    internal static void SelfTest()
    {
        var root = Directory.CreateTempSubdirectory("wac-boundary-");
        var file = Path.Combine(root.FullName, "original");
        var link = Path.Combine(root.FullName, "alias");
        try
        {
            File.WriteAllBytes(file, new byte[] { 1 });
            (uint Volume, ulong Index) identity;
            using (var stream = File.OpenRead(file)) identity = Inspect(stream.SafeFileHandle);
            using (var stream = File.OpenRead(file))
                if (Inspect(stream.SafeFileHandle) != identity) throw new Exception("File identity changed");
            if (!CreateHardLink(link, file, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            using (var stream = File.OpenRead(file))
            {
                bool rejected = false;
                try { Inspect(stream.SafeFileHandle); }
                catch (IOException) { rejected = true; }
                if (!rejected) throw new Exception("Hard-linked file accepted");
            }
            File.Delete(link);
            using (var stream = File.OpenRead(file))
                if (Inspect(stream.SafeFileHandle) != identity) throw new Exception("Original identity changed");
        }
        finally { File.Delete(link); File.Delete(file); root.Delete(); }
        Console.WriteLine("Handle identity and hard-link fixture checks passed");
    }
}

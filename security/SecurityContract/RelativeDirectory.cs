using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class RelativeDirectory
{
    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length, MaximumLength;
        public IntPtr Buffer;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ObjectAttributes
    {
        public int Length;
        public IntPtr RootDirectory, ObjectName;
        public uint Attributes;
        public IntPtr SecurityDescriptor, SecurityQualityOfService;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct IoStatus
    {
        public IntPtr Status, Information;
    }
    [DllImport("ntdll.dll")]
    private static extern int NtCreateFile(out SafeFileHandle handle, uint access,
        ref ObjectAttributes attributes, out IoStatus status, IntPtr allocationSize,
        uint fileAttributes, uint shareAccess, uint disposition, uint options,
        IntPtr eaBuffer, uint eaLength);

    internal static SafeFileHandle Open(SafeFileHandle parent, string name) => OpenChild(parent, name, true);
    internal static SafeFileHandle OpenFile(SafeFileHandle parent, string name) => OpenChild(parent, name, false);
    private static SafeFileHandle OpenChild(SafeFileHandle parent, string name, bool directory)
    {
        if (name.Length is < 1 or > 100 || name is "." or ".." ||
            name.EndsWith('.') || name.EndsWith(' ') ||
            name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new IOException("Invalid relative directory name");
        BoundaryFixture.InspectDirectory(parent);
        IntPtr buffer = IntPtr.Zero, descriptor = IntPtr.Zero;
        bool retained = false;
        try
        {
            parent.DangerousAddRef(ref retained);
            buffer = Marshal.StringToHGlobalUni(name);
            var unicode = new UnicodeString { Length = (ushort)(name.Length * 2),
                MaximumLength = (ushort)((name.Length + 1) * 2), Buffer = buffer };
            descriptor = Marshal.AllocHGlobal(Marshal.SizeOf<UnicodeString>());
            Marshal.StructureToPtr(unicode, descriptor, false);
            var attributes = new ObjectAttributes { Length = Marshal.SizeOf<ObjectAttributes>(),
                RootDirectory = parent.DangerousGetHandle(), ObjectName = descriptor, Attributes = 0x40 };
            // FILE_LIST_DIRECTORY | FILE_READ_ATTRIBUTES | READ_CONTROL | SYNCHRONIZE;
            // FILE_OPEN, DIRECTORY_FILE | SYNCHRONOUS_IO_NONALERT | OPEN_REPARSE_POINT.
            int status = NtCreateFile(out var handle, 0x120081, ref attributes, out _,
                IntPtr.Zero, 0, directory ? 3u : 1u, 1, directory ? 0x200021u : 0x200060u, IntPtr.Zero, 0);
            if (status != 0 || handle.IsInvalid)
            {
                handle.Dispose();
                throw new IOException($"Relative open failed: 0x{status:X8}");
            }
            try { if (directory) BoundaryFixture.InspectDirectory(handle); else BoundaryFixture.Inspect(handle); return handle; }
            catch { handle.Dispose(); throw; }
        }
        finally
        {
            Marshal.FreeHGlobal(descriptor);
            Marshal.FreeHGlobal(buffer);
            if (retained) parent.DangerousRelease();
        }
    }
    internal static void Reject(Func<SafeFileHandle> action)
    {
        try { using var handle = action(); }
        catch (IOException) { return; }
        throw new Exception("Unsafe relative directory accepted");
    }
}

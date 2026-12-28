using System.Runtime.InteropServices;
using System.Buffers.Binary;
using System.Security.AccessControl;
using Microsoft.Win32.SafeHandles;

internal static class RelativeDirectory
{
    private sealed class FileOperationException(int status) : IOException($"Relative file operation failed: 0x{status:X8}")
    {
        internal bool Missing => status == unchecked((int)0xC0000034);
    }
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
    [StructLayout(LayoutKind.Sequential)]
    private struct FileRenameInformation
    {
        public uint Replace;
        public IntPtr RootDirectory;
        public uint FileNameLength;
        public ushort FileName;
    }
    [DllImport("ntdll.dll")]
    private static extern int NtSetInformationFile(SafeFileHandle file, out IoStatus status,
        [In] byte[] information, int length, int informationClass);
    [DllImport("ntdll.dll")]
    private static extern int NtCreateFile(out SafeFileHandle handle, uint access,
        ref ObjectAttributes attributes, out IoStatus status, IntPtr allocationSize,
        uint fileAttributes, uint shareAccess, uint disposition, uint options,
        IntPtr eaBuffer, uint eaLength);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryDirectoryFile(SafeFileHandle directory, IntPtr evt,
        IntPtr apcRoutine, IntPtr apcContext, out IoStatus status, [Out] byte[] information,
        uint length, int informationClass, [MarshalAs(UnmanagedType.U1)] bool singleEntry,
        IntPtr fileName, [MarshalAs(UnmanagedType.U1)] bool restartScan);

    // Enumerate the opened directory itself. The caller serializes access to its enumeration cursor.
    internal static bool ContainsOnly(SafeFileHandle directory, string expectedName)
    {
        const int fileNamesInformation = 12, headerSize = 12;
        const int noMoreFiles = unchecked((int)0x80000006);
        var buffer = new byte[4096];
        bool found = false;
        // The helper and at most two dot entries, followed by end of enumeration.
        for (int entry = 0; entry < 4; entry++)
        {
            int status = NtQueryDirectoryFile(directory, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                out var io, buffer, (uint)buffer.Length, fileNamesInformation, true, IntPtr.Zero, entry == 0);
            if (status == noMoreFiles) return found;
            long used = io.Information.ToInt64();
            if (status != 0 || used < headerSize || used > buffer.Length)
                throw new IOException($"Directory inventory query failed: 0x{status:X8}");
            int length = BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(8, 4));
            if (BinaryPrimitives.ReadUInt32LittleEndian(buffer) != 0 ||
                length < 2 || length > used - headerSize || length % 2 != 0)
                throw new IOException("Invalid directory inventory response");
            string name = System.Text.Encoding.Unicode.GetString(buffer, headerSize, length);
            if (name is "." or "..") continue;
            if (found || !string.Equals(name, expectedName, StringComparison.Ordinal)) return false;
            found = true;
        }
        return false;
    }

    internal static SafeFileHandle Open(SafeFileHandle parent, string name) => OpenChild(parent, name, true);
    internal static SafeFileHandle OpenFile(SafeFileHandle parent, string name, bool exclusive = false) =>
        OpenChild(parent, name, false, exclusive: exclusive);

    internal static SafeFileHandle CreateProtectedDirectory(SafeFileHandle parent, string name) =>
        CreateProtectedChild(parent, name, true, InstallationLocations.StorageSddl);

    internal static SafeFileHandle CreateProtectedFile(SafeFileHandle parent, string name) =>
        CreateProtectedChild(parent, name, false, "O:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)");

    internal static SafeFileHandle OpenProtectedStorageDirectory(SafeFileHandle parent, string name, bool provision)
    {
        if (!StoragePreflight.WindowsExecutableAncestor(HandleSecurity.Read(parent), volumeRoot: true))
            throw new UnauthorizedAccessException("Unsafe protected storage parent");
        SafeFileHandle directory;
        try { directory = Open(parent, name); }
        catch (FileOperationException ex) when (ex.Missing && provision)
        {
            directory = CreateProtectedChild(parent, name, true, InstallationLocations.StorageSddl,
                allowUnrelatedDirectories: true);
            try
            {
                CreateProtectedFile(directory, ProtectedStorage.TransactionLockFile).Dispose();
                ProtectedStorage.ProvisionTransactionRecords(directory);
                return directory;
            }
            catch { directory.Dispose(); throw; }
        }
        try
        {
            if (BoundaryFixture.InspectDirectory(directory).Volume != BoundaryFixture.InspectDirectory(parent).Volume ||
                !StorageInspection.InspectDescriptor(HandleSecurity.Read(directory)))
                throw new UnauthorizedAccessException("Unsafe protected storage directory");
            return directory;
        }
        catch { directory.Dispose(); throw; }
    }

    internal static SafeFileHandle OpenExecutableDirectory(SafeFileHandle parent, string name, bool createIfMissing = false,
        bool programFilesParent = false)
    {
        SafeFileHandle handle;
        try { handle = Open(parent, name); }
        catch (FileOperationException ex) when (ex.Missing && createIfMissing)
        {
            return CreateProtectedChild(parent, name, true, InstallationLocations.ExecutableSddl, executable: true,
                programFilesParent: programFilesParent);
        }
        try
        {
            if (BoundaryFixture.InspectDirectory(handle).Volume != BoundaryFixture.InspectDirectory(parent).Volume ||
                !StorageInspection.InspectDescriptor(HandleSecurity.Read(handle), executable: true))
                throw new UnauthorizedAccessException("Unsafe executable directory");
            return handle;
        }
        catch { handle.Dispose(); throw; }
    }

    internal static SafeFileHandle? OpenFileIfPresent(SafeFileHandle parent, string name)
    {
        try { return OpenFile(parent, name); }
        catch (FileOperationException ex) when (ex.Missing) { return null; }
    }

    internal static void PublishProtectedFile(SafeFileHandle directory, string name, ReadOnlySpan<byte> contents)
    {
        byte[] data = contents.ToArray();
        PublishFile(directory, null, name, stream => stream.Write(data), executable: false);
    }

#if !CONSUMER_PREVIEW
    internal static void PublishDevelopmentApproval(SafeFileHandle directory, ReadOnlySpan<byte> contents)
    {
        byte[] data = contents.ToArray();
        PublishFile(directory, null, DevelopmentOperations.ApprovalFile, stream => stream.Write(data), executable: true);
    }
#endif

    internal static void ReplaceProtectedCheckpoint(SafeFileHandle directory, ReadOnlySpan<byte> contents)
    {
        byte[] data = contents.ToArray();
        PublishFile(directory, null, ProtectedStorage.CurrentCheckpointFile, stream => stream.Write(data),
            executable: false, replace: true);
    }

    internal static void PublishExecutable(SafeFileHandle staging, SafeFileHandle target, Stream source,
        byte[] digest)
    {
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(target), executable: true) ||
            BoundaryFixture.InspectDirectory(staging).Volume != BoundaryFixture.InspectDirectory(target).Volume)
            throw new UnauthorizedAccessException("Unsafe executable publication directory");
        PublishFile(staging, target, ReleaseTrust.FileName, stream =>
        {
            const int maximum = 128 * 1024 * 1024;
            var buffer = new byte[65536];
            int total = 0;
            int read;
            while ((read = source.Read(buffer)) != 0)
            {
                total += read;
                if (total > maximum) throw new InvalidDataException("Executable exceeds release size limit");
                stream.Write(buffer, 0, read);
            }
            if (!InstallationReadiness.MatchDigest(stream, digest))
                throw new InvalidDataException("Staged executable does not match the signed release");
        }, executable: true);
    }

    private static void PublishFile(SafeFileHandle directory, SafeFileHandle? target, string name,
        Action<FileStream> write, bool executable, bool replace = false)
    {
        ValidateName(name);
        string sddl = executable ? InstallationLocations.ExecutableSddl : "O:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)";
        using var pending = CreateProtectedChild(directory, $"pending-{Guid.NewGuid():N}.tmp", false,
            sddl, deleteAccess: true, executable: executable);
        using var stream = new FileStream(pending, FileAccess.ReadWrite, bufferSize: 1);
        bool published = false;
        try
        {
            write(stream);
            stream.Flush(true);
            RenameFile(pending, target, name, replace);
            published = true;
        }
        finally
        {
            if (!published)
            {
                const int fileDispositionInformation = 13;
                int status = NtSetInformationFile(pending, out _, [1], 1, fileDispositionInformation);
                if (status != 0)
                    throw new IOException($"Could not discard unpublished protected file: 0x{status:X8}");
            }
        }
    }

    private static void RenameFile(SafeFileHandle file, SafeFileHandle? target, string name, bool replace)
    {
        const int fileRenameInformation = 10;
        int lengthOffset = Marshal.OffsetOf<FileRenameInformation>(nameof(FileRenameInformation.FileNameLength)).ToInt32();
        int nameOffset = Marshal.OffsetOf<FileRenameInformation>(nameof(FileRenameInformation.FileName)).ToInt32();
        byte[] encoded = System.Text.Encoding.Unicode.GetBytes(name);
        int rootOffset = Marshal.OffsetOf<FileRenameInformation>(nameof(FileRenameInformation.RootDirectory)).ToInt32();
        var rename = new byte[Marshal.SizeOf<FileRenameInformation>() + encoded.Length];
        rename[0] = replace ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteInt32LittleEndian(rename.AsSpan(lengthOffset), encoded.Length);
        encoded.CopyTo(rename.AsSpan(nameOffset));
        bool retained = false;
        try
        {
            if (target is not null)
            {
                target.DangerousAddRef(ref retained);
                nint root = target.DangerousGetHandle();
                MemoryMarshal.Write(rename.AsSpan(rootOffset), in root);
            }
            int status = NtSetInformationFile(file, out _, rename, rename.Length, fileRenameInformation);
            if (status != 0) throw new IOException($"Protected file publication failed: 0x{status:X8}");
        }
        finally { if (retained) target!.DangerousRelease(); }
    }

    private static SafeFileHandle CreateProtectedChild(SafeFileHandle parent, string name, bool directory, string sddl,
        bool deleteAccess = false, bool executable = false, bool programFilesParent = false,
        bool allowUnrelatedDirectories = false)
    {
        var ancestor = HandleSecurity.Read(parent);
        if (!(programFilesParent || allowUnrelatedDirectories ?
            StoragePreflight.WindowsExecutableAncestor(ancestor, volumeRoot: allowUnrelatedDirectories) :
            executable ? StorageInspection.InspectDescriptor(ancestor, executable: true) :
            StoragePreflight.AncestorDescriptor(ancestor)))
            throw new UnauthorizedAccessException("Unsafe provisioning parent permissions");
        var descriptor = new RawSecurityDescriptor(sddl);
        byte[] security = new byte[descriptor.BinaryLength];
        descriptor.GetBinaryForm(security, 0);
        var handle = OpenChild(parent, name, directory, security, deleteAccess);
        try
        {
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle, file: !directory), executable))
                throw new UnauthorizedAccessException("Created object has unsafe permissions");
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static void ValidateName(string name)
    {
        if (name.Length is < 1 or > 100 || name is "." or ".." ||
            name.EndsWith('.') || name.EndsWith(' ') ||
            name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ' ')))
            throw new IOException("Invalid relative directory name");
    }

    private static SafeFileHandle OpenChild(SafeFileHandle parent, string name, bool directory, byte[]? security = null,
        bool deleteAccess = false, bool exclusive = false)
    {
        ValidateName(name);
        BoundaryFixture.InspectDirectory(parent);
        IntPtr buffer = IntPtr.Zero, descriptor = IntPtr.Zero;
        GCHandle securityPin = default;
        bool retained = false;
        try
        {
            parent.DangerousAddRef(ref retained);
            buffer = Marshal.StringToHGlobalUni(name);
            var unicode = new UnicodeString { Length = (ushort)(name.Length * 2),
                MaximumLength = (ushort)((name.Length + 1) * 2), Buffer = buffer };
            descriptor = Marshal.AllocHGlobal(Marshal.SizeOf<UnicodeString>());
            Marshal.StructureToPtr(unicode, descriptor, false);
            if (security is not null) securityPin = GCHandle.Alloc(security, GCHandleType.Pinned);
            var attributes = new ObjectAttributes { Length = Marshal.SizeOf<ObjectAttributes>(),
                RootDirectory = parent.DangerousGetHandle(), ObjectName = descriptor, Attributes = 0x40,
                SecurityDescriptor = securityPin.IsAllocated ? securityPin.AddrOfPinnedObject() : IntPtr.Zero };
            const uint fileOpen = 1, fileCreate = 2, readAccess = 0x120081, writeData = 2;
            bool create = security is not null;
            uint access = create && !directory ? readAccess | writeData : readAccess;
            if (deleteAccess) access |= 0x10000;
            uint sharing = directory ? 3u : create || exclusive ? 0u : 1u;
            int status = NtCreateFile(out var handle, access, ref attributes, out _,
                IntPtr.Zero, 0, sharing, create ? fileCreate : fileOpen,
                directory ? 0x200021u : 0x200060u, IntPtr.Zero, 0);
            if (status != 0 || handle.IsInvalid)
            {
                handle.Dispose();
                throw new FileOperationException(status);
            }
            try { if (directory) BoundaryFixture.InspectDirectory(handle); else BoundaryFixture.Inspect(handle); return handle; }
            catch { handle.Dispose(); throw; }
        }
        finally
        {
            if (securityPin.IsAllocated) securityPin.Free();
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

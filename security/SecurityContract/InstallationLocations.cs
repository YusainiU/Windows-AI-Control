using System.Runtime.InteropServices;
using System.Text.Json;
using System.Security.AccessControl;
using System.ComponentModel;
using System.Text;

internal static class InstallationLocations
{
    private static readonly Guid ProgramFiles = new("905e63b6-c1bf-494e-b29c-65b732d3d21a");
    private static readonly Guid ProgramData = new("62ab5d82-fdc1-4dc3-a9dd-070d1d495d97");
    internal const string StorageSddl = "O:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)";
    internal const string ProductDirectory = "Windows AI Control";
    internal const string StorageDirectory = "WindowsAIControl";
    internal const string DevelopmentProductDirectory = "Windows AI Control Development";
    private const string DevelopmentStorageDirectory = "transaction-storage";
    internal const string ExecutableSddl = "O:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FRFX;;;BU)";
    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string mountPoint, StringBuilder volumeName, uint length);
    private static string Resolve(Guid id)
    {
        IntPtr pointer = IntPtr.Zero;
        try
        {
            // DEFAULT_PATH | DONT_VERIFY; no CREATE flag.
            int hr = SHGetKnownFolderPath(ref id, 0x4400, IntPtr.Zero, out pointer);
            if (hr != 0) Marshal.ThrowExceptionForHR(hr);
            string path = Marshal.PtrToStringUni(pointer) ?? throw new IOException("Missing known folder");
            if (path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1] != ':' ||
                path[2] != '\\' || !Path.IsPathFullyQualified(path) ||
                !string.Equals(Path.GetFullPath(path), path, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Unexpected known folder path");
            return path;
        }
        finally { Marshal.FreeCoTaskMem(pointer); }
    }
    internal static (string Helper, string Storage) Paths() =>
        (Path.Combine(Resolve(ProgramFiles), ProductDirectory),
         Path.Combine(Resolve(ProgramData), StorageDirectory));

    internal static InstallationReadiness.DirectoryChain OpenProgramFiles() =>
        OpenKnownFolder(ProgramFiles, allowUnrelatedDirectories: false);

    internal static InstallationReadiness.DirectoryChain OpenTransactionStorage(bool provision = false, bool development = false)
    {
        var chain = development ? OpenProgramFiles() : OpenKnownFolder(ProgramData, allowUnrelatedDirectories: true);
        try
        {
            if (development)
                chain.Retain(RelativeDirectory.OpenExecutableDirectory(chain.Leaf, DevelopmentProductDirectory,
                    createIfMissing: provision, programFilesParent: true));
            chain.Retain(RelativeDirectory.OpenProtectedStorageDirectory(chain.Leaf,
                development ? DevelopmentStorageDirectory : StorageDirectory, provision));
            return chain;
        }
        catch { chain.Dispose(); throw; }
    }

    private static InstallationReadiness.DirectoryChain OpenKnownFolder(Guid folderId, bool allowUnrelatedDirectories)
    {
        string path = Resolve(folderId);
        string root = Path.GetPathRoot(path) ?? throw new IOException("Known folder volume is missing");
        if (!string.Equals(Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Known folder is outside the supported volume-root layout");
        var volume = new StringBuilder(64);
        if (!GetVolumeNameForVolumeMountPointW(root, volume, (uint)volume.Capacity))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        string volumeName = volume.ToString();
        const string prefix = @"\\?\Volume";
        if (!volumeName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !volumeName.EndsWith('\\') || !Guid.TryParseExact(volumeName[prefix.Length..^1], "B", out _))
            throw new IOException("Unexpected known folder volume name");
        var chain = new InstallationReadiness.DirectoryChain();
        try
        {
            var volumeRoot = DirectoryBoundary.Open(volumeName);
            chain.Retain(volumeRoot);
            if (!StoragePreflight.WindowsExecutableAncestor(HandleSecurity.Read(volumeRoot), volumeRoot: true))
                throw new UnauthorizedAccessException("Unsafe known folder volume root");
            var folder = RelativeDirectory.Open(volumeRoot, Path.GetFileName(path));
            chain.Retain(folder);
            if (BoundaryFixture.InspectDirectory(folder).Volume != BoundaryFixture.InspectDirectory(volumeRoot).Volume ||
                !StoragePreflight.WindowsExecutableAncestor(HandleSecurity.Read(folder), volumeRoot: allowUnrelatedDirectories))
                throw new UnauthorizedAccessException("Unsafe known folder directory");
            return chain;
        }
        catch { chain.Dispose(); throw; }
    }

    private static InstallationReadiness.Finding InspectExecutableRoot()
    {
        try
        {
            using var anchor = OpenProgramFiles();
            return new("Program Files", "AnchorVerified");
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException)
        { return new("Program Files", "AnchorRejected"); }
    }
    // Read-only diagnostic; never authorizes execution or creates directories.
    private static InstallationReadiness.Finding InspectPath(string path)
    {
        string root = Path.GetPathRoot(path) ?? throw new IOException("Missing root");
        try
        {
            using var anchor = DirectoryBoundary.Open(root);
            return InstallationReadiness.Screen(anchor,
                path[root.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries));
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        { return new("Root", "InspectionFailed"); }
    }
    internal static int Report()
    {
        try
        {
            var paths = Paths();
            Console.WriteLine(JsonSerializer.Serialize(new { Schema = 1, Status = "Blocked",
                WriteAllowed = false, HelperDirectory = paths.Helper, StorageDirectory = paths.Storage,
                StorageInspection = InspectPath(paths.Storage), HelperInspection = InspectPath(paths.Helper),
                ExecutableAnchor = InspectExecutableRoot(),
                TransactionFreshness = new { Mode = "ProtectedCheckpoint", CoordinatedRestoreMayGoUndetected = true },
                Compatibility = PolicyCompatibility.Inspect(["NotepadAI", "PaintCreator", "PaintCocreator", "PaintGenerativeFill"]),
                Blockers = new[] { "TrustedRootNotEstablished", "PublisherTrustNotConfigured",
                    "ProtectedProvisioningNotVerified" } }));
            return 0;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or ExternalException or UnauthorizedAccessException)
        {
            Console.WriteLine("""{"Schema":1,"Status":"Blocked","WriteAllowed":false,"Error":"LocationResolutionFailed"}""");
            return 2;
        }
    }
    internal static void SelfTest()
    {
        var before = Paths();
        string? pf = Environment.GetEnvironmentVariable("ProgramFiles");
        string? pd = Environment.GetEnvironmentVariable("ProgramData");
        try
        {
            Environment.SetEnvironmentVariable("ProgramFiles", @"Z:\untrusted");
            Environment.SetEnvironmentVariable("ProgramData", @"Z:\untrusted");
            if (Paths() != before) throw new Exception("Environment substituted known folder");
        }
        finally
        {
            Environment.SetEnvironmentVariable("ProgramFiles", pf);
            Environment.SetEnvironmentVariable("ProgramData", pd);
        }
        if (!StorageInspection.InspectDescriptor(new RawSecurityDescriptor(StorageSddl)))
            throw new Exception("Protected storage descriptor rejected");
        Console.WriteLine("Known folder resolution and protected storage descriptor fixture checks passed");
    }
}

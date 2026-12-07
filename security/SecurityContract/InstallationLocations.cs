using System.Runtime.InteropServices;
using System.Text.Json;
using System.Security.AccessControl;

internal static class InstallationLocations
{
    private static readonly Guid ProgramFiles = new("905e63b6-c1bf-494e-b29c-65b732d3d21a");
    private static readonly Guid ProgramData = new("62ab5d82-fdc1-4dc3-a9dd-070d1d495d97");
    internal const string StorageSddl = "O:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)";
    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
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
        (Path.Combine(Resolve(ProgramFiles), "Windows AI Control"),
         Path.Combine(Resolve(ProgramData), "WindowsAIControl"));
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

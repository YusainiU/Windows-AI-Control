using Microsoft.Win32.SafeHandles;
using System.Security.Cryptography;
using System.ComponentModel;

internal static class InstallationReadiness
{
    internal sealed record Finding(string Component, string Status);
    // Screening only. Anchor must be independently established before production use.
    internal static Finding Screen(SafeFileHandle anchor, IReadOnlyList<string> names)
    {
        var retained = new List<SafeFileHandle>();
        string component = "Anchor";
        try
        {
            if (names.Count is < 1 or > 16) return new(component, "InvalidChain");
            if (!StoragePreflight.AncestorDescriptor(HandleSecurity.Read(anchor)))
                return new(component, "UnsafeAcl");
            var parent = anchor;
            for (int i = 0; i < names.Count; i++)
            {
                component = names[i];
                var child = RelativeDirectory.Open(parent, component);
                retained.Add(child);
                if (BoundaryFixture.InspectDirectory(child).Volume != BoundaryFixture.InspectDirectory(parent).Volume)
                    return new(component, "VolumeMismatch");
                var descriptor = HandleSecurity.Read(child);
                if (!(i == names.Count - 1 ? StorageInspection.InspectDescriptor(descriptor) :
                    StoragePreflight.AncestorDescriptor(descriptor)))
                    return new(component, "UnsafeAcl");
                parent = child;
            }
            return new(component, "ScreenedOnly");
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException)
        { return new(component, "InspectionFailed"); }
        finally
        {
            for (int i = retained.Count - 1; i >= 0; i--) retained[i].Dispose();
        }
    }

    // Expected digest must originate outside the inspected installation.
    // This verifies bytes, not publisher identity or permission to execute.
    internal static bool MatchDigest(SafeFileHandle parent, string name, byte[] expected)
    {
        if (expected.Length != 32) return false;
        using var handle = RelativeDirectory.OpenFile(parent, name);
        var identity = BoundaryFixture.Inspect(handle);
        using var stream = new FileStream(handle, FileAccess.Read);
        if (stream.Length is < 1 or > 134217728) return false;
        var digest = SHA256.HashData(stream);
        return BoundaryFixture.Inspect(handle) == identity &&
            CryptographicOperations.FixedTimeEquals(digest, expected);
    }

    internal static void SelfTest()
    {
        var root = Directory.CreateTempSubdirectory("wac-installation-");
        var file = Path.Combine(root.FullName, "helper.fixture");
        var alias = Path.Combine(root.FullName, "alias.fixture");
        byte[] content = [1, 2, 3, 4];
        var expected = SHA256.HashData(content);
        try
        {
            File.WriteAllBytes(file, content);
            using var anchor = DirectoryBoundary.Open(root.FullName);
            if (Screen(anchor, ["Security"]).Status != "UnsafeAcl")
                throw new Exception("Untrusted installation anchor accepted");
            if (!MatchDigest(anchor, "helper.fixture", expected))
                throw new Exception("Matching fixture digest rejected");
            content[0] ^= 1;
            if (MatchDigest(anchor, "helper.fixture", SHA256.HashData(content)) ||
                MatchDigest(anchor, "helper.fixture", [1]))
                throw new Exception("Incorrect digest accepted");
            if (!BoundaryFixture.CreateHardLink(alias, file, IntPtr.Zero))
                throw new Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            bool rejected = false;
            try { MatchDigest(anchor, "helper.fixture", expected); }
            catch (IOException) { rejected = true; }
            if (!rejected) throw new Exception("Hard-linked executable fixture accepted");
        }
        finally { File.Delete(alias); File.Delete(file); root.Delete(); }
        Console.WriteLine("Installation screening and executable digest fixture checks passed");
    }
}

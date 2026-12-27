using Microsoft.Win32.SafeHandles;
using System.Security.Cryptography;
using System.ComponentModel;

internal static class InstallationReadiness
{
    internal sealed record Finding(string Component, string Status);
    internal sealed class DirectoryChain : IDisposable
    {
        private readonly List<SafeFileHandle> handles = [];
        internal SafeFileHandle Leaf => handles[^1];
        internal void Retain(SafeFileHandle handle) => handles.Add(handle);

        public void Dispose()
        {
            for (int i = handles.Count - 1; i >= 0; i--) handles[i].Dispose();
            handles.Clear();
        }
    }

    internal static Finding Screen(SafeFileHandle anchor, IReadOnlyList<string> names)
    {
        using var chain = new DirectoryChain();
        return Inspect(anchor, names, chain);
    }

    // The caller supplies an independently established anchor path.
    internal static DirectoryChain OpenProtectedChain(string anchorPath, IReadOnlyList<string> names)
    {
        var chain = new DirectoryChain();
        try
        {
            var anchor = DirectoryBoundary.Open(anchorPath);
            chain.Retain(anchor);
            var finding = Inspect(anchor, names, chain);
            if (finding.Status != "ScreenedOnly")
                throw new IOException($"Installation chain rejected at {finding.Component}: {finding.Status}");
            return chain;
        }
        catch
        {
            chain.Dispose();
            throw;
        }
    }

    private static Finding Inspect(SafeFileHandle anchor, IReadOnlyList<string> names, DirectoryChain chain)
    {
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
                chain.Retain(child);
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
    }

    // Expected digest must originate outside the inspected installation.
    // This verifies bytes, not publisher identity or permission to execute.
    internal static bool MatchDigest(SafeFileHandle parent, string name, byte[] expected)
    {
        if (expected.Length != 32) return false;
        using var handle = RelativeDirectory.OpenFile(parent, name);
        using var stream = new FileStream(handle, FileAccess.Read);
        return MatchDigest(stream, expected);
    }

    internal static bool MatchDigest(FileStream stream, byte[] expected)
    {
        if (expected.Length != 32) return false;
        var handle = stream.SafeFileHandle;
        var identity = BoundaryFixture.Inspect(handle);
        if (stream.Length is < 1 or > 134217728) return false;
        stream.Position = 0;
        var digest = SHA256.HashData(stream);
        stream.Position = 0;
        return BoundaryFixture.Inspect(handle) == identity &&
            CryptographicOperations.FixedTimeEquals(digest, expected);
    }

    internal static void SelfTest()
    {
        var root = Directory.CreateTempSubdirectory("wac-installation-");
        var file = Path.Combine(root.FullName, "helper.fixture");
        var alias = Path.Combine(root.FullName, "alias.fixture");
        var spaced = new DirectoryInfo(Path.Combine(root.FullName, "Windows AI Control"));
        byte[] content = [1, 2, 3, 4];
        var expected = SHA256.HashData(content);
        try
        {
            File.WriteAllBytes(file, content);
            spaced.Create();
            using var anchor = DirectoryBoundary.Open(root.FullName);
            using (var child = RelativeDirectory.Open(anchor, spaced.Name))
                BoundaryFixture.InspectDirectory(child);
            if (Screen(anchor, ["Security"]).Status != "UnsafeAcl")
                throw new Exception("Untrusted installation anchor accepted");
            try
            {
                using var unexpected = OpenProtectedChain(root.FullName, [spaced.Name]);
                throw new InvalidOperationException("Protected chain accepted an untrusted anchor");
            }
            catch (IOException) { }
            try
            {
                using var unexpected = RelativeDirectory.CreateProtectedDirectory(anchor, "unexpected");
                throw new InvalidOperationException("Provisioning accepted an untrusted parent");
            }
            catch (UnauthorizedAccessException) { }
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
        finally
        {
            File.Delete(alias);
            File.Delete(file);
            if (spaced.Exists) spaced.Delete();
            root.Delete();
        }
        Console.WriteLine("Installation screening and executable digest fixture checks passed");
    }
}

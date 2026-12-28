using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Text;
using System.Diagnostics;

internal static class ProtectedInstallation
{
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags,
        StringBuilder name, ref uint size);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder name, uint length, uint flags);

    internal static ProcessStartInfo VerifiedStartInfo(ReleaseTrust.VerifiedRelease release)
    {
        string path = VerifiedExecutablePath(release);
        var info = new ProcessStartInfo(path)
        {
            WorkingDirectory = Path.GetDirectoryName(path)!,
            UseShellExecute = false
        };
        // The self-contained helper starts without caller-supplied runtime hooks or search paths.
        info.Environment.Clear();
        info.Environment["SystemRoot"] = Directory.GetParent(Environment.SystemDirectory)!.FullName;
        return info;
    }

    internal static string VerifiedExecutablePath(ReleaseTrust.VerifiedRelease release)
    {
        var pathBuffer = new StringBuilder(32768);
        var retained = release.Executable.SafeFileHandle;
        uint length = GetFinalPathNameByHandleW(retained, pathBuffer, (uint)pathBuffer.Capacity, 0);
        if (length == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        string extended = pathBuffer.ToString();
        if (length >= pathBuffer.Capacity || extended.Length < 8 || !extended.StartsWith(@"\\?\", StringComparison.Ordinal) ||
            !char.IsAsciiLetter(extended[4]) || extended[5] != ':' || extended[6] != '\\')
            throw new IOException("Verified executable is outside the supported local path layout");
        string path = extended[4..];
        if (!string.Equals(Path.GetFileName(path), ReleaseTrust.FileName, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Unexpected installed helper name");
        using var current = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (BoundaryFixture.Inspect(current) != BoundaryFixture.Inspect(retained))
            throw new UnauthorizedAccessException("The executable path no longer matches its verified handle");
        return path;
    }

    internal static void BindProcessImage(SafeProcessHandle process, SafeFileHandle verifiedExecutable)
    {
        var name = new StringBuilder(32768);
        uint length = (uint)name.Capacity;
        if (!QueryFullProcessImageNameW(process, 0, name, ref length))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        string path = name.ToString();
        if (!Path.IsPathFullyQualified(path)) throw new IOException("Launched process did not resolve to a file");
        using var image = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (BoundaryFixture.Inspect(image) != BoundaryFixture.Inspect(verifiedExecutable))
            throw new UnauthorizedAccessException("The launched image differs from the retained verified executable");
    }
    internal static FileStream OpenVerifiedExecutable(SafeFileHandle directory, byte[] expectedDigest, bool executable = false)
    {
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(directory), executable))
            throw new UnauthorizedAccessException("Unsafe executable directory permissions");
        if (!RelativeDirectory.ContainsOnly(directory, ReleaseTrust.FileName))
            throw new IOException("Unexpected executable directory inventory");
        var handle = RelativeDirectory.OpenFile(directory, ReleaseTrust.FileName);
        FileStream? stream = null;
        try
        {
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle, true), executable))
                throw new UnauthorizedAccessException("Unsafe executable permissions");
            stream = new FileStream(handle, FileAccess.Read);
            if (!InstallationReadiness.MatchDigest(stream, expectedDigest))
                throw new IOException("Executable digest mismatch");
            return stream;
        }
        catch
        {
            stream?.Dispose();
            handle.Dispose();
            throw;
        }
    }

    // Disposable acceptance only. Never installs or executes a supplied binary.
    internal static void SelfTest()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Elevated disposable runner required");
        var root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "wac-install-" + Guid.NewGuid().ToString("N")));
        if (root.Exists) throw new IOException("Fixture exists");
        var acl = new DirectorySecurity();
        acl.SetSecurityDescriptorSddlForm(InstallationLocations.StorageSddl);
        root.Create(acl);
        const string product = "Windows AI Control";
        const string intermediateName = "Program Files";
        var intermediate = new DirectoryInfo(Path.Combine(root.FullName, intermediateName));
        var install = new DirectoryInfo(Path.Combine(intermediate.FullName, product));
        string file = Path.Combine(install.FullName, ReleaseTrust.FileName);
        string extra = Path.Combine(install.FullName, "unexpected.dll");
        string releaseRecord = Path.Combine(root.FullName, ReleaseTrust.AcceptedReleaseFile);
        try
        {
            byte[] content = [1, 2, 3, 4];
            using (var anchor = DirectoryBoundary.Open(root.FullName))
            using (var parent = RelativeDirectory.CreateProtectedDirectory(anchor, intermediateName))
            using (var directory = RelativeDirectory.CreateProtectedDirectory(parent, product))
            {
                using (var handle = RelativeDirectory.CreateProtectedFile(directory, ReleaseTrust.FileName))
                using (var stream = new FileStream(handle, FileAccess.Write))
                {
                    stream.Write(content);
                    stream.Flush(true);
                }
                ExpectRejection<IOException>(() => RelativeDirectory.CreateProtectedDirectory(parent, product).Dispose());
                ExpectRejection<IOException>(() => RelativeDirectory.CreateProtectedFile(directory, ReleaseTrust.FileName).Dispose());
            }
            var security = new FileSecurity();
            byte[] digest = SHA256.HashData(content);
            using var signer = RSA.Create(3072);
            byte[] pin = ReleaseTrust.KeyId(signer);
            var (manifest, signature) = ReleaseTrust.SignFixture(signer, 2, digest);
            string[] directories = [intermediateName, product];
            using (var storage = DirectoryBoundary.Open(root.FullName))
            {
                ExpectRejection<InvalidDataException>(() => ReleaseTrust.RecordInitialRelease(storage, root.FullName,
                    directories, manifest, signature, signer, pin, 2, digest, new PublisherTrust.Pin(new byte[32])));
                var conflicting = ReleaseTrust.SignFixture(signer, 2, new byte[32]);
                ExpectRejection<InvalidDataException>(() => ReleaseTrust.RecordInitialRelease(storage, root.FullName,
                    directories, conflicting.Payload, conflicting.Signature, signer, pin, 2, digest,
                    new PublisherTrust.Pin(new byte[32])));
                ReleaseTrust.RecordInitialReleaseFixture(storage, root.FullName, directories, manifest, signature, signer,
                    pin, 2, digest);
                ExpectRejection<IOException>(() =>
                    ReleaseTrust.RecordInitialReleaseFixture(storage, root.FullName, directories, manifest, signature,
                        signer, pin, 2, digest));
            }
            using (var storage = DirectoryBoundary.Open(root.FullName))
            {
                ExpectRejection<InvalidDataException>(() => ReleaseTrust.OpenRecordedReleaseFixture(
                    storage, root.FullName, directories, signer, new byte[32], 2, digest).Dispose());
                ExpectRejection<InvalidDataException>(() => ReleaseTrust.OpenRecordedReleaseFixture(
                    storage, root.FullName, directories, signer, pin, 3, digest).Dispose());
            }
            ReleaseTrust.VerifiedRelease OpenRelease()
            {
                using var storage = DirectoryBoundary.Open(root.FullName);
                return ReleaseTrust.OpenRecordedReleaseFixture(storage, root.FullName, directories, signer, pin, 2, digest);
            }
            using (var verified = OpenRelease())
            {
                if (verified.Executable.ReadByte() != content[0])
                    throw new IOException("Verified executable stream was not reset");
                ExpectRejection<IOException>(() => File.Move(file, file + ".moved"));
                ExpectRejection<IOException>(() => Directory.Move(intermediate.FullName, intermediate.FullName + ".moved"));
            }
            Directory.Move(intermediate.FullName, intermediate.FullName + ".moved");
            Directory.Move(intermediate.FullName + ".moved", intermediate.FullName);
            File.WriteAllBytes(extra, content);
            ExpectRejection<IOException>(() => OpenRelease().Dispose());
            File.Delete(extra);
            File.WriteAllBytes(file, [5, 6, 7, 8]);
            ExpectRejection<IOException>(() => OpenRelease().Dispose());
            File.WriteAllBytes(file, content);
            security.SetSecurityDescriptorSddlForm("O:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;BU)");
            new FileInfo(file).SetAccessControl(security);
            ExpectRejection<UnauthorizedAccessException>(() => OpenRelease().Dispose());
            File.WriteAllBytes(releaseRecord, [1]);
            ExpectRejection<InvalidDataException>(() => OpenRelease().Dispose());
            ReleaseTrust.InstalledReleaseFixture(root);
        }
        finally
        {
            if (Directory.Exists(intermediate.FullName + ".moved"))
                Directory.Move(intermediate.FullName + ".moved", intermediate.FullName);
            if (install.Exists)
            {
                File.Delete(file);
                File.Delete(file + ".moved");
                File.Delete(extra);
                install.Delete();
            }
            if (intermediate.Exists) intermediate.Delete();
            File.Delete(releaseRecord);
            root.Delete(false);
        }
        Console.WriteLine("Protected installation and executable ACL acceptance passed");
    }

    private static void ExpectRejection<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Unsafe executable operation succeeded");
    }
}

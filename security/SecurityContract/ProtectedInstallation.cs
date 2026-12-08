using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

internal static class ProtectedInstallation
{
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
        string file = Path.Combine(root.FullName, ReleaseTrust.FileName);
        try
        {
            using var directory = DirectoryBoundary.Open(root.FullName);
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(directory)))
                throw new IOException("Installation directory rejected");
            byte[] content = [1, 2, 3, 4];
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(content); stream.Flush(true); }
            var security = new FileSecurity();
            security.SetSecurityDescriptorSddlForm("O:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)");
            new FileInfo(file).SetAccessControl(security);
            using (var opened = RelativeDirectory.OpenFile(directory, ReleaseTrust.FileName))
            {
                if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(opened, true)))
                    throw new IOException("Protected executable ACL rejected");
            }
            if (!ReleaseTrust.InventoryFixture(root) ||
                !InstallationReadiness.MatchDigest(directory, ReleaseTrust.FileName, SHA256.HashData(content)))
                throw new IOException("Installation inventory or digest rejected");
            security.SetSecurityDescriptorSddlForm("O:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;BU)");
            new FileInfo(file).SetAccessControl(security);
            using (var opened = RelativeDirectory.OpenFile(directory, ReleaseTrust.FileName))
                if (StorageInspection.InspectDescriptor(HandleSecurity.Read(opened, true)))
                    throw new IOException("Writable executable accepted");
        }
        finally { File.Delete(file); root.Delete(false); }
        Console.WriteLine("Protected installation and executable ACL acceptance passed");
    }
}

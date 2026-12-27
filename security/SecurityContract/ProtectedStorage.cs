using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

internal static class ProtectedStorage
{
    internal const string TransactionLockFile = "transaction.lock";

    internal static SafeFileHandle AcquireTransactionLock(SafeFileHandle storage)
    {
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(storage)))
            throw new UnauthorizedAccessException("Transaction lock directory is outside protected storage");
        var gate = RelativeDirectory.OpenFile(storage, TransactionLockFile, exclusive: true);
        try
        {
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(gate, file: true)) ||
                RandomAccess.GetLength(gate) != 0)
                throw new UnauthorizedAccessException("Invalid protected transaction lock");
            return gate;
        }
        catch { gate.Dispose(); throw; }
    }

    // Explicit CI-only acceptance command. No production paths or caller paths.
    internal static void SelfTest()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Protected storage acceptance requires an elevated disposable runner");
        var root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "wac-protected-" + Guid.NewGuid().ToString("N")));
        if (root.Exists) throw new IOException("Fixture exists");
        var acl = new DirectorySecurity();
        acl.SetSecurityDescriptorSddlForm(InstallationLocations.StorageSddl);
        root.Create(acl);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            using var handle = DirectoryBoundary.Open(root.FullName);
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle)))
                throw new IOException("Protected fixture ACL rejected");
            string file = Path.Combine(root.FullName, "key.bin");
            byte[] encrypted = ProtectedData.Protect(key, null, DataProtectionScope.LocalMachine);
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(encrypted);
                stream.Flush(true);
            }
            using var opened = RelativeDirectory.OpenFile(handle, "key.bin");
            using var input = new FileStream(opened, FileAccess.Read);
            if (input.Length is < 1 or > 16384) throw new IOException("Invalid key size");
            byte[] data = new byte[(int)input.Length];
            input.ReadExactly(data);
            byte[] recovered = ProtectedData.Unprotect(data, null, DataProtectionScope.LocalMachine);
            try
            {
                if (!CryptographicOperations.FixedTimeEquals(key, recovered))
                    throw new Exception("Protected key round trip failed");
            }
            finally { CryptographicOperations.ZeroMemory(recovered); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            File.Delete(Path.Combine(root.FullName, "key.bin"));
            root.Delete(false);
        }
        Console.WriteLine("Administrator-only storage ACL and machine DPAPI key acceptance passed");
    }
}

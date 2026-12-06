using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Runtime.Versioning;

internal static class StorageInspection
{
    private const string SystemSid = "S-1-5-18";
    private const string AdminSid = "S-1-5-32-544";
    internal static bool Trusted(string sid) => sid is SystemSid or AdminSid;
    // Conservative leaf ACL screening only. Not a path or privilege boundary.
    internal static bool AcceptRule(string sid, int rights, bool allow)
    {
        if (!allow) return false;
        // Permit untrusted principals no more than read/execute/synchronize.
        const int readMask = (int)(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize);
        return Trusted(sid) || (rights & ~readMask) == 0;
    }
    [SupportedOSPlatform("windows")]
    internal static bool InspectLeaf(DirectoryInfo directory)
    {
        if (!directory.Exists || (directory.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        var acl = directory.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
        if (!acl.AreAccessRulesProtected || !acl.AreAccessRulesCanonical) return false;
        if (acl.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || !Trusted(owner.Value)) return false;
        foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            if (!AcceptRule(rule.IdentityReference.Value, (int)rule.FileSystemRights, rule.AccessControlType == AccessControlType.Allow))
                return false;
        return true;
    }
    internal static void SelfTest()
    {
        if (!Trusted(AdminSid) || !Trusted(SystemSid) || Trusted("S-1-5-32-545")) throw new Exception("Owner classification failed");
        if (!AcceptRule(AdminSid, (int)FileSystemRights.FullControl, true) ||
            !AcceptRule("S-1-5-32-545", (int)FileSystemRights.ReadAndExecute, true) ||
            AcceptRule("S-1-5-32-545", (int)FileSystemRights.Write, true) ||
            AcceptRule("S-1-5-32-545", (int)FileSystemRights.ChangePermissions, true) ||
            AcceptRule(AdminSid, (int)FileSystemRights.Read, false)) throw new Exception("ACL rule classification failed");
        if (OperatingSystem.IsWindows())
        {
            var fixture = Directory.CreateTempSubdirectory("wac-security-");
            try
            {
                if (InspectLeaf(fixture)) throw new Exception("Ordinary inherited fixture accepted");
            }
            finally { fixture.Delete(); }
        }
        Console.WriteLine("Storage inspection fixture checks passed");
    }
}
internal static class KeyIdentity
{
    // Public identifier for an ephemeral 256-bit random key; not key storage.
    internal static string Identify(byte[] key)
    {
        if (key.Length != 32) throw new FormatException("Invalid key size");
        return Convert.ToHexString(SHA256.HashData(key));
    }
    internal static void SelfTest()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var other = (byte[])key.Clone();
        try
        {
            var id = Identify(key);
            if (id.Length != 64 || id != Identify(other)) throw new Exception("Key identity mismatch");
            other[0] ^= 1;
            if (id == Identify(other)) throw new Exception("Wrong key identity accepted");
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(other); }
        Console.WriteLine("Ephemeral key identity checks passed");
    }
}
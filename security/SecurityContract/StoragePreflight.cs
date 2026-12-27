using System.Security.AccessControl;
using System.Security.Principal;

internal static class StoragePreflight
{
    private const string TrustedInstaller = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
    internal sealed record Finding(string Path, string Status);
    // Deliberately conservative: require trusted owner and no untrusted write/delete rights.
    internal static bool AncestorDescriptor(RawSecurityDescriptor descriptor)
    {
        if (descriptor.Owner is null || !StorageInspection.Trusted(descriptor.Owner.Value) ||
            (descriptor.ControlFlags & ControlFlags.DiscretionaryAclPresent) == 0 ||
            descriptor.DiscretionaryAcl is not RawAcl acl || acl.Count == 0) return false;
        foreach (GenericAce ace in acl)
        {
            if (ace is not CommonAce rule || rule.IsCallback ||
                rule.AceQualifier != AceQualifier.AccessAllowed ||
                !StorageInspection.AcceptRule(rule.SecurityIdentifier.Value, rule.AccessMask, true))
                return false;
        }
        return true;
    }

    // Only for the OS-resolved, handle-verified volume root and Program Files.
    // The volume root may allow creating unrelated directories. The next
    // component must already exist and pass its own owner and ACL checks.
    internal static bool WindowsExecutableAncestor(RawSecurityDescriptor descriptor, bool volumeRoot)
    {
        static bool WindowsMaintainer(string sid) => StorageInspection.Trusted(sid) || sid == TrustedInstaller;
        if (descriptor.Owner is null || !WindowsMaintainer(descriptor.Owner.Value) ||
            (descriptor.ControlFlags & ControlFlags.DiscretionaryAclPresent) == 0 ||
            descriptor.DiscretionaryAcl is not RawAcl { Count: > 0 } acl)
            return false;
        const int addSubdirectory = 4;
        foreach (GenericAce ace in acl)
        {
            if (ace is not CommonAce rule || rule.IsCallback || rule.AceQualifier != AceQualifier.AccessAllowed)
                return false;
            if ((rule.AceFlags & AceFlags.InheritOnly) != 0 || WindowsMaintainer(rule.SecurityIdentifier.Value))
                continue;
            int rights = volumeRoot ? rule.AccessMask & ~addSubdirectory : rule.AccessMask;
            if (!StorageInspection.AcceptRule(rule.SecurityIdentifier.Value, rights, allow: true))
                return false;
        }
        return true;
    }
    internal static Finding[] Inspect(DirectoryInfo leaf)
    {
        var findings = new List<Finding>();
        for (DirectoryInfo? current = leaf; current != null; current = current.Parent)
        {
            string status;
            try
            {
                if (!current.Exists) status = "Missing";
                else if ((current.Attributes & FileAttributes.ReparsePoint) != 0) status = "Redirected";
                else
                {
                    var acl = current.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
                    status = acl.AreAccessRulesCanonical && (current.FullName == leaf.FullName
                        ? StorageInspection.InspectLeaf(current)
                        : AncestorDescriptor(new RawSecurityDescriptor(acl.GetSecurityDescriptorBinaryForm(), 0)))
                        ? "Screened" : "UnsafeAcl";
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            { status = "InspectionFailed"; }
            findings.Add(new(current.FullName, status));
            if (status != "Screened") break;
        }
        return findings.ToArray();
    }
    internal static void SelfTest()
    {
        if (!AncestorDescriptor(new RawSecurityDescriptor("O:SYD:(A;;FA;;;SY)(A;;FR;;;BU)")) ||
            AncestorDescriptor(new RawSecurityDescriptor("O:SYD:(A;;FA;;;SY)(A;;DC;;;BU)")) ||
            AncestorDescriptor(new RawSecurityDescriptor("O:BUD:(A;;FA;;;SY)")))
            throw new Exception("Ancestor ACL classification failed");
        var windowsRoot = new RawSecurityDescriptor($"O:{TrustedInstaller}D:(A;;FA;;;BA)(A;;LC;;;AU)(A;OICIIO;GA;;;CO)");
        if (!WindowsExecutableAncestor(windowsRoot, true) || WindowsExecutableAncestor(windowsRoot, false) ||
            WindowsExecutableAncestor(new($"O:{TrustedInstaller}D:(A;;FA;;;BA)(A;;0x40;;;BU)"), true) ||
            WindowsExecutableAncestor(new("O:BUD:(A;;FA;;;BA)"), true))
            throw new InvalidOperationException("Unexpected Windows executable ancestor ACL decision");
        var root = Directory.CreateTempSubdirectory("wac-preflight-");
        try
        {
            if (Inspect(root)[0].Status == "Screened") throw new Exception("Ordinary user storage accepted");
            if (Inspect(new DirectoryInfo(Path.Combine(root.FullName, "missing")))[0].Status != "Missing")
                throw new Exception("Missing storage accepted");
        }
        finally { root.Delete(); }
        Console.WriteLine("Conservative storage preflight fixture checks passed");
    }
}

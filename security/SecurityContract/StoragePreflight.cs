using System.Security.AccessControl;
using System.Security.Principal;

internal static class StoragePreflight
{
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

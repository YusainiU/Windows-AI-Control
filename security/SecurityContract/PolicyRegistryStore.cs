using Microsoft.Win32;

internal sealed class PolicyRegistryStore(RegistryKey root)
{
    internal int? Read(string id)
    {
        var target = HelperPlan.Resolve(id);
        using var key = root.OpenSubKey(target.Subkey, writable: false);
        var value = ReadOnlyRegistry.ReadValue(key, target);
        return value.Status switch
        {
            "Absent" or "Matches" or "Differs" => value.Value,
            _ => throw new InvalidOperationException("The policy is not a DWORD")
        };
    }

    // The coordinator holds the protected lock and has committed intent. The caller also
    // verifies the result. This final typed check cannot lock out external registry writers.
    internal bool CompareAndWrite(string id, int? expected, int? value)
    {
        var target = HelperPlan.Resolve(id);
        using var key = root.OpenSubKey(target.Subkey, writable: true) ??
            (expected is null && value.HasValue ? root.CreateSubKey(target.Subkey, writable: true) : null);
        if (key is null) return expected is null && value is null;
        var current = ReadOnlyRegistry.ReadValue(key, target);
        if (current.Status == "UnsupportedType" || current.Value != expected)
            return false;
        if (current.Value == value) return true;
        if (value is int dword) key.SetValue(target.Name, dword, RegistryValueKind.DWord);
        else key.DeleteValue(target.Name, throwOnMissingValue: false);
        key.Flush();
        return true;
    }
}

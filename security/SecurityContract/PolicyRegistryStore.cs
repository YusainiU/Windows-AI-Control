using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;

internal sealed class PolicyRegistryStore(RegistryKey root)
{
    [DllImport("advapi32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int RegFlushKey(SafeRegistryHandle key);

    internal ReadOnlyRegistry.Observation Observe(string id)
    {
        var target = HelperPlan.Resolve(id);
        using var key = root.OpenSubKey(target.Subkey, writable: false);
        return ReadOnlyRegistry.ReadValue(key, target);
    }

    internal int? Read(string id)
    {
        var value = Observe(id);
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
        int status = RegFlushKey(key.Handle);
        if (status != 0) throw new Win32Exception(status, "The policy value could not be flushed");
        return true;
    }
}

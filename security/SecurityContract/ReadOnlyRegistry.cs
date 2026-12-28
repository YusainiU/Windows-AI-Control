using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;

internal static class ReadOnlyRegistry
{
    internal sealed record Observation(string PolicyId, string Status, int? Value);

    [DllImport("advapi32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int RegGetValueW(SafeRegistryHandle key, string? subkey, string name, uint flags,
        out uint type, out int data, ref uint size);

    internal static Observation ReadValue(RegistryKey? key, HelperPlan.Target target)
    {
        if (key is null) return new(target.Id, "Absent", null);
        const uint dwordOnly = 0x10;
        const int fileNotFound = 2, moreData = 234, unsupportedType = 1630;
        uint size = sizeof(int);
        int status = RegGetValueW(key.Handle, null, target.Name, dwordOnly, out uint type, out int value, ref size);
        return status switch
        {
            0 when type == (uint)RegistryValueKind.DWord && size == sizeof(int) =>
                new(target.Id, value == target.Value ? "Matches" : "Differs", value),
            fileNotFound => new(target.Id, "Absent", null),
            0 or unsupportedType or moreData => new(target.Id, "UnsupportedType", null),
            _ => throw new Win32Exception(status)
        };
    }
    internal static Observation Read(HelperPlan.Target target)
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hive.OpenSubKey(target.Subkey, writable: false);
            return ReadValue(key, target);
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException or System.Security.SecurityException)
        { return new(target.Id, "Unknown", null); }
    }
    internal static byte[] Observe(byte[] request)
    {
        var ids = SecurityContract.ParsePreview(request);
        return JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Status = "ReadOnly",
            WriteAllowed = false, Observations = ids.Select(id => Read(HelperPlan.Resolve(id))).ToArray() });
    }
    internal static void SelfTest()
    {
        using var doc = JsonDocument.Parse(Observe(System.Text.Encoding.UTF8.GetBytes(
            """{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI","PaintCreator","PaintCocreator","PaintGenerativeFill"]}""")));
        if (doc.RootElement.GetProperty("WriteAllowed").GetBoolean() ||
            doc.RootElement.GetProperty("Observations").GetArrayLength() != 4)
            throw new Exception("Read-only observation failed");
        Console.WriteLine("Native read-only registry observation checks passed");
    }
}

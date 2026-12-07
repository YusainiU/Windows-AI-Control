using Microsoft.Win32;
using System.Text.Json;

internal static class ReadOnlyRegistry
{
    internal sealed record Observation(string PolicyId, string Status, int? Value);
    internal static Observation Read(HelperPlan.Target target)
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hive.OpenSubKey(target.Subkey, writable: false);
            if (key is null || !key.GetValueNames().Contains(target.Name, StringComparer.OrdinalIgnoreCase))
                return new(target.Id, "Absent", null);
            if (key.GetValueKind(target.Name) != RegistryValueKind.DWord ||
                key.GetValue(target.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not int value)
                return new(target.Id, "UnsupportedType", null);
            return new(target.Id, value == target.Value ? "Matches" : "Differs", value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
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

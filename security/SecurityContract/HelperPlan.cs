using System.Text;
using System.Text.Json;

internal static class HelperPlan
{
    internal sealed record Target(string Id, string Subkey, string Name, int Value);
    private const string Paint = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint";
    internal static Target Resolve(string id) => id switch
    {
        "NotepadAI" => new(id, @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1),
        "PaintCreator" => new(id, Paint, "DisableImageCreator", 1),
        "PaintCocreator" => new(id, Paint, "DisableCocreator", 1),
        "PaintGenerativeFill" => new(id, Paint, "DisableGenerativeFill", 1),
        _ => throw new FormatException("Unknown target")
    };
    internal static byte[] Preview(byte[] request) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        Schema = 1, Action = "Preview", WriteAllowed = false,
        Hive = "LocalMachine", View = "Registry64", Kind = "DWord",
        Targets = SecurityContract.ParsePreview(request).Select(Resolve).ToArray()
    });
    internal static void SelfTest()
    {
        using var doc = JsonDocument.Parse(Preview(Encoding.UTF8.GetBytes("""{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI","PaintCreator","PaintCocreator","PaintGenerativeFill"]}""")));
        var root = doc.RootElement;
        var targets = root.GetProperty("Targets");
        if (root.GetProperty("WriteAllowed").GetBoolean() || targets.GetArrayLength() != 4 ||
            targets[0].GetProperty("Name").GetString() != "DisableAIFeatures" ||
            targets[1].GetProperty("Name").GetString() != "DisableImageCreator" ||
            targets[2].GetProperty("Name").GetString() != "DisableCocreator" ||
            targets[3].GetProperty("Name").GetString() != "DisableGenerativeFill")
            throw new Exception("Compiled preview mapping failed");
        foreach (var target in targets.EnumerateArray())
            if (target.GetProperty("Value").GetInt32() != 1) throw new Exception("Unexpected target value");
        Console.WriteLine("Compiled helper preview allowlist checks passed");
    }
}

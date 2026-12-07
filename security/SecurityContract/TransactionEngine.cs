using System.Text.Json;

internal static class TransactionEngine
{
    internal sealed record Row(string PolicyId, string Status, int? Before, int Desired);
    internal static Row Prepare(ReadOnlyRegistry.Observation observed, int desired)
    {
        string status = observed.Status switch
        {
            "Matches" when observed.Value == desired => "NoChange",
            "Differs" when observed.Value.HasValue && observed.Value != desired => "WouldSet",
            "Absent" when observed.Value is null => "WouldCreate",
            _ => "Blocked"
        };
        return new(observed.PolicyId, status, observed.Value, desired);
    }
    internal static byte[] Plan(byte[] request)
    {
        var rows = SecurityContract.ParsePreview(request).Select(id =>
        {
            var target = HelperPlan.Resolve(id);
            return Prepare(ReadOnlyRegistry.Read(target), target.Value);
        }).ToArray();
        return JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Status = "PreviewOnly",
            WriteAllowed = false, Rows = rows });
    }
    // Pure compare-and-recover decisions. No registry mutation backend.
    internal static string Recover(Row row, ReadOnlyRegistry.Observation current)
    {
        if (row.PolicyId != current.PolicyId || row.Status is not ("WouldSet" or "WouldCreate") ||
            current.Status is not ("Matches" or "Differs" or "Absent") ||
            (current.Status == "Absent") != (current.Value is null))
            return "Blocked";
        if (current.Value == row.Before) return "OriginalObserved";
        if (current.Value != row.Desired) return "Conflict";
        return row.Before.HasValue ? "WouldRestore" : "WouldDeleteValue";
    }
    internal static void SelfTest()
    {
        const string id = "NotepadAI";
        var row = Prepare(new(id, "Differs", 0), 1);
        if (row.Status != "WouldSet" || Recover(row, new(id, "Matches", 1)) != "WouldRestore" ||
            Recover(row, new(id, "Differs", 0)) != "OriginalObserved" ||
            Recover(row, new(id, "Differs", 2)) != "Conflict" ||
            Recover(row, new("PaintCreator", "Matches", 1)) != "Blocked")
            throw new Exception("Transaction recovery decision failed");
        var absent = Prepare(new(id, "Absent", null), 1);
        if (absent.Status != "WouldCreate" || Recover(absent, new(id, "Matches", 1)) != "WouldDeleteValue" ||
            Prepare(new(id, "Unknown", null), 1).Status != "Blocked" ||
            Prepare(new(id, "Matches", 1), 1).Status != "NoChange")
            throw new Exception("Transaction preparation failed");
        using var doc = JsonDocument.Parse(Plan(System.Text.Encoding.UTF8.GetBytes(
            """{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"]}""")));
        if (doc.RootElement.GetProperty("WriteAllowed").GetBoolean() ||
            doc.RootElement.GetProperty("Rows").GetArrayLength() != 1)
            throw new Exception("Transaction plan failed");
        Console.WriteLine("Native transaction planning and rollback decision checks passed");
    }
}

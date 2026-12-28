using System.Text.Json;
using System.Security.Cryptography;
using System.Security.Principal;

internal static class JournalContract
{
    private static void Fields(JsonElement e, params string[] names)
    {
        if (e.ValueKind != JsonValueKind.Object) throw new FormatException("Object required");
        var remaining = new HashSet<string>(names, StringComparer.Ordinal);
        foreach (var property in e.EnumerateObject())
            if (!remaining.Remove(property.Name)) throw new FormatException("Unknown or duplicate field");
        if (remaining.Count != 0) throw new FormatException("Missing field");
    }
    private static string Str(JsonElement e) =>
        e.ValueKind == JsonValueKind.String ? e.GetString()! : throw new FormatException("String required");
    internal static void Validate(byte[] payload, Guid expected)
    {
        if (payload.Length is 0 or > 65536 || expected == Guid.Empty) throw new FormatException("Invalid journal");
        using var doc = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 8 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Schema", out var schema) ||
            schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out int n) || n is not (1 or 2 or 3))
            throw new FormatException("Invalid journal schema");
        if (n == 1) Fields(root, "Schema", "Id", "SimulationOnly", "Rows");
        else
        {
            if (n == 2) Fields(root, "Schema", "Id", "SimulationOnly", "Rows", "OwnerSid");
            else Fields(root, "Schema", "Id", "SimulationOnly", "Rows", "OwnerSid", "RecoveryPoint");
            var sid = Str(root.GetProperty("OwnerSid"));
            try
            {
                if (sid.Length > 184 || new SecurityIdentifier(sid).Value != sid)
                    throw new FormatException("Invalid journal owner");
            }
            catch (ArgumentException ex) { throw new FormatException("Invalid journal owner", ex); }
        }
        var mode = root.GetProperty("SimulationOnly").ValueKind;
        if (!Guid.TryParseExact(Str(root.GetProperty("Id")), "D", out var id) || id != expected ||
            (mode != JsonValueKind.True && (n != 3 || mode != JsonValueKind.False)))
            throw new FormatException("Invalid identity");
        if (n == 3)
            RestorePointPrerequisite.Validate(ReadPoint(root.GetProperty("RecoveryPoint")), expected);
        var rows = root.GetProperty("Rows");
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() is < 1 or > 4)
            throw new FormatException("Invalid rows");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        bool pending = false;
        foreach (var row in rows.EnumerateArray())
        {
            Fields(row, "PolicyId", "Before", "Phase");
            var policy = Str(row.GetProperty("PolicyId"));
            if (policy is not ("NotepadAI" or "PaintCreator" or "PaintCocreator" or "PaintGenerativeFill") || !seen.Add(policy))
                throw new FormatException("Invalid policy");
            var before = row.GetProperty("Before");
            Fields(before, "Exists", "Kind", "Value");
            var exists = before.GetProperty("Exists").ValueKind;
            var kind = before.GetProperty("Kind");
            var value = before.GetProperty("Value");
            int original = 0;
            if (exists == JsonValueKind.True)
            {
                if (Str(kind) != "DWord" || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out original))
                    throw new FormatException("Invalid DWORD");
            }
            else if (exists != JsonValueKind.False || kind.ValueKind != JsonValueKind.Null || value.ValueKind != JsonValueKind.Null)
                throw new FormatException("Invalid absent state");
            var phase = Str(row.GetProperty("Phase"));
            if (phase is not ("Prepared" or "IntentRecorded" or "Verified" or "NoChange" or
                              "RollbackIntent" or "Restored" or "RollbackConflict") ||
                (pending && phase != "Prepared") ||
                (phase == "NoChange" && (exists != JsonValueKind.True || original != 1)) ||
                (phase is ("IntentRecorded" or "Verified" or "RollbackIntent" or "Restored" or "RollbackConflict") &&
                 exists == JsonValueKind.True && original == 1))
                throw new FormatException("Invalid phase");
            if (phase is "Prepared" or "IntentRecorded") pending = true;
        }
    }

    internal static RestorePointPrerequisite.Point ReadPoint(JsonElement value)
    {
        Fields(value, "Sequence", "Description", "CreationTime");
        var sequence = value.GetProperty("Sequence");
        if (sequence.ValueKind != JsonValueKind.Number || !sequence.TryGetUInt32(out uint number))
            throw new FormatException("Invalid restore-point sequence");
        return new(number, Str(value.GetProperty("Description")), Str(value.GetProperty("CreationTime")));
    }
    // Domain separation prevents reuse of a preview authentication tag.
    private static byte[] TaggedPayload(byte[] payload) =>
        System.Text.Encoding.UTF8.GetBytes("WindowsAIControl:SimulationJournal:v1\0").Concat(payload).ToArray();
    internal static byte[] Seal(byte[] key, byte[] payload, Guid id)
    {
        Validate(payload, id);
        return JsonSerializer.SerializeToUtf8Bytes(new { Payload = Convert.ToBase64String(payload),
            Tag = Convert.ToBase64String(SecurityContract.Authenticate(key, TaggedPayload(payload))) });
    }
    internal static byte[] Open(byte[] key, byte[] envelope, Guid id)
    {
        if (envelope.Length is 0 or > 100000) throw new FormatException("Envelope size");
        using var doc = JsonDocument.Parse(envelope, new JsonDocumentOptions { MaxDepth = 4 });
        Fields(doc.RootElement, "Payload", "Tag");
        var payload = Convert.FromBase64String(Str(doc.RootElement.GetProperty("Payload")));
        var tag = Convert.FromBase64String(Str(doc.RootElement.GetProperty("Tag")));
        if (!SecurityContract.Verify(key, TaggedPayload(payload), tag)) throw new FormatException("Authentication failed");
        Validate(payload, id);
        return payload;
    }

    internal static bool AllRowsHavePhase(byte[] key, byte[] journal, Guid id, params string[] phases)
    {
        using var doc = JsonDocument.Parse(Open(key, journal, id));
        return doc.RootElement.GetProperty("Rows").EnumerateArray().All(
            row => phases.Contains(row.GetProperty("Phase").GetString(), StringComparer.Ordinal));
    }

    internal static bool IsSimulation(byte[] key, byte[] journal, Guid id)
    {
        using var doc = JsonDocument.Parse(Open(key, journal, id));
        return doc.RootElement.GetProperty("SimulationOnly").GetBoolean();
    }
    internal static void SelfTest()
    {
        var id = Guid.NewGuid();
        var key = RandomNumberGenerator.GetBytes(32);
        var wrong = RandomNumberGenerator.GetBytes(32);
        try
        {
            var json = JsonSerializer.Serialize(new { Schema = 1, Id = id, SimulationOnly = true,
                Rows = new[] { new { PolicyId = "NotepadAI", Before = new { Exists = false, Kind = (string?)null, Value = (int?)null }, Phase = "IntentRecorded" } } });
            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            var sealedBytes = Seal(key, bytes, id);
            if (!Open(key, sealedBytes, id).SequenceEqual(bytes)) throw new Exception("Round trip failed");
            Reject(() => Open(wrong, sealedBytes, id));
            Reject(() => Open(key, sealedBytes, Guid.NewGuid()));
            Reject(() => Seal(key, System.Text.Encoding.UTF8.GetBytes(json.Replace("\"Schema\":1", "\"Schema\":1,\"Schema\":1")), id));
            Reject(() => Seal(key, System.Text.Encoding.UTF8.GetBytes(json.Replace("IntentRecorded", "NoChange")), id));
            Reject(() => Seal(key, System.Text.Encoding.UTF8.GetBytes(json.Replace("NotepadAI", "Recall")), id));
            using var doc = JsonDocument.Parse(sealedBytes);
            var tag = Convert.FromBase64String(doc.RootElement.GetProperty("Tag").GetString()!);
            tag[0] ^= 1;
            var tampered = JsonSerializer.SerializeToUtf8Bytes(new { Payload = Convert.ToBase64String(bytes), Tag = Convert.ToBase64String(tag) });
            Reject(() => Open(key, tampered, id));
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(wrong); }
        Console.WriteLine("Authenticated simulation journal self-tests passed");
    }
    private static void Reject(Action action)
    {
        try { action(); } catch (FormatException) { return; } catch (JsonException) { return; }
        throw new Exception("Invalid journal accepted");
    }
}

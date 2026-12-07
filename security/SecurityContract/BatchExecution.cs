using System.Security.Cryptography;
using System.Text.Json;

internal static class BatchExecution
{
    // Deliberately isolated backend: no live registry writer is reachable.
    private sealed class Fixture
    {
        internal readonly Dictionary<string, int?> Values = new(StringComparer.Ordinal);
        internal int? Read(string id) => Values[id];
        internal void Write(string id, int? value) => Values[id] = value;
    }
    private sealed record Entry(string PolicyId, int? Before, string Phase);
    private sealed record Result(string Status, byte[] Journal, byte[] Checkpoint, CheckpointTrust.Anchor Anchor);
    private static Result Execute(Fixture store, string[] ids, byte[] key, int failAt = -1)
    {
        if (ids.Length is < 1 or > 4 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new FormatException("Invalid batch");
        foreach (var id in ids) HelperPlan.Resolve(id);
        var tx = Guid.NewGuid();
        var rows = ids.Select(id => new Entry(id, store.Read(id), "Prepared")).ToArray();
        long sequence = 0;
        Result Save(string status)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Id = tx, SimulationOnly = true,
                Rows = rows.Select(row => new { row.PolicyId, Before = new {
                    Exists = row.Before.HasValue, Kind = row.Before.HasValue ? "DWord" : null, Value = row.Before },
                    row.Phase }).ToArray() });
            var journal = JournalContract.Seal(key, payload, tx);
            var checkpoint = CheckpointTrust.Seal(key, tx, ++sequence, journal);
            var anchor = new CheckpointTrust.Anchor(tx, sequence, SHA256.HashData(journal), SHA256.HashData(key));
            if (CheckpointTrust.Inspect(key, anchor, journal, checkpoint) != "ConsistentOnly")
                throw new InvalidOperationException("Checkpoint failed");
            return new(status, journal, checkpoint, anchor);
        }
        var result = Save("Prepared");
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (store.Read(row.PolicyId) != row.Before) return Save("Conflict");
            if (row.Before == 1)
            {
                rows[i] = row with { Phase = "NoChange" };
                result = Save("Progress");
                continue;
            }
            rows[i] = row with { Phase = "IntentRecorded" };
            result = Save("IntentRecorded");
            if (i == failAt) return result;
            store.Write(row.PolicyId, 1);
            if (store.Read(row.PolicyId) != 1) return Save("RecoveryRequired");
            rows[i] = row with { Phase = "Verified" };
            result = Save("Progress");
        }
        return result with { Status = "Verified" };
    }
    private static string[] Recover(Fixture store, byte[] key, Result result, CheckpointTrust.Anchor trusted)
    {
        if (CheckpointTrust.Inspect(key, trusted, result.Journal, result.Checkpoint) != "ConsistentOnly")
            throw new InvalidOperationException("Untrusted recovery");
        using var doc = JsonDocument.Parse(JournalContract.Open(key, result.Journal, trusted.Transaction));
        var decisions = new List<string>();
        foreach (var row in doc.RootElement.GetProperty("Rows").EnumerateArray().Reverse())
        {
            string phase = row.GetProperty("Phase").GetString()!;
            if (phase is not ("Verified" or "IntentRecorded")) continue;
            string id = row.GetProperty("PolicyId").GetString()!;
            var original = row.GetProperty("Before").GetProperty("Value");
            int? before = original.ValueKind == JsonValueKind.Null ? null : original.GetInt32();
            int? current = store.Read(id);
            if (current == before) { decisions.Add("OriginalObserved"); continue; }
            if (current != 1) { decisions.Add("Conflict"); continue; }
            store.Write(id, before);
            decisions.Add(store.Read(id) == before ? "Restored" : "RecoveryRequired");
        }
        return decisions.ToArray();
    }
    internal static void SelfTest()
    {
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            string[] ids = ["NotepadAI", "PaintCreator", "PaintCocreator"];
            Fixture New() {
                var f = new Fixture();
                f.Values[ids[0]] = 0; f.Values[ids[1]] = null; f.Values[ids[2]] = 1;
                return f;
            }
            var store = New();
            var done = Execute(store, ids, key);
            if (done.Status != "Verified" || ids.Any(id => store.Read(id) != 1))
                throw new Exception("Batch execution failed");
            if (!Recover(store, key, done, done.Anchor).SequenceEqual(new[] { "Restored", "Restored" }) ||
                store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null || store.Read(ids[2]) != 1)
                throw new Exception("Batch rollback failed");
            store = New();
            var interrupted = Execute(store, ids, key, 1);
            if (interrupted.Status != "IntentRecorded" ||
                !Recover(store, key, interrupted, interrupted.Anchor).SequenceEqual(new[] { "OriginalObserved", "Restored" }))
                throw new Exception("Interrupted recovery failed");
            store = New();
            done = Execute(store, ids, key);
            store.Write(ids[0], 2);
            if (!Recover(store, key, done, done.Anchor).Contains("Conflict") || store.Read(ids[0]) != 2)
                throw new Exception("Conflict overwritten");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        Console.WriteLine("Authenticated multi-policy execution and reverse recovery fixture checks passed");
    }
}

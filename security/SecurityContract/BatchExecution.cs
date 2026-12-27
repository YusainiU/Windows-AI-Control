using System.Security.Cryptography;
using System.Text.Json;

internal static class BatchExecution
{
    // Deliberately isolated backend: no live registry writer is reachable.
    private interface IStore
    {
        int? Read(string id);
        void Write(string id, int? value);
    }
    private sealed class Fixture : IStore
    {
        internal readonly Dictionary<string, int?> Values = new(StringComparer.Ordinal);
        public int? Read(string id) => Values[id];
        public void Write(string id, int? value) => Values[id] = value;
    }
    private sealed record Entry(string PolicyId, int? Before, string Phase);
    private sealed record Result(string Status, byte[] Journal, byte[] Checkpoint, CheckpointTrust.Anchor Anchor);

    private static TransactionEngine.Row[] ReadPlan(IStore store, string[] ids) => ids.Select(id =>
    {
        var target = HelperPlan.Resolve(id);
        int? before = store.Read(id);
        string status = before is null ? "Absent" : before == target.Value ? "Matches" : "Differs";
        return TransactionEngine.Prepare(new(id, status, before), target.Value);
    }).ToArray();

    private static Result ExecuteApproved(IStore store, IReadOnlyList<TransactionEngine.Row> plan, byte[] key,
        int failAt = -1, Action<Result>? persist = null) =>
        Execute(store, plan.Select(row => new Entry(row.PolicyId, row.Before, "Prepared")).ToArray(), key,
            failAt, persist);
    private static Result Execute(IStore store, string[] ids, byte[] key, int failAt = -1, Action<Result>? persist = null)
    {
        if (ids.Length is < 1 or > 4 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new FormatException("Invalid batch");
        foreach (var id in ids) HelperPlan.Resolve(id);
        var rows = ids.Select(id => new Entry(id, store.Read(id), "Prepared")).ToArray();
        return Execute(store, rows, key, failAt, persist);
    }
    private static Result Execute(IStore store, Entry[] rows, byte[] key, int failAt = -1,
        Action<Result>? persist = null)
    {
        var tx = Guid.NewGuid();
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
            var record = new Result(status, journal, checkpoint, anchor);
            persist?.Invoke(record);
            return record;
        }
        if (rows.Any(row => store.Read(row.PolicyId) != row.Before))
            return Save("Conflict");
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
    private static string[] Recover(IStore store, byte[] key, Result result, CheckpointTrust.Anchor trusted)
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
    // Real registry I/O, restricted to a newly created disposable HKCU test key.
    // No production policy paths are writable through this backend.
    private sealed class RegistryFixture : IStore, IDisposable
    {
        private readonly string path;
        private readonly bool owns;
        private readonly Microsoft.Win32.RegistryKey hive;
        private readonly Microsoft.Win32.RegistryKey key;
        internal RegistryFixture(Guid? fixtureId = null, bool reopen = false)
        {
            path = @"Software\WindowsAIControl-Test-" + (fixtureId ?? Guid.NewGuid()).ToString("N");
            owns = !reopen;
            hive = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.CurrentUser, Microsoft.Win32.RegistryView.Registry64);
            try
            {
                if (reopen)
                {
                    key = hive.OpenSubKey(path, true) ?? throw new IOException("Missing fixture");
                    return;
                }
                if (hive.OpenSubKey(path) is { } existing)
                {
                    existing.Dispose();
                    throw new InvalidOperationException("Fixture already exists");
                }
                key = hive.CreateSubKey(path, true) ?? throw new IOException("Fixture creation failed");
            }
            catch { hive.Dispose(); throw; }
        }
        public int? Read(string id)
        {
            HelperPlan.Resolve(id);
            if (!key.GetValueNames().Contains(id, StringComparer.OrdinalIgnoreCase)) return null;
            if (key.GetValueKind(id) != Microsoft.Win32.RegistryValueKind.DWord ||
                key.GetValue(id) is not int value) throw new InvalidOperationException("Unexpected registry type");
            return value;
        }
        public void Write(string id, int? value)
        {
            HelperPlan.Resolve(id);
            if (value.HasValue) key.SetValue(id, value.Value, Microsoft.Win32.RegistryValueKind.DWord);
            else key.DeleteValue(id, false);
            key.Flush();
        }
        public void Dispose()
        {
            key.Dispose();
            try { if (owns) hive.DeleteSubKey(path, true); }
            finally { hive.Dispose(); }
        }
    }
    // One atomic envelope avoids independently replacing journal and checkpoint.
    // The independently supplied anchor remains mandatory.
    private static void Persist(string root, Result result)
    {
        string pending = Path.Combine(root, "pending");
        using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, result);
            stream.Flush(true);
        }
        File.Move(pending, Path.Combine(root, "record"), true);
    }
    private static Result Reload(string root, byte[] key, CheckpointTrust.Anchor anchor)
    {
        using var stream = new FileStream(Path.Combine(root, "record"), FileMode.Open, FileAccess.Read, FileShare.None);
        BoundaryFixture.Inspect(stream.SafeFileHandle);
        if (stream.Length is < 1 or > 200000) throw new IOException("Invalid record size");
        var result = JsonSerializer.Deserialize<Result>(stream) ?? throw new FormatException("Missing record");
        if (CheckpointTrust.Inspect(key, anchor, result.Journal, result.Checkpoint) != "ConsistentOnly")
            throw new InvalidOperationException("Persistent record not trusted");
        return result with { Anchor = anchor };
    }
    // Integration acceptance only: protected directory and separate anchor file.
    // Child validates persisted state independently; it never writes registry values.
    internal static int ProtectedReadChild(string token)
    {
        if (!Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty) return 2;
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        if (!new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)) return 3;
        string root = Path.Combine(Path.GetTempPath(), "wac-protected-batch-" + id.ToString("N"));
        using var handle = DirectoryBoundary.Open(root);
        if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle))) return 4;
        byte[] Read(string name)
        {
            using var file = RelativeDirectory.OpenFile(handle, name);
            using var stream = new FileStream(file, FileAccess.Read);
            if (stream.Length is < 1 or > 200000) throw new IOException("Invalid protected record size");
            byte[] bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
        byte[] key = ProtectedData.Unprotect(Read("key.bin"), null, DataProtectionScope.LocalMachine);
        try
        {
            var anchor = JsonSerializer.Deserialize<CheckpointTrust.Anchor>(
                ProtectedData.Unprotect(Read("anchor.bin"), null, DataProtectionScope.LocalMachine));
            if (anchor is null) return 5;
            try { ProtectedStorage.ReadCheckpoint(handle, key, anchor); }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            { return 6; }
            return 0;
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static int RunProtectedReader(string token)
    {
        var info = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException()) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "SecurityContract.dll"));
        info.ArgumentList.Add("--protected-read-fixture");
        info.ArgumentList.Add(token);
        using var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException();
        if (!process.WaitForExit(30000)) { process.Kill(true); process.WaitForExit(); throw new TimeoutException(); }
        return process.ExitCode;
    }
    internal static void ProtectedRecoverySelfTest()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        if (!new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Elevated disposable runner required");
        var token = Guid.NewGuid().ToString("N");
        var root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "wac-protected-batch-" + token));
        if (root.Exists) throw new IOException("Fixture exists");
        var acl = new System.Security.AccessControl.DirectorySecurity();
        acl.SetSecurityDescriptorSddlForm(InstallationLocations.StorageSddl);
        root.Create(acl);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        var checkpointNames = new List<string>();
        void Save(string name, byte[] bytes)
        {
            string pending = Path.Combine(root.FullName, name + ".pending");
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes); stream.Flush(true); }
            File.Move(pending, Path.Combine(root.FullName, name), true);
        }
        try
        {
            using var handle = DirectoryBoundary.Open(root.FullName);
            if (!StorageInspection.InspectDescriptor(HandleSecurity.Read(handle)))
                throw new IOException("Protected directory rejected");
            byte[] Read(string name)
            {
                using var file = RelativeDirectory.OpenFile(handle, name);
                using var stream = new FileStream(file, FileAccess.Read);
                if (stream.Length is < 1 or > 200000) throw new IOException("Invalid protected record size");
                byte[] bytes = new byte[(int)stream.Length];
                stream.ReadExactly(bytes);
                return bytes;
            }
            Save("key.bin", ProtectedData.Protect(key, null, DataProtectionScope.LocalMachine));
            using var store = new RegistryFixture();
            string[] ids = ["NotepadAI", "PaintCreator"];
            store.Write(ids[0], 0);
            RelativeDirectory.CreateProtectedFile(handle, ProtectedStorage.TransactionLockFile).Dispose();
            var caller = new OperationConsent.Caller(
                new System.Security.Principal.SecurityIdentifier("S-1-5-21-1-2-3-1001"), 1, 10);
            Result? previous = null;
            Result? latest = null;
            new OperationConsent().Apply(caller, caller, () => ReadPlan(store, ids), _ => true,
                () => ProtectedStorage.AcquireTransactionLock(handle), plan =>
            {
                RelativeDirectory.Reject(() => ProtectedStorage.AcquireTransactionLock(handle));
                return ExecuteApproved(store, plan, key, 1, record =>
                {
                    checkpointNames.Add(ProtectedStorage.CheckpointName(record.Anchor));
                    ProtectedStorage.StageCheckpoint(handle, key, record.Anchor, record.Journal, record.Checkpoint);
                    if (latest is not null)
                    {
                        var beforeAdvance = ProtectedStorage.ReadCheckpoint(handle, key, latest.Anchor);
                        if (!beforeAdvance.Journal.SequenceEqual(latest.Journal))
                            throw new InvalidOperationException("Staging advanced the trusted checkpoint");
                    }
                    Save("anchor.bin", ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(record.Anchor), null, DataProtectionScope.LocalMachine));
                    previous = latest;
                    latest = record;
                });
            });
            using var recoveryLock = ProtectedStorage.AcquireTransactionLock(handle);
            if (previous is null || latest is null) throw new Exception("Missing transaction");
            if (RunProtectedReader(token) != 0) throw new Exception("Independent protected reader failed");
            CryptographicOperations.ZeroMemory(key);
            key = ProtectedData.Unprotect(Read("key.bin"), null, DataProtectionScope.LocalMachine);
            byte[] anchorBytes = ProtectedData.Unprotect(Read("anchor.bin"), null, DataProtectionScope.LocalMachine);
            var anchor = JsonSerializer.Deserialize<CheckpointTrust.Anchor>(anchorBytes) ?? throw new FormatException("Missing anchor");
            var persisted = ProtectedStorage.ReadCheckpoint(handle, key, anchor);
            var loaded = new Result(latest.Status, persisted.Journal, persisted.Checkpoint, anchor);
            if (!Recover(store, key, loaded, anchor).SequenceEqual(new[] { "OriginalObserved", "Restored" }) ||
                store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null)
                throw new Exception("Protected recovery failed");
            File.Copy(Path.Combine(root.FullName, ProtectedStorage.CheckpointName(previous.Anchor)),
                Path.Combine(root.FullName, ProtectedStorage.CheckpointName(anchor)), overwrite: true);
            bool rejected = false;
            try { ProtectedStorage.ReadCheckpoint(handle, key, anchor); }
            catch (InvalidDataException) { rejected = true; }
            if (!rejected || RunProtectedReader(token) != 6) throw new Exception("Protected stale record accepted");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            foreach (string name in new[] { "key.bin", "key.bin.pending", "anchor.bin", "anchor.bin.pending", "record", "pending",
                ProtectedStorage.TransactionLockFile })
                File.Delete(Path.Combine(root.FullName, name));
            foreach (string name in checkpointNames) File.Delete(Path.Combine(root.FullName, name));
            root.Delete(false);
        }
        Console.WriteLine("Protected key, checkpoint and registry recovery integration passed");
    }
    internal static void PersistentRegistrySelfTest()
    {
        string root = Path.Combine(Path.GetTempPath(), "wac-batch-" + Guid.NewGuid().ToString("N"));
        if (Directory.Exists(root)) throw new IOException("Fixture exists");
        Directory.CreateDirectory(root);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            using var store = new RegistryFixture();
            string[] ids = ["NotepadAI", "PaintCreator"];
            store.Write(ids[0], 0);
            Result? prior = null;
            Result? latest = null;
            var interrupted = Execute(store, ids, key, 1, record =>
            {
                Persist(root, record);
                prior = latest;
                latest = record;
            });
            if (latest is null || prior is null || interrupted.Status != "IntentRecorded")
                throw new Exception("Missing durable intent");
            var loaded = Reload(root, key, interrupted.Anchor);
            if (!Recover(store, key, loaded, interrupted.Anchor).SequenceEqual(new[] { "OriginalObserved", "Restored" }) ||
                store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null)
                throw new Exception("Persistent registry recovery failed");
            Persist(root, prior);
            bool rejected = false;
            try { Reload(root, key, interrupted.Anchor); }
            catch (InvalidOperationException) { rejected = true; }
            if (!rejected) throw new Exception("Stale persistent record accepted");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            File.Delete(Path.Combine(root, "pending"));
            File.Delete(Path.Combine(root, "record"));
            Directory.Delete(root);
        }
        Console.WriteLine("Persistent registry intent and recovery checks passed");
    }
    // Disposable CI writer. The parent owns the registry fixture and cleanup.
    internal static int RestartWriter(string token)
    {
        if (!Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty) return 2;
        string root = Path.Combine(Path.GetTempPath(), "wac-restart-" + token);
        using var store = new RegistryFixture(id, true);
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            using (var stream = new FileStream(Path.Combine(root, "key"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(ProtectedData.Protect(key, null, DataProtectionScope.CurrentUser));
                stream.Flush(true);
            }
            Execute(store, ["NotepadAI", "PaintCreator"], key, 1, record =>
            {
                Persist(root, record);
                string pending = Path.Combine(root, "anchor.pending");
                using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(record.Anchor), null, DataProtectionScope.CurrentUser));
                    stream.Flush(true);
                }
                File.Move(pending, Path.Combine(root, "anchor"), true);
            });
            return 0;
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    internal static void RestartSelfTest()
    {
        var id = Guid.NewGuid();
        string token = id.ToString("N");
        string root = Path.Combine(Path.GetTempPath(), "wac-restart-" + token);
        if (Directory.Exists(root)) throw new IOException("Fixture exists");
        Directory.CreateDirectory(root);
        try
        {
            using var store = new RegistryFixture(id);
            store.Write("NotepadAI", 0);
            var info = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException()) { UseShellExecute = false };
            if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "SecurityContract.dll"));
            info.ArgumentList.Add("--restart-writer-fixture");
            info.ArgumentList.Add(token);
            using (var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException())
            {
                if (!process.WaitForExit(30000)) { process.Kill(true); process.WaitForExit(); throw new TimeoutException(); }
                if (process.ExitCode != 0) throw new Exception("Fixture writer failed");
            }
            if (store.Read("NotepadAI") != 1 || store.Read("PaintCreator") is not null)
                throw new Exception("Unexpected interrupted registry state");
            byte[] key = ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(root, "key")), null, DataProtectionScope.CurrentUser);
            try
            {
                var anchor = JsonSerializer.Deserialize<CheckpointTrust.Anchor>(ProtectedData.Unprotect(
                    File.ReadAllBytes(Path.Combine(root, "anchor")), null, DataProtectionScope.CurrentUser)) ?? throw new FormatException("Missing anchor");
                var record = Reload(root, key, anchor);
                if (!Recover(store, key, record, anchor).SequenceEqual(new[] { "OriginalObserved", "Restored" }) ||
                    store.Read("NotepadAI") != 0 || store.Read("PaintCreator") is not null)
                    throw new Exception("Recovery after writer exit failed");
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        finally
        {
            foreach (string name in new[] { "key", "anchor", "anchor.pending", "record", "pending" })
                File.Delete(Path.Combine(root, name));
            Directory.Delete(root);
        }
        Console.WriteLine("Isolated registry recovery after writer exit passed");
    }
    internal static void RegistrySelfTest()
    {
        byte[] key = RandomNumberGenerator.GetBytes(32);
        try
        {
            using var store = new RegistryFixture();
            string[] ids = ["NotepadAI", "PaintCreator", "PaintCocreator", "PaintGenerativeFill"];
            store.Write(ids[0], 0);
            store.Write(ids[2], 1);
            var result = Execute(store, ids, key);
            if (result.Status != "Verified" || ids.Any(id => store.Read(id) != 1))
                throw new Exception("Registry fixture apply failed");
            store.Write(ids[3], 2);
            var recovery = Recover(store, key, result, result.Anchor);
            if (!recovery.SequenceEqual(new[] { "Conflict", "Restored", "Restored" }) ||
                store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null ||
                store.Read(ids[2]) != 1 || store.Read(ids[3]) != 2)
                throw new Exception("Registry fixture recovery failed");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        Console.WriteLine("Disposable HKCU registry execution and recovery checks passed");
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
            var caller = new OperationConsent.Caller(
                new System.Security.Principal.SecurityIdentifier("S-1-5-21-1-2-3-1001"), 1, 10);
            var done = new OperationConsent().Apply(caller, caller, () => ReadPlan(store, ids),
                plan => plan.Count == ids.Length, () => new MemoryStream(), plan => ExecuteApproved(store, plan, key));
            if (done.Status != "Verified" || ids.Any(id => store.Read(id) != 1))
                throw new Exception("Batch execution failed");
            if (!Recover(store, key, done, done.Anchor).SequenceEqual(new[] { "Restored", "Restored" }) ||
                store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null || store.Read(ids[2]) != 1)
                throw new Exception("Batch rollback failed");
            done = new OperationConsent().Apply(caller, caller, () => ReadPlan(store, ids),
                _ => true, () => new MemoryStream(), plan =>
            {
                store.Write(ids[1], 2);
                return ExecuteApproved(store, plan, key);
            });
            if (done.Status != "Conflict" || store.Read(ids[0]) != 0 || store.Read(ids[1]) != 2)
                throw new Exception("Execution replaced the approved original values");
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

using System.Security.Cryptography;
using System.Text.Json;

internal static class BatchExecution
{
    private const string RestartIntentCommitted = "Registry intent committed";
    // Deliberately isolated backend: no live registry writer is reachable.
    private interface IStore
    {
        int? Read(string id);
        bool CompareAndWrite(string id, int? expected, int? value);
    }
    private sealed class Fixture : IStore
    {
        internal readonly Dictionary<string, int?> Values = new(StringComparer.Ordinal);
        public int? Read(string id) => Values[id];
        public bool CompareAndWrite(string id, int? expected, int? value)
        {
            if (Read(id) != expected) return false;
            Values[id] = value;
            return true;
        }
    }
    private sealed record Entry(string PolicyId, int? Before, string Phase);
    private sealed record Result(string Status, byte[] Journal, byte[] Checkpoint, CheckpointTrust.Anchor Anchor);

    private static Result SealProgress(byte[] key, Guid transaction, long sequence, Entry[] rows, string status,
        string? ownerSid)
    {
        var entries = rows.Select(row => new { row.PolicyId, Before = new {
            Exists = row.Before.HasValue, Kind = row.Before.HasValue ? "DWord" : null, Value = row.Before },
            row.Phase }).ToArray();
        object record = ownerSid is null
            ? new { Schema = 1, Id = transaction, SimulationOnly = true, Rows = entries }
            : new { Schema = 2, Id = transaction, SimulationOnly = true, Rows = entries, OwnerSid = ownerSid };
        var payload = JsonSerializer.SerializeToUtf8Bytes(record);
        var journal = JournalContract.Seal(key, payload, transaction);
        var checkpoint = CheckpointTrust.Seal(key, transaction, sequence, journal);
        var anchor = new CheckpointTrust.Anchor(transaction, sequence, SHA256.HashData(journal), SHA256.HashData(key));
        return new Result(status, journal, checkpoint, anchor);
    }

    private static TransactionEngine.Row[] ReadPlan(IStore store, string[] ids) => ids.Select(id =>
    {
        var target = HelperPlan.Resolve(id);
        int? before = store.Read(id);
        string status = before is null ? "Absent" : before == target.Value ? "Matches" : "Differs";
        return TransactionEngine.Prepare(new(id, status, before), target.Value);
    }).ToArray();

    private static Result ExecuteApproved(IStore store, IReadOnlyList<TransactionEngine.Row> plan, byte[] key,
        int failAt = -1, Action<Result>? persist = null, string? ownerSid = null) =>
        Execute(store, plan.Select(row => new Entry(row.PolicyId, row.Before, "Prepared")).ToArray(), key,
            failAt, persist, ownerSid);
    private static Result Execute(IStore store, string[] ids, byte[] key, int failAt = -1, Action<Result>? persist = null)
    {
        if (ids.Length is < 1 or > 4 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new FormatException("Invalid batch");
        foreach (var id in ids) HelperPlan.Resolve(id);
        var rows = ids.Select(id => new Entry(id, store.Read(id), "Prepared")).ToArray();
        return Execute(store, rows, key, failAt, persist);
    }
    private static Result Execute(IStore store, Entry[] rows, byte[] key, int failAt = -1,
        Action<Result>? persist = null, string? ownerSid = null)
    {
        var tx = Guid.NewGuid();
        long sequence = 0;
        Result Save(string status)
        {
            var record = SealProgress(key, tx, ++sequence, rows, status, ownerSid);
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
            if (!store.CompareAndWrite(row.PolicyId, row.Before, 1))
            {
                rows[i] = row;
                return Save("Conflict");
            }
            if (store.Read(row.PolicyId) != 1) return Save("RecoveryRequired");
            rows[i] = row with { Phase = "Verified" };
            result = Save("Progress");
        }
        return result with { Status = "Verified" };
    }
    private static (Entry[] Rows, string? OwnerSid) ReadRecoveryRecord(byte[] key, Result result,
        CheckpointTrust.Anchor trusted)
    {
        if (CheckpointTrust.Inspect(key, trusted, result.Journal, result.Checkpoint) != "ConsistentOnly")
            throw new InvalidOperationException("Untrusted recovery");
        using var doc = JsonDocument.Parse(JournalContract.Open(key, result.Journal, trusted.Transaction));
        var rows = doc.RootElement.GetProperty("Rows").EnumerateArray().Select(row =>
        {
            var original = row.GetProperty("Before").GetProperty("Value");
            return new Entry(row.GetProperty("PolicyId").GetString()!,
                original.ValueKind == JsonValueKind.Null ? null : original.GetInt32(),
                row.GetProperty("Phase").GetString()!);
        }).ToArray();
        return (rows, doc.RootElement.TryGetProperty("OwnerSid", out var owner) ? owner.GetString() : null);
    }

    private static OperationConsent.RollbackPlan ReadRollbackPlan(IStore store, byte[] key, Result result, Guid requested)
    {
        var anchor = result.Anchor;
        if (anchor.Transaction != requested)
            throw new InvalidDataException("Only the current protected transaction can be rolled back");
        var (rows, owner) = ReadRecoveryRecord(key, result, anchor);
        if (owner is null) throw new InvalidDataException("The protected transaction has no authorized rollback owner");
        var plan = rows.Reverse().Where(row => IsRecoverable(row.Phase) || row.Phase == "RollbackConflict")
            .Select(row =>
            {
                int? current = store.Read(row.PolicyId);
                var target = HelperPlan.Resolve(row.PolicyId);
                string status = row.Phase == "RollbackConflict" ? "Conflict" :
                    current == row.Before ? "OriginalObserved" : current != target.Value ? "Conflict" :
                    row.Before.HasValue ? "WouldRestore" : "WouldDeleteValue";
                return new OperationConsent.RollbackRow(row.PolicyId, current, row.Before, status);
            }).ToArray();
        return new(requested, anchor.Sequence, Convert.ToHexString(anchor.Digest), owner, plan);
    }

    private static bool IsRecoverable(string phase) => phase is "Verified" or "IntentRecorded" or "RollbackIntent";

    private static string[] Recover(IStore store, byte[] key, Result result, CheckpointTrust.Anchor trusted,
        Action<Result>? persist = null, OperationConsent.RollbackPlan? approved = null)
    {
        var (rows, owner) = ReadRecoveryRecord(key, result, trusted);
        if (owner is not null && approved is null)
            throw new UnauthorizedAccessException("The protected transaction requires owner consent for rollback");
        if (approved is not null && (approved.Transaction != trusted.Transaction || approved.Sequence != trusted.Sequence ||
            approved.Digest != Convert.ToHexString(trusted.Digest) || approved.OwnerSid != owner))
            throw new InvalidDataException("Rollback consent does not cover the protected transaction");
        long sequence = trusted.Sequence;
        void Save(int index, string phase)
        {
            rows[index] = rows[index] with { Phase = phase };
            persist?.Invoke(SealProgress(key, trusted.Transaction, checked(++sequence), rows, phase, owner));
        }

        var decisions = new List<string>();
        for (int index = rows.Length - 1; index >= 0; index--)
        {
            var row = rows[index];
            if (row.Phase == "RollbackConflict") { decisions.Add("Conflict"); continue; }
            if (!IsRecoverable(row.Phase)) continue;
            int? current = store.Read(row.PolicyId);
            if (approved is not null)
            {
                var consent = approved.Rows.SingleOrDefault(item => item.PolicyId == row.PolicyId);
                if (consent is null || consent.Original != row.Before)
                    throw new InvalidDataException("Rollback consent does not cover the policy");
                if (consent.Current != current || consent.Status == "Conflict")
                {
                    Save(index, "RollbackConflict");
                    decisions.Add("Conflict");
                    continue;
                }
            }
            if (current == 1 && row.Phase != "RollbackIntent")
            {
                Save(index, "RollbackIntent");
                current = store.Read(row.PolicyId);
            }
            if (current == row.Before)
            {
                Save(index, "Restored");
                decisions.Add("OriginalObserved");
                continue;
            }
            if (current != 1)
            {
                Save(index, "RollbackConflict");
                decisions.Add("Conflict");
                continue;
            }
            if (!store.CompareAndWrite(row.PolicyId, 1, row.Before))
            {
                Save(index, "RollbackConflict");
                decisions.Add("Conflict");
                continue;
            }
            if (store.Read(row.PolicyId) != row.Before)
            {
                decisions.Add("RecoveryRequired");
                break;
            }
            Save(index, "Restored");
            decisions.Add("Restored");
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
        private readonly PolicyRegistryStore policies;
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
                    policies = new(key);
                    return;
                }
                if (hive.OpenSubKey(path) is { } existing)
                {
                    existing.Dispose();
                    throw new InvalidOperationException("Fixture already exists");
                }
                key = hive.CreateSubKey(path, true) ?? throw new IOException("Fixture creation failed");
                policies = new(key);
            }
            catch { hive.Dispose(); throw; }
        }
        public int? Read(string id) => policies.Read(id);
        public bool CompareAndWrite(string id, int? expected, int? value) => policies.CompareAndWrite(id, expected, value);
        internal void Write(string id, int? value)
        {
            if (!CompareAndWrite(id, Read(id), value))
                throw new IOException("Fixture value could not be initialized");
        }
        internal void RejectNonDword(string id)
        {
            var target = HelperPlan.Resolve(id);
            using var location = key.CreateSubKey(target.Subkey, writable: true);
            location.SetValue(target.Name, "foreign", Microsoft.Win32.RegistryValueKind.String);
            if (CompareAndWrite(id, null, target.Value) || location.GetValue(target.Name) is not "foreign")
                throw new Exception("Registry backend overwrote a non-DWORD policy value");
            location.DeleteValue(target.Name, throwOnMissingValue: true);
        }
        public void Dispose()
        {
            key.Dispose();
            try { if (owns) hive.DeleteSubKeyTree(path, true); }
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
            try
            {
                var anchor = ProtectedStorage.ReadLocalCurrent(handle, key);
                ProtectedStorage.ReadCheckpoint(handle, key, anchor);
            }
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
            RelativeDirectory.PublishProtectedFile(handle, "key.bin",
                ProtectedData.Protect(key, null, DataProtectionScope.LocalMachine));
            using var store = new RegistryFixture();
            store.RejectNonDword("NotepadAI");
            string[] ids = ["NotepadAI", "PaintCreator"];
            store.Write(ids[0], 0);
            RelativeDirectory.CreateProtectedFile(handle, ProtectedStorage.TransactionLockFile).Dispose();
            var caller = new OperationConsent.Caller(
                new System.Security.Principal.SecurityIdentifier("S-1-5-21-1-2-3-1001"), 1, 10);
            Result? first = null;
            Result? latest = null;
            void Commit(Result record)
            {
                if (latest is null)
                {
                    ProtectedStorage.InitializeLocalCurrent(handle, key, record.Anchor, record.Journal, record.Checkpoint);
                    first = record;
                }
                else
                {
                    ProtectedStorage.StageCheckpoint(handle, key, record.Anchor, record.Journal, record.Checkpoint);
                    var beforeAdvance = ProtectedStorage.ReadLocalCurrent(handle, key);
                    if (beforeAdvance.Sequence != latest.Anchor.Sequence)
                        throw new InvalidOperationException("Staging advanced the current checkpoint");
                    ProtectedStorage.AdvanceLocalCurrent(handle, key, record.Anchor, record.Journal, record.Checkpoint);
                }
                latest = record;
            }
            new OperationConsent().Apply(caller, caller, () => ReadPlan(store, ids), _ => true,
                () => ProtectedStorage.AcquireTransactionLock(handle), plan =>
            {
                RelativeDirectory.Reject(() => ProtectedStorage.AcquireTransactionLock(handle));
                return ExecuteApproved(store, plan, key, 1, Commit, caller.Sid.Value);
            });
            if (first is null || latest is null) throw new Exception("Missing transaction");
            if (RunProtectedReader(token) != 0) throw new Exception("Independent protected reader failed");
            CryptographicOperations.ZeroMemory(key);
            key = ProtectedData.Unprotect(Read("key.bin"), null, DataProtectionScope.LocalMachine);

            Result Load()
            {
                var current = ProtectedStorage.ReadLocalCurrent(handle, key);
                var record = ProtectedStorage.ReadCheckpoint(handle, key, current);
                return new Result("RecoveryRequired", record.Journal, record.Checkpoint, current);
            }

            var transaction = Load().Anchor.Transaction;
            OperationConsent.RollbackPlan ReadPlanFor(Guid requested) => ReadRollbackPlan(store, key, Load(), requested);
            IDisposable Acquire() => ProtectedStorage.AcquireTransactionLock(handle);
            string[] RunRollback(OperationConsent.Caller requester, Guid requested,
                Func<OperationConsent.RollbackPlan, bool> confirm, Action<Result> persist) =>
                new OperationConsent().Rollback(requester, requester, requested, ReadPlanFor, confirm, Acquire, plan =>
                {
                    var loaded = Load();
                    return Recover(store, key, loaded, loaded.Anchor, persist, plan);
                });

            void Reject<T>(Action action) where T : Exception
            {
                try { action(); }
                catch (T) { return; }
                throw new Exception($"Expected rollback rejection {typeof(T).Name}");
            }
            Reject<UnauthorizedAccessException>(() => RunRollback(caller with
            {
                Sid = new System.Security.Principal.SecurityIdentifier("S-1-5-21-1-2-3-1002")
            }, transaction, _ => throw new Exception("Wrong owner reached confirmation"), Commit));
            Reject<InvalidDataException>(() => RunRollback(caller, Guid.NewGuid(),
                _ => throw new Exception("Unknown transaction reached confirmation"), Commit));
            Reject<OperationCanceledException>(() => RunRollback(caller, transaction, _ => false, Commit));
            Reject<InvalidOperationException>(() => RunRollback(caller, transaction, _ =>
            {
                store.Write(ids[0], 3);
                return true;
            }, Commit));
            if (store.Read(ids[0]) != 3) throw new Exception("Conflicting value was overwritten");
            store.Write(ids[0], 1);

            bool interrupted = false;
            try
            {
                RunRollback(caller, transaction, _ => true, record =>
                {
                    if (record.Status == "Restored" && store.Read(ids[0]) == 0)
                        throw new OperationCanceledException("Fixture interruption after restoring the registry value");
                    Commit(record);
                });
            }
            catch (OperationCanceledException) { interrupted = true; }
            if (!interrupted || store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null)
                throw new Exception("Rollback interruption was not exercised");
            if (!RunRollback(caller, transaction, _ => true, Commit).SequenceEqual(new[] { "OriginalObserved" }))
                throw new Exception("Protected rollback did not resume from persisted intent");
            var completed = Load();
            store.Write(ids[0], 2);
            if (RunRollback(caller, transaction, _ => throw new Exception("Completed rollback requested consent"), Commit).Length != 0 ||
                store.Read(ids[0]) != 2)
                throw new Exception("Completed rollback reconsidered a restored row");

            var anchor = completed.Anchor;
            File.Copy(Path.Combine(root.FullName, ProtectedStorage.CheckpointName(first.Anchor)),
                Path.Combine(root.FullName, ProtectedStorage.CheckpointName(anchor)), overwrite: true);
            bool rejected = false;
            try { ProtectedStorage.ReadCheckpoint(handle, key, anchor); }
            catch (InvalidDataException) { rejected = true; }
            if (!rejected || RunProtectedReader(token) != 6) throw new Exception("Protected stale record accepted");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            foreach (FileInfo file in root.EnumerateFiles()) file.Delete();
            root.Delete(false);
        }
        Console.WriteLine("Protected current checkpoint and resumable registry rollback integration passed");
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
            var interrupted = Execute(store, ["NotepadAI", "PaintCreator"], key, 1, record =>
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
            if (interrupted.Status != "IntentRecorded") return 3;
            Console.WriteLine(RestartIntentCommitted);
            Console.Out.Flush();
            // Keep the writer and its registry handles alive until the parent terminates it.
            // The timeout bounds the fixture if its parent disappears.
            Thread.Sleep(TimeSpan.FromSeconds(45));
            return 4;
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
            var info = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException())
            { UseShellExecute = false, RedirectStandardOutput = true };
            if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "SecurityContract.dll"));
            info.ArgumentList.Add("--restart-writer-fixture");
            info.ArgumentList.Add(token);
            using (var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException())
            {
                try
                {
                    var response = process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30))
                        .GetAwaiter().GetResult();
                    if (response != RestartIntentCommitted || process.HasExited)
                        throw new IOException("Fixture writer did not reach its committed intent");
                    process.Kill();
                    if (!process.WaitForExit(5000)) throw new TimeoutException("Fixture writer did not terminate");
                }
                finally
                {
                    if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
                }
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
                    throw new Exception("Recovery after writer termination failed");
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        finally
        {
            foreach (string name in new[] { "key", "anchor", "anchor.pending", "record", "pending" })
                File.Delete(Path.Combine(root, name));
            Directory.Delete(root);
        }
        Console.WriteLine("Isolated registry recovery after abrupt writer termination passed");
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
                store.Values[ids[1]] = 2;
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
            store.Values[ids[0]] = 2;
            if (!Recover(store, key, done, done.Anchor).Contains("Conflict") || store.Read(ids[0]) != 2)
                throw new Exception("Conflict overwritten");
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        Console.WriteLine("Authenticated multi-policy execution and reverse recovery fixture checks passed");
    }
}

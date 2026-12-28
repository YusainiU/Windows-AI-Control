using System.Security.Cryptography;
using System.Text.Json;

internal static class BatchExecution
{
    private const string RestartIntentCommitted = "Registry intent committed";
    private interface IStore
    {
        bool SimulationOnly => true;
        int? Read(string id);
        ReadOnlyRegistry.Observation Observe(string id)
        {
            int? value = Read(id);
            return new(id, value.HasValue ? "Observed" : "Absent", value);
        }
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
    private sealed record Outcome(string PolicyId, string Status);
    private sealed record OperationResult(string Action, string Status, Guid? TransactionId, Outcome[] Rows);

    private static OperationResult DescribeResult(string action, string status, byte[] key, Result result)
    {
        var (rows, _, _) = ReadRecoveryRecord(key, result, result.Anchor);
        return new(action, status, result.Anchor.Transaction, rows.Select(row => new Outcome(row.PolicyId, row.Phase switch
        {
            "Prepared" => "NotAttempted",
            "IntentRecorded" or "RollbackIntent" => "RecoveryRequired",
            "RollbackConflict" => "Conflict",
            "Verified" when action is "Apply" or "RecoveryStatus" => "Applied",
            "Verified" => "RecoveryRequired",
            _ => row.Phase
        })).ToArray());
    }

    private static OperationResult DescribeRecovery(IStore store, byte[] key, Result result, OperationConsent.Caller caller)
    {
        const string action = "RecoveryStatus";
        RequireExecutionMode(store, key, result, result.Anchor);
        var (rows, owner, _) = ReadRecoveryRecord(key, result, result.Anchor);
        if (owner != caller.Sid.Value)
            throw new UnauthorizedAccessException("The protected transaction belongs to another user");
        if (rows.Any(row => row.Phase is "IntentRecorded" or "RollbackIntent"))
            return DescribeResult(action, "RecoveryRequired", key, result);
        if (rows.Any(row => row.Phase == "RollbackConflict"))
            return DescribeResult(action, "Conflict", key, result);
        if (rows.Any(row => row.Phase == "Verified"))
            return DescribeResult(action, "RollbackAvailable", key, result);
        return new(action, "NoChange", null, []);
    }

#if !CONSUMER_PREVIEW
    private sealed class MachinePolicyStore(PolicyRegistryStore store) : IStore
    {
        public bool SimulationOnly => false;
        public int? Read(string id) => store.Read(id);
        public ReadOnlyRegistry.Observation Observe(string id) => store.Observe(id);
        public bool CompareAndWrite(string id, int? expected, int? value) => store.CompareAndWrite(id, expected, value);
    }

    // The activated helper obtains release approval from independently provisioned trust.
    // Program dispatch remains disabled until signing and interactive acceptance are complete.
    internal static async Task RunInstalledOperationAsync(Guid invocation, uint callerPid,
        RSA manifestKey, byte[] manifestPin, long releaseSequence, byte[] releaseDigest, PublisherTrust.Pin publisher)
    {
        using var storage = InstallationLocations.OpenTransactionStorage();
        using var approval = ReleaseTrust.OpenInstalledRelease(storage.Leaf, manifestKey, manifestPin,
            releaseSequence, releaseDigest, publisher);
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        ProtectedInstallation.BindProcessImage(process.SafeHandle, approval.Executable.SafeFileHandle);
        using var channel = OperationPipe.Listen(invocation, callerPid);
        using var machine = Microsoft.Win32.RegistryKey.OpenBaseKey(
            Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64);
        var store = new MachinePolicyStore(new PolicyRegistryStore(machine));
        await ServeOperationAsync(channel, storage.Leaf, store, OperationConsent.ReadCompatiblePlan,
            OperationConsent.WindowsPrerequisites).ConfigureAwait(false);
    }

    private static async Task ServeOperationAsync(OperationPipe channel, Microsoft.Win32.SafeHandles.SafeFileHandle storage,
        IStore store, Func<string[], TransactionEngine.Row[]> readApplyPlan, OperationConsent.Prerequisites prerequisites)
    {
        var (caller, peer, payload) = await channel.ReceiveAsync().ConfigureAwait(false);
        var request = SecurityContract.ParseInstalledRequest(payload);
        string action = request.Action;
        OperationResult reply;
        Result? lastCommitted = null;
        byte[] key = [];
        try
        {
            channel.RequireAuthorizedClient();
            key = ProtectedStorage.LoadTransactionKey(storage);
            Result Load(CheckpointTrust.Anchor current)
            {
                var (journal, checkpoint) = ProtectedStorage.ReadCheckpoint(storage, key, current);
                return new Result("RecoveryRequired", journal, checkpoint, current);
            }
            Result LoadCurrent() => Load(ProtectedStorage.ReadLocalCurrent(storage, key));
            void Commit(Result record)
            {
                ProtectedStorage.AdvanceLocalCurrent(storage, key, record.Anchor, record.Journal, record.Checkpoint);
                lastCommitted = record;
            }
            var consent = new OperationConsent();
            if (action == "RecoveryStatus")
            {
                using var transactionLock = ProtectedStorage.AcquireTransactionLock(storage);
                prerequisites.Reauthorize(caller);
                channel.RequireAuthorizedClient();
                var current = ProtectedStorage.ReadLocalCurrent(storage, key);
                reply = current.Transaction == Guid.Empty ? new(action, "NoChange", null, []) :
                    DescribeRecovery(store, key, Load(current), caller);
            }
            else if (action == "Apply")
            {
                reply = consent.ApplyWithPrerequisites(channel, storage, caller, peer, () => readApplyPlan(request.PolicyIds),
                    prerequisites, () => ProtectedStorage.SequenceForNewTransaction(storage, key), (transaction, owner, plan, point, sequence) =>
                {
                    if (plan.All(row => row.Status == "NoChange"))
                        return new OperationResult(action, "NoChange", null,
                            plan.Select(row => new Outcome(row.PolicyId, "NoChange")).ToArray());
                    RestorePointPrerequisite.Validate(point ??
                        throw new InvalidOperationException("Apply requires a verified restore point"), transaction);
                    var result = ExecuteApproved(store, plan, key, persist: Commit, ownerSid: owner.Sid.Value,
                        previousSequence: sequence, transaction: transaction, point: point);
                    string status = result.Status == "Verified" ? "Applied" : result.Status;
                    return DescribeResult(action, status, key, result);
                });
            }
            else
            {
                reply = consent.RollbackWithPrerequisites(channel, storage, caller, peer, request.TransactionId, prerequisites,
                    transaction => ReadRollbackPlan(store, key, LoadCurrent(), transaction), plan =>
                    {
                        var current = LoadCurrent();
                        var decisions = Recover(store, key, current, current.Anchor, Commit, plan);
                        string status = decisions.Contains("RecoveryRequired") ? "RecoveryRequired" :
                            decisions.Contains("Conflict") ? "Conflict" : decisions.Length == 0 ? "NoChange" : "RolledBack";
                        return DescribeResult(action, status, key, LoadCurrent());
                    });
            }
        }
        catch (OperationConsent.DeclinedException) { reply = new(action, "Cancelled", null, []); }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or FormatException or JsonException or
            UnauthorizedAccessException or CryptographicException or System.Management.ManagementException or
            System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException)
        {
            reply = lastCommitted is null ? new(action, "Blocked", null, []) :
                DescribeResult(action, "RecoveryRequired", key, lastCommitted);
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        await channel.ReplyAsync(JsonSerializer.SerializeToUtf8Bytes(new
        { Schema = 1, reply.Action, reply.Status, reply.TransactionId, reply.Rows })).ConfigureAwait(false);
    }

    internal static int SignedOperationChild(string token, string invocationText, string pidText)
    {
        if (!Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty ||
            !OperationPipe.TryParseInvocation(invocationText, pidText, out var invocation, out uint pid)) return 2;
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        if (!new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)) return 3;
        using var root = DirectoryBoundary.Open(ReleaseTrust.SignedFixturePath(id));
        using var storage = RelativeDirectory.OpenProtectedStorageDirectory(root,
            ReleaseTrust.SignedFixtureStorage, provision: false);
        using var store = new RegistryFixture(id, reopen: true);
        var fixtureCaller = WindowsCaller.Read(identity);
        using var channel = OperationPipe.ListenFixture(invocation, pid, fixtureCaller);
        RestorePointPrerequisite.Point FixturePoint(Guid transaction) =>
            new(41, $"Windows AI Control {transaction:N}", "20261228120000.000000+000");
        var prerequisites = new OperationConsent.Prerequisites(caller =>
        {
            if (fixtureCaller != caller) throw new UnauthorizedAccessException("The fixture caller changed");
        }, text => text.Contains("machine-wide registry settings", StringComparison.Ordinal), FixturePoint,
        (point, transaction) =>
        {
            if (point != FixturePoint(transaction)) throw new InvalidDataException("Unexpected fixture restore point");
        });
        ServeOperationAsync(channel, storage, store, ids => ReadPlan(store, ids), prerequisites)
            .GetAwaiter().GetResult();
        return 0;
    }

    internal static async Task RunDevelopmentOperationAsync(OperationPipe channel,
        Microsoft.Win32.SafeHandles.SafeFileHandle storage, Guid registryFixture, bool useWindowsRestorePoints)
    {
        using var store = new RegistryFixture(registryFixture, persistent: true);
        RestorePointPrerequisite.Point SyntheticPoint(Guid transaction) =>
            new(41, $"Windows AI Control {transaction:N}", "20261228120000.000000+000");
        string DescribeFixture(string confirmation) => confirmation.Replace(
            "machine-wide registry settings (64-bit view)", "isolated HKCU fixture values", StringComparison.Ordinal);
        var windows = OperationConsent.WindowsPrerequisites;
        var prerequisites = useWindowsRestorePoints ? windows with
        {
            Confirm = confirmation => windows.Confirm("Disposable development operation with Windows restore points.\n\n" +
                DescribeFixture(confirmation))
        } : windows with
        {
            Confirm = confirmation => windows.Confirm(
                "Disposable development operation. Windows policy settings and restore points remain untouched.\n\n" +
                DescribeFixture(confirmation)
                .Replace("A new Windows restore point is required before changing settings.",
                    "This development operation verifies synthetic restore-point evidence.", StringComparison.Ordinal)
                .Replace("Windows restore point", "synthetic restore point", StringComparison.Ordinal)),
            CreateRestorePoint = SyntheticPoint,
            VerifyRestorePoint = (point, transaction) =>
            {
                if (point != SyntheticPoint(transaction))
                    throw new InvalidDataException("The development restore-point evidence does not match");
            }
        };
        await ServeOperationAsync(channel, storage, store, ids => ReadPlan(store, ids), prerequisites)
            .ConfigureAwait(false);
    }

    internal static void SignedOperationFixture(Guid id, Func<byte[], byte[]> exchange)
    {
        string[] ids = ["NotepadAI", "PaintCreator", "PaintCocreator", "PaintGenerativeFill"];
        using var store = new RegistryFixture(id);
        store.Write(ids[0], 0);
        store.Write(ids[2], 1);
        OperationResult Check(byte[] request, string action, string status)
        {
            byte[] response = exchange(request);
            var result = JsonSerializer.Deserialize<OperationResult>(response) ??
                throw new InvalidDataException("Missing signed operation result");
            if (result.Action != action || result.Status != status)
                throw new InvalidDataException($"Unexpected signed operation result for {action}: {result.Status}");
            using var requestDocument = JsonDocument.Parse(request);
            using var responseDocument = JsonDocument.Parse(response);
            Console.WriteLine("WAC-FIXTURE-RESULT " + JsonSerializer.Serialize(new
            {
                Request = requestDocument.RootElement, Response = responseDocument.RootElement
            }));
            return result;
        }
        byte[] statusRequest = """{"Schema":1,"Action":"RecoveryStatus"}"""u8.ToArray();
        Check(statusRequest, "RecoveryStatus", "NoChange");
        var apply = Check(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Action = "Apply", PolicyIds = ids }),
            "Apply", "Applied");
        if (apply.TransactionId is not Guid tx || tx == Guid.Empty || ids.Any(id => store.Read(id) != 1) ||
            !apply.Rows.Select(row => row.PolicyId).SequenceEqual(ids) ||
            !apply.Rows.Select(row => row.Status).SequenceEqual(new[] { "Applied", "Applied", "NoChange", "Applied" }))
            throw new InvalidDataException("Signed Apply did not verify the four-policy registry plan");
        if (Check(statusRequest, "RecoveryStatus", "RollbackAvailable").TransactionId != tx)
            throw new InvalidDataException("The signed helper did not recover its current transaction ID");
        store.WriteForeignValue(ids[3]);
        var rollback = Check(JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Action = "Rollback", TransactionId = tx }),
            "Rollback", "Conflict");
        if (rollback.TransactionId != tx ||
            !rollback.Rows.Select(row => row.PolicyId).SequenceEqual(ids) ||
            !rollback.Rows.Select(row => row.Status).SequenceEqual(new[] { "Restored", "Restored", "NoChange", "Conflict" }) ||
            store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null || store.Read(ids[2]) != 1 || !store.HasForeignValue(ids[3]))
            throw new InvalidDataException("Signed rollback did not restore originals and preserve the conflict");
        if (Check(statusRequest, "RecoveryStatus", "Conflict").TransactionId != tx)
            throw new InvalidDataException("The signed helper lost the unresolved rollback conflict");
    }
#endif

    private static Result SealProgress(byte[] key, Guid transaction, long sequence, Entry[] rows, string status,
        string? ownerSid, RestorePointPrerequisite.Point? point, bool simulationOnly)
    {
        var entries = rows.Select(row => new { row.PolicyId, Before = new {
            Exists = row.Before.HasValue, Kind = row.Before.HasValue ? "DWord" : null, Value = row.Before },
            row.Phase }).ToArray();
        object record = (ownerSid, point) switch
        {
            (null, null) => new { Schema = 1, Id = transaction, SimulationOnly = simulationOnly, Rows = entries },
            (_, null) => new { Schema = 2, Id = transaction, SimulationOnly = simulationOnly, Rows = entries, OwnerSid = ownerSid },
            (not null, _) => new { Schema = 3, Id = transaction, SimulationOnly = simulationOnly, Rows = entries,
                OwnerSid = ownerSid, RecoveryPoint = point },
            _ => throw new InvalidDataException("Restore-point evidence requires a transaction owner")
        };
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
        int failAt = -1, Action<Result>? persist = null, string? ownerSid = null, long previousSequence = 0,
        Guid? transaction = null, RestorePointPrerequisite.Point? point = null) =>
        Execute(store, plan.Select(row => new Entry(row.PolicyId, row.Before, "Prepared")).ToArray(), key,
            failAt, persist, ownerSid, previousSequence, transaction, point);
    private static Result Execute(IStore store, string[] ids, byte[] key, int failAt = -1, Action<Result>? persist = null)
    {
        if (ids.Length is < 1 or > 4 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new FormatException("Invalid batch");
        foreach (var id in ids) HelperPlan.Resolve(id);
        var rows = ids.Select(id => new Entry(id, store.Read(id), "Prepared")).ToArray();
        return Execute(store, rows, key, failAt, persist);
    }
    private static Result Execute(IStore store, Entry[] rows, byte[] key, int failAt = -1,
        Action<Result>? persist = null, string? ownerSid = null, long previousSequence = 0,
        Guid? transaction = null, RestorePointPrerequisite.Point? point = null)
    {
        var tx = transaction ?? Guid.NewGuid();
        long sequence = previousSequence;
        Result Save(string status)
        {
            var record = SealProgress(key, tx, checked(++sequence), rows, status, ownerSid, point, store.SimulationOnly);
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
    private static (Entry[] Rows, string? OwnerSid, RestorePointPrerequisite.Point? Point) ReadRecoveryRecord(byte[] key, Result result,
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
        var root = doc.RootElement;
        return (rows, root.TryGetProperty("OwnerSid", out var owner) ? owner.GetString() : null,
            root.TryGetProperty("RecoveryPoint", out var recoveryPoint) ? JournalContract.ReadPoint(recoveryPoint) : null);
    }

    private static OperationConsent.RollbackPlan ReadRollbackPlan(IStore store, byte[] key, Result result, Guid requested)
    {
        var anchor = result.Anchor;
        if (anchor.Transaction != requested)
            throw new InvalidDataException("Only the current protected transaction can be rolled back");
        RequireExecutionMode(store, key, result, anchor);
        var (rows, owner, point) = ReadRecoveryRecord(key, result, anchor);
        if (owner is null) throw new InvalidDataException("The protected transaction has no authorized rollback owner");
        var plan = rows.Reverse().Where(row => IsRecoverable(row.Phase) || row.Phase == "RollbackConflict")
            .Select(row =>
            {
                var observation = store.Observe(row.PolicyId);
                int? current = observation.Value;
                bool unsupportedType = observation.Status == "UnsupportedType";
                var target = HelperPlan.Resolve(row.PolicyId);
                string status = row.Phase == "RollbackConflict" || unsupportedType ? "Conflict" :
                    current == row.Before ? "OriginalObserved" : current != target.Value ? "Conflict" :
                    row.Before.HasValue ? "WouldRestore" : "WouldDeleteValue";
                return new OperationConsent.RollbackRow(row.PolicyId, current, row.Before, status, unsupportedType);
            }).ToArray();
        return new(requested, anchor.Sequence, Convert.ToHexString(anchor.Digest), owner, plan, point);
    }

    private static bool IsRecoverable(string phase) => phase is "Verified" or "IntentRecorded" or "RollbackIntent";

    private static void RequireExecutionMode(IStore store, byte[] key, Result result, CheckpointTrust.Anchor anchor)
    {
        if (store.SimulationOnly != JournalContract.IsSimulation(key, result.Journal, anchor.Transaction))
            throw new InvalidDataException("The transaction has a different execution mode");
    }

    private static string[] Recover(IStore store, byte[] key, Result result, CheckpointTrust.Anchor trusted,
        Action<Result>? persist = null, OperationConsent.RollbackPlan? approved = null)
    {
        var (rows, owner, point) = ReadRecoveryRecord(key, result, trusted);
        RequireExecutionMode(store, key, result, trusted);
        if (owner is not null && approved is null)
            throw new UnauthorizedAccessException("The protected transaction requires owner consent for rollback");
        if (approved is not null && (approved.Transaction != trusted.Transaction || approved.Sequence != trusted.Sequence ||
            approved.Digest != Convert.ToHexString(trusted.Digest) || approved.OwnerSid != owner || approved.RecoveryPoint != point))
            throw new InvalidDataException("Rollback consent does not cover the protected transaction");
        long sequence = trusted.Sequence;
        void Save(int index, string phase)
        {
            rows[index] = rows[index] with { Phase = phase };
            persist?.Invoke(SealProgress(key, trusted.Transaction, checked(++sequence), rows, phase, owner, point, store.SimulationOnly));
        }

        var decisions = new List<string>();
        for (int index = rows.Length - 1; index >= 0; index--)
        {
            var row = rows[index];
            if (row.Phase == "RollbackConflict") { decisions.Add("Conflict"); continue; }
            if (!IsRecoverable(row.Phase)) continue;
            var observation = store.Observe(row.PolicyId);
            int? current = observation.Value;
            if (approved is not null)
            {
                var consent = approved.Rows.SingleOrDefault(item => item.PolicyId == row.PolicyId);
                if (consent is null || consent.Original != row.Before)
                    throw new InvalidDataException("Rollback consent does not cover the policy");
                if (consent.Current != current || consent.UnsupportedType != (observation.Status == "UnsupportedType") ||
                    consent.Status == "Conflict")
                {
                    Save(index, "RollbackConflict");
                    decisions.Add("Conflict");
                    continue;
                }
            }
            if (current == 1 && row.Phase != "RollbackIntent")
            {
                Save(index, "RollbackIntent");
                observation = store.Observe(row.PolicyId);
                current = observation.Value;
            }
            if (observation.Status == "UnsupportedType")
            {
                Save(index, "RollbackConflict");
                decisions.Add("Conflict");
                continue;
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
            var restored = store.Observe(row.PolicyId);
            if (restored.Status == "UnsupportedType" || restored.Value != row.Before)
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
        internal RegistryFixture(Guid? fixtureId = null, bool reopen = false, bool persistent = false)
        {
            path = @"Software\WindowsAIControl-Test-" + (fixtureId ?? Guid.NewGuid()).ToString("N");
            owns = !reopen && !persistent;
            hive = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.CurrentUser, Microsoft.Win32.RegistryView.Registry64);
            try
            {
                if (reopen)
                {
                    key = hive.OpenSubKey(path, true) ?? throw new IOException("Missing fixture");
                    policies = new(key);
                    return;
                }
                if (!persistent && hive.OpenSubKey(path) is { } existing)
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
        public ReadOnlyRegistry.Observation Observe(string id) => policies.Observe(id);
        public bool CompareAndWrite(string id, int? expected, int? value) => policies.CompareAndWrite(id, expected, value);
        internal void Write(string id, int? value)
        {
            if (!CompareAndWrite(id, Read(id), value))
                throw new IOException("Fixture value could not be initialized");
        }
        internal void RejectNonDword(string id)
        {
            WriteForeignValue(id);
            var target = HelperPlan.Resolve(id);
            using var location = key.OpenSubKey(target.Subkey, writable: true)!;
            if (CompareAndWrite(id, null, target.Value) || !HasForeignValue(id))
                throw new Exception("Registry backend overwrote a non-DWORD policy value");
            location.DeleteValue(target.Name, throwOnMissingValue: true);
        }
        internal void WriteForeignValue(string id)
        {
            var target = HelperPlan.Resolve(id);
            using var location = key.CreateSubKey(target.Subkey, writable: true);
            location.SetValue(target.Name, "foreign", Microsoft.Win32.RegistryValueKind.String);
        }
        internal bool HasForeignValue(string id)
        {
            var target = HelperPlan.Resolve(id);
            using var location = key.OpenSubKey(target.Subkey);
            return location?.GetValue(target.Name) is "foreign";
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
        byte[] key = [];
        try
        {
            key = ProtectedStorage.LoadTransactionKey(handle);
            var anchor = ProtectedStorage.ReadLocalCurrent(handle, key);
            ProtectedStorage.ReadCheckpoint(handle, key, anchor);
            return 0;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or CryptographicException)
        { return 6; }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static int RunProtectedReader(string token)
    {
        var info = FixtureStartInfo("--protected-read-fixture", token);
        using var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException();
        if (!process.WaitForExit(30000)) { process.Kill(true); process.WaitForExit(); throw new TimeoutException(); }
        return process.ExitCode;
    }

    internal static int ProtectedRollbackChild(string token)
    {
        if (!Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty) return 2;
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        if (!new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)) return 3;
        using var handle = DirectoryBoundary.Open(Path.Combine(Path.GetTempPath(), "wac-protected-batch-" + token));
        using var store = new RegistryFixture(id, reopen: true);
        var key = ProtectedStorage.LoadTransactionKey(handle);
        try
        {
            Result Load()
            {
                var anchor = ProtectedStorage.ReadLocalCurrent(handle, key);
                var (journal, checkpoint) = ProtectedStorage.ReadCheckpoint(handle, key, anchor);
                return new("RecoveryRequired", journal, checkpoint, anchor);
            }
            // Simulated consent is limited to this HKCU fixture and its authenticated simulation journal.
            var caller = new OperationConsent.Caller(identity.User!, 1, 10);
            return new OperationConsent().Rollback(caller, caller, Load().Anchor.Transaction,
                transaction => ReadRollbackPlan(store, key, Load(), transaction), _ => true,
                () => ProtectedStorage.AcquireTransactionLock(handle), plan =>
                {
                    var current = Load();
                    Recover(store, key, current, current.Anchor, record =>
                    {
                        if (record.Status == "Restored" && store.Read("NotepadAI") == 0)
                        {
                            Console.WriteLine(RestartIntentCommitted);
                            Console.Out.Flush();
                            Thread.Sleep(TimeSpan.FromSeconds(45));
                            throw new TimeoutException("Protected rollback fixture was not terminated");
                        }
                        ProtectedStorage.AdvanceLocalCurrent(handle, key, record.Anchor, record.Journal, record.Checkpoint);
                    }, plan);
                    return 4;
                });
        }
        finally { CryptographicOperations.ZeroMemory(key); }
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
        byte[] key = [];
        try
        {
            using var handle = DirectoryBoundary.Open(root.FullName);
            RelativeDirectory.CreateProtectedFile(handle, ProtectedStorage.TransactionLockFile).Dispose();
            ProtectedStorage.ProvisionTransactionRecords(handle);
            key = ProtectedStorage.LoadTransactionKey(handle);
            using var store = new RegistryFixture(Guid.ParseExact(token, "N"));
            store.RejectNonDword("NotepadAI");
            string[] ids = ["NotepadAI", "PaintCreator"];
            store.Write(ids[0], 0);
            var caller = new OperationConsent.Caller(identity.User!, 1, 10);
            Result? first = null;
            void Commit(Result record)
            {
                var current = ProtectedStorage.ReadLocalCurrent(handle, key);
                ProtectedStorage.StageCheckpoint(handle, key, record.Anchor, record.Journal, record.Checkpoint);
                if (ProtectedStorage.ReadLocalCurrent(handle, key).Sequence != current.Sequence)
                    throw new InvalidOperationException("Staging advanced the current checkpoint");
                ProtectedStorage.AdvanceLocalCurrent(handle, key, record.Anchor, record.Journal, record.Checkpoint);
                first ??= record;
            }
            Result RunApply(int interruptAt) => new OperationConsent().Apply(caller, caller,
                () => ReadPlan(store, ids), _ => true, () => ProtectedStorage.AcquireTransactionLock(handle), plan =>
                {
                    RelativeDirectory.Reject(() => ProtectedStorage.AcquireTransactionLock(handle));
                    long sequence = ProtectedStorage.SequenceForNewTransaction(handle, key);
                    var proposed = Guid.NewGuid();
                    var point = new RestorePointPrerequisite.Point(41, $"Windows AI Control {proposed:N}", "20261228120000.000000+000");
                    return ExecuteApproved(store, plan, key, interruptAt, Commit, caller.Sid.Value, sequence, proposed, point);
                });
            var interruptedApply = RunApply(1);
            var incomplete = DescribeResult("Apply", "RecoveryRequired", key, interruptedApply);
            if (incomplete.Rows.Length != 2 || incomplete.Rows[0] != new Outcome(ids[0], "Applied") ||
                incomplete.Rows[1] != new Outcome(ids[1], "RecoveryRequired"))
                throw new Exception("Incomplete apply did not report persisted policy results");
            if (first is null) throw new Exception("Missing initial transaction");
            if (RunProtectedReader(token) != 0) throw new Exception("Independent protected reader failed");
            CryptographicOperations.ZeroMemory(key);
            key = ProtectedStorage.LoadTransactionKey(handle);

            Result Load()
            {
                var current = ProtectedStorage.ReadLocalCurrent(handle, key);
                var record = ProtectedStorage.ReadCheckpoint(handle, key, current);
                return new Result("RecoveryRequired", record.Journal, record.Checkpoint, current);
            }

            var transaction = Load().Anchor.Transaction;
            OperationConsent.RollbackPlan ReadPlanFor(Guid requested) => ReadRollbackPlan(store, key, Load(), requested);
            if (ReadPlanFor(transaction).RecoveryPoint?.Sequence != 41)
                throw new Exception("The authenticated rollback plan lost its original restore-point identity");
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
            var otherUser = caller with
            {
                Sid = new System.Security.Principal.SecurityIdentifier("S-1-5-21-1-2-3-1002")
            };
            Reject<UnauthorizedAccessException>(() => RunRollback(otherUser, transaction,
                _ => throw new Exception("Wrong owner reached confirmation"), Commit));
            Reject<UnauthorizedAccessException>(() => DescribeRecovery(store, key, Load(), otherUser));
            var recoveryStatus = DescribeRecovery(store, key, Load(), caller);
            if (recoveryStatus.Status != "RecoveryRequired" || recoveryStatus.TransactionId != transaction)
                throw new Exception("The current incomplete transaction could not be recovered by its owner");
            Reject<InvalidDataException>(() => RunRollback(caller, Guid.NewGuid(),
                _ => throw new Exception("Unknown transaction reached confirmation"), Commit));
            Reject<OperationCanceledException>(() => RunRollback(caller, transaction, _ => false, Commit));
            Reject<InvalidOperationException>(() => RunApply(-1));
            Reject<InvalidOperationException>(() => RunRollback(caller, transaction, _ =>
            {
                store.Write(ids[0], 3);
                return true;
            }, Commit));
            if (store.Read(ids[0]) != 3) throw new Exception("Conflicting value was overwritten");
            store.Write(ids[0], 1);

            TerminateFixtureAtIntent("--protected-rollback-fixture", token);
            if (store.Read(ids[0]) != 0 || store.Read(ids[1]) is not null)
                throw new Exception("Rollback interruption was not exercised");
            if (!RunRollback(caller, transaction, _ => true, Commit).SequenceEqual(new[] { "OriginalObserved" }))
                throw new Exception("Protected rollback did not resume from persisted intent");
            var completed = Load();
            if (DescribeResult("Rollback", "RolledBack", key, completed).Rows.Any(row => row.Status != "Restored"))
                throw new Exception("Completed rollback did not report persisted policy results");
            if (DescribeRecovery(store, key, completed, caller).TransactionId is not null)
                throw new Exception("A completed rollback was still offered for recovery");
            store.Write(ids[0], 2);
            if (RunRollback(caller, transaction, _ => throw new Exception("Completed rollback requested consent"), Commit).Length != 0 ||
                store.Read(ids[0]) != 2)
                throw new Exception("Completed rollback reconsidered a restored row");

            var next = RunApply(-1);
            if (next.Anchor.Transaction == transaction || next.Anchor.Sequence <= completed.Anchor.Sequence ||
                !File.Exists(Path.Combine(root.FullName, ProtectedStorage.CheckpointName(completed.Anchor))))
                throw new Exception("A completed transaction did not retain its record across the next operation");
            Reject<InvalidDataException>(() => RunRollback(caller, transaction, _ => true, Commit));
            var anchor = next.Anchor;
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
        Console.WriteLine("Protected registry rollback resumed after abrupt worker termination");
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
    private static System.Diagnostics.ProcessStartInfo FixtureStartInfo(string mode, string token)
    {
        var info = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException())
        { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "SecurityContract.dll"));
        info.ArgumentList.Add(mode);
        info.ArgumentList.Add(token);
        return info;
    }

    private static void TerminateFixtureAtIntent(string mode, string token)
    {
        var info = FixtureStartInfo(mode, token);
        info.RedirectStandardOutput = true;
        using var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException();
        try
        {
            var response = process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30))
                .GetAwaiter().GetResult();
            if (response != RestartIntentCommitted || process.HasExited)
                throw new IOException("Fixture worker did not reach its committed intent");
            process.Kill();
            if (!process.WaitForExit(5000)) throw new TimeoutException("Fixture worker did not terminate");
        }
        finally
        {
            if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
        }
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
            TerminateFixtureAtIntent("--restart-writer-fixture", token);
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

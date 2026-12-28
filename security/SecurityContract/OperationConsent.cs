using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

internal sealed class OperationConsent
{
    // Both identities are supplied by the trusted transport from Windows token evidence.
    // Neither identity is accepted as a field in a request.
    internal sealed record Caller(SecurityIdentifier Sid, int SessionId, long LogonId);
    internal sealed record RollbackRow(string PolicyId, int? Current, int? Original, string Status, bool UnsupportedType = false);
    internal sealed record RollbackPlan(Guid Transaction, long Sequence, string Digest, string OwnerSid,
        IReadOnlyList<RollbackRow> Rows, RestorePointPrerequisite.Point? RecoveryPoint = null);
    internal sealed class DeclinedException(string message) : OperationCanceledException(message);
    private int used;

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int MessageBoxW(IntPtr window, string text, string caption, uint flags);

#if !CONSUMER_PREVIEW
    internal sealed record Prerequisites(Action<Caller> Reauthorize, Func<string, bool> Confirm,
        Func<Guid, RestorePointPrerequisite.Point> CreateRestorePoint,
        Action<RestorePointPrerequisite.Point, Guid> VerifyRestorePoint);

    internal static readonly Prerequisites WindowsPrerequisites = new(RequireInteractiveInitiator, ConfirmInHelper,
        RestorePointPrerequisite.CreateAndVerify, RestorePointPrerequisite.VerifyReuse);

    internal static TransactionEngine.Row[] ReadCompatiblePlan(string[] ids)
    {
        if (PolicyCompatibility.Inspect(ids).Any(row => row.Status != "DocumentedMinimumsMet"))
            throw new InvalidOperationException("One or more policies did not meet compatibility prerequisites");
        return ids.Select(id =>
        {
            var target = HelperPlan.Resolve(id);
            return TransactionEngine.Prepare(ReadOnlyRegistry.Read(target), target.Value);
        }).ToArray();
    }

    internal TResult ApplyWithPrerequisites<TResult>(OperationPipe channel, SafeFileHandle storage,
        Caller initiator, Caller peer, Func<TransactionEngine.Row[]> readPlan, Prerequisites prerequisites,
        Func<long> sequenceForNewTransaction,
        Func<Guid, Caller, IReadOnlyList<TransactionEngine.Row>, RestorePointPrerequisite.Point?, long, TResult> execute)
    {
        prerequisites.Reauthorize(initiator);
        return Apply(initiator, peer, readPlan,
            plan => prerequisites.Confirm(DescribePlan(plan) + "\n\nA new Windows restore point is required before changing settings."),
            () => ProtectedStorage.AcquireTransactionLock(storage), plan =>
            {
                prerequisites.Reauthorize(initiator);
                channel.RequireAuthorizedClient();
                var transaction = Guid.NewGuid();
                bool hasChanges = plan.Any(row => row.Status != "NoChange");
                long sequence = hasChanges ? sequenceForNewTransaction() : 0;
                var point = hasChanges ? prerequisites.CreateRestorePoint(transaction) : null;
                if (!plan.SequenceEqual(readPlan()))
                    throw new InvalidOperationException("The operation plan changed while checking recovery prerequisites");
                if (point is not null) prerequisites.VerifyRestorePoint(point, transaction);
                prerequisites.Reauthorize(initiator);
                channel.RequireAuthorizedClient();
                return execute(transaction, initiator, plan, point, sequence);
            });
    }

    internal TResult RollbackWithPrerequisites<TResult>(OperationPipe channel, SafeFileHandle storage,
        Caller initiator, Caller peer, Guid transaction, Prerequisites prerequisites,
        Func<Guid, RollbackPlan> readPlan, Func<RollbackPlan, TResult> execute)
    {
        prerequisites.Reauthorize(initiator);
        return Rollback(initiator, peer, transaction, readPlan, plan => prerequisites.Confirm(DescribeRollback(plan)),
            () => ProtectedStorage.AcquireTransactionLock(storage), plan =>
            {
                prerequisites.Reauthorize(initiator);
                channel.RequireAuthorizedClient();
                if (plan.Rows.Any(row => row.Status is "WouldRestore" or "WouldDeleteValue"))
                {
                    prerequisites.VerifyRestorePoint(plan.RecoveryPoint ??
                        throw new InvalidOperationException("Rollback requires a verified original restore point"), transaction);
                    prerequisites.Reauthorize(initiator);
                    channel.RequireAuthorizedClient();
                }
                return execute(plan);
            });
    }

    private static void RequireInteractiveInitiator(Caller initiator)
    {
        if (WindowsCaller.ExpectedInitiator() != initiator)
            throw new UnauthorizedAccessException("The interactive Windows caller could not be reverified");
    }

    private static bool ConfirmInHelper(string description)
    {
        const uint okCancel = 0x1, warning = 0x30, defaultCancel = 0x100, taskModal = 0x2000, foreground = 0x10000;
        long shown = Stopwatch.GetTimestamp();
        int response = MessageBoxW(IntPtr.Zero, description, "Windows AI Control — confirm changes",
            okCancel | warning | defaultCancel | taskModal | foreground);
        return response == 1 && Stopwatch.GetElapsedTime(shown) <= TimeSpan.FromSeconds(90);
    }
#endif

    private static string DescribeRollback(RollbackPlan plan)
    {
        string Value(int? value) => value is int number ? FormattableString.Invariant($"DWORD {number}") : "value absent";
        var entries = plan.Rows.Select(row =>
        {
            var target = HelperPlan.Resolve(row.PolicyId);
            string change = row.Status switch
            {
                "Conflict" when row.UnsupportedType => "leave the current value of an unsupported registry type",
                "Conflict" => $"leave current setting ({Value(row.Current)})",
                "OriginalObserved" => $"leave original setting ({Value(row.Original)})",
                _ => $"{Value(row.Current)} → {Value(row.Original)}"
            };
            return $"HKLM\\{target.Subkey}\\{target.Name}\n  {change}";
        });
        var recovery = plan.RecoveryPoint is { } point
            ? FormattableString.Invariant($"\nApprove reusing Windows restore point {point.Sequence} if Windows still verifies it.\n") : "";
        return $"Roll back these machine-wide registry settings (64-bit view)?\nTransaction {plan.Transaction:D}\n{recovery}\n" +
            string.Join("\n\n", entries);
    }

    private void Begin(Caller initiatingCaller, Caller connectedCaller)
    {
        if (Interlocked.Exchange(ref used, 1) != 0)
            throw new InvalidOperationException("This helper invocation has already handled a request");
        if (initiatingCaller != connectedCaller || initiatingCaller.SessionId <= 0 || initiatingCaller.LogonId == 0)
            throw new UnauthorizedAccessException("The initiating Windows user and session could not be verified");
    }

    internal TResult Rollback<TResult>(Caller initiatingCaller, Caller connectedCaller, Guid transaction,
        Func<Guid, RollbackPlan> readPlan, Func<RollbackPlan, bool> confirm, Func<IDisposable> acquireTransactionLock,
        Func<RollbackPlan, TResult> execute)
    {
        Begin(initiatingCaller, connectedCaller);
        var proposed = readPlan(transaction);
        if (proposed.OwnerSid != initiatingCaller.Sid.Value)
            throw new UnauthorizedAccessException("The rollback belongs to a different Windows user");
        if (transaction == Guid.Empty || proposed.Transaction != transaction || proposed.Sequence < 1 ||
            proposed.Digest.Length != 64 || !proposed.Digest.All(char.IsAsciiHexDigit) || proposed.Rows.Count > 4 ||
            proposed.Rows.Select(row => row.PolicyId).Distinct(StringComparer.Ordinal).Count() != proposed.Rows.Count)
            throw new InvalidOperationException("The protected rollback plan is invalid");
        foreach (var row in proposed.Rows)
        {
            int desired = HelperPlan.Resolve(row.PolicyId).Value;
            string expected = row.UnsupportedType ? "Conflict" : row.Current == row.Original ? "OriginalObserved" :
                row.Current != desired ? "Conflict" : row.Original.HasValue ? "WouldRestore" : "WouldDeleteValue";
            if (row.Original == desired || (row.UnsupportedType && row.Current.HasValue) ||
                (row.Status != expected && row.Status != "Conflict"))
                throw new InvalidOperationException("The rollback plan does not match the compiled policy");
        }
        var approved = proposed with { Rows = Array.AsReadOnly(proposed.Rows.ToArray()) };
        if (approved.Rows.Count != 0 && !confirm(approved))
            throw new DeclinedException("The user cancelled rollback");
        using var transactionLock = acquireTransactionLock();
        var current = readPlan(transaction);
        if (current with { Rows = approved.Rows } != approved || !current.Rows.SequenceEqual(approved.Rows))
            throw new InvalidOperationException("The rollback plan changed during confirmation");
        return execute(approved);
    }

    private static string DescribePlan(IReadOnlyList<TransactionEngine.Row> plan)
    {
        var entries = plan.Select(row =>
        {
            var target = HelperPlan.Resolve(row.PolicyId);
            string before = row.Before is int value ? FormattableString.Invariant($"DWORD {value}") : "value absent";
            return FormattableString.Invariant(
                $"HKLM\\{target.Subkey}\\{target.Name}\n  {before} → DWORD {row.Desired}");
        });
        return "Apply these machine-wide registry settings (64-bit view)?\n\n" + string.Join("\n\n", entries);
    }

    // Consent is scoped to one helper invocation and consumed by the immediate continuation.
    internal TResult Apply<TResult>(Caller initiatingCaller, Caller connectedCaller,
        Func<TransactionEngine.Row[]> readPlan,
        Func<IReadOnlyList<TransactionEngine.Row>, bool> confirm,
        Func<IDisposable> acquireTransactionLock,
        Func<IReadOnlyList<TransactionEngine.Row>, TResult> execute)
    {
        Begin(initiatingCaller, connectedCaller);

        var proposed = readPlan();
        if (proposed.Length is < 1 or > 4 ||
            proposed.Select(row => row.PolicyId).Distinct(StringComparer.Ordinal).Count() != proposed.Length ||
            proposed.Any(row => row.Status is not ("WouldSet" or "WouldCreate" or "NoChange")))
            throw new InvalidOperationException("The operation plan is blocked");
        foreach (var row in proposed)
        {
            int desired = HelperPlan.Resolve(row.PolicyId).Value;
            string expectedStatus = row.Before is null ? "WouldCreate" : row.Before == desired ? "NoChange" : "WouldSet";
            if (row.Desired != desired || row.Status != expectedStatus)
                throw new InvalidOperationException("The operation plan does not match the compiled policy");
        }

        // The helper owns the confirmation UI. A read-only snapshot binds what it displays
        // to what is executed, including observations of the current values.
        var approved = Array.AsReadOnly((TransactionEngine.Row[])proposed.Clone());
        if (!confirm(approved))
            throw new DeclinedException("The user cancelled the operation");
        using var transactionLock = acquireTransactionLock();
        if (!approved.SequenceEqual(readPlan()))
            throw new InvalidOperationException("The operation plan changed during confirmation");
        return execute(approved);
    }

    internal static void SelfTest()
    {
        var caller = new Caller(new SecurityIdentifier("S-1-5-21-1-2-3-1001"), 1, 10);
        var plan = new TransactionEngine.Row("NotepadAI", "WouldSet", 0, 1);
        string details = DescribePlan([plan, new("PaintCreator", "WouldCreate", null, 1)]);
        if (!details.Contains("DisableAIFeatures\n  DWORD 0 → DWORD 1", StringComparison.Ordinal) ||
            !details.Contains("DisableImageCreator\n  value absent → DWORD 1", StringComparison.Ordinal))
            throw new InvalidOperationException("Confirmation details did not match the planned registry values");
        int confirmations = 0, executions = 0;
        using var gate = new MemoryStream();
        IDisposable AcquireLock() => gate;
        bool Confirm(IReadOnlyList<TransactionEngine.Row> rows)
        {
            confirmations++;
            return rows.Count == 1 && rows[0] == plan;
        }
        bool Execute(IReadOnlyList<TransactionEngine.Row> rows)
        {
            executions++;
            return gate.CanWrite && rows.Count == 1 && rows[0] == plan;
        }
        var invocation = new OperationConsent();
        if (!invocation.Apply(caller, caller, () => [plan], Confirm, AcquireLock, Execute) || gate.CanWrite)
            throw new InvalidOperationException("Confirmed operation rejected");

        void Reject<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException("Unexpected operation authorization");
        }
        Reject<InvalidOperationException>(() =>
            invocation.Apply(caller, caller, () => [plan], Confirm, AcquireLock, Execute));
        Reject<UnauthorizedAccessException>(() =>
            new OperationConsent().Apply(caller, caller with { SessionId = 2 }, () => [plan], Confirm, AcquireLock, Execute));
        Reject<UnauthorizedAccessException>(() =>
            new OperationConsent().Apply(caller, caller with { LogonId = 11 }, () => [plan], Confirm, AcquireLock, Execute));
        Reject<UnauthorizedAccessException>(() =>
            new OperationConsent().Apply(caller, caller with { Sid = new SecurityIdentifier("S-1-5-21-1-2-3-1002") },
                () => [plan], Confirm, AcquireLock, Execute));
        Reject<InvalidOperationException>(() => new OperationConsent().Apply(
            caller, caller, () => [plan with { Desired = 0 }], Confirm, AcquireLock, Execute));
        Reject<OperationCanceledException>(() => new OperationConsent().Apply(
            caller, caller, () => [plan], _ => false, AcquireLock, Execute));
        var current = plan;
        Reject<InvalidOperationException>(() => new OperationConsent().Apply(caller, caller, () => [current], rows =>
        {
            bool consent = Confirm(rows);
            current = plan with { Before = 2 };
            return consent;
        }, () => new MemoryStream(), Execute));
        if (confirmations != 2 || executions != 1)
            throw new InvalidOperationException("Rejected operation reached confirmation or execution");

        var transaction = Guid.NewGuid();
        string request = $$"""{"Schema":1,"Action":"Rollback","TransactionId":"{{transaction:D}}"}""";
        byte[] Encode(string json) => System.Text.Encoding.UTF8.GetBytes(json);
        if (SecurityContract.ParseRollback(Encode(request)) != transaction)
            throw new InvalidOperationException("Rollback request lost its transaction");
        Reject<FormatException>(() => SecurityContract.ParseRollback(Encode(request.Replace(
            "\"Schema\":1", "\"Schema\":1,\"Schema\":1", StringComparison.Ordinal))));
        Reject<FormatException>(() => SecurityContract.ParseRollback(Encode(request.Replace(
            "\"Action\"", "\"Path\"", StringComparison.Ordinal))));
        Reject<FormatException>(() => SecurityContract.ParseRollback(Encode(request.Replace(
            transaction.ToString("D"), Guid.Empty.ToString("D"), StringComparison.Ordinal))));

        var rollback = new RollbackPlan(transaction, 2, new string('0', 64), caller.Sid.Value,
            [new("PaintCreator", 1, null, "WouldDeleteValue"), new("NotepadAI", 3, 0, "Conflict")]);
        string rollbackDetails = DescribeRollback(rollback);
        if (!rollbackDetails.Contains("DisableImageCreator\n  DWORD 1 → value absent", StringComparison.Ordinal) ||
            !rollbackDetails.Contains("DisableAIFeatures\n  leave current setting (DWORD 3)", StringComparison.Ordinal))
            throw new InvalidOperationException("Rollback confirmation does not match its plan");
        Reject<InvalidOperationException>(() => invocation.Rollback(caller, caller, transaction, _ => rollback,
            _ => true, () => new MemoryStream(), _ => true));
        Console.WriteLine("Single-invocation caller and consent checks passed");
    }
}

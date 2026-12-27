using System.Security.Principal;

internal sealed class OperationConsent
{
    // Both identities are supplied by the trusted transport from Windows token evidence.
    // Neither identity is accepted as a field in a request.
    internal sealed record Caller(SecurityIdentifier Sid, int SessionId, long LogonId);
    private int used;

    // Consent is scoped to one helper invocation and consumed by the immediate continuation.
    internal TResult Apply<TResult>(Caller initiatingCaller, Caller connectedCaller,
        Func<TransactionEngine.Row[]> readPlan,
        Func<IReadOnlyList<TransactionEngine.Row>, bool> confirm,
        Func<IDisposable> acquireTransactionLock,
        Func<IReadOnlyList<TransactionEngine.Row>, TResult> execute)
    {
        if (Interlocked.Exchange(ref used, 1) != 0)
            throw new InvalidOperationException("This helper invocation has already handled a request");
        if (initiatingCaller != connectedCaller || initiatingCaller.SessionId <= 0 || initiatingCaller.LogonId == 0)
            throw new UnauthorizedAccessException("The initiating Windows user and session could not be verified");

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
            throw new OperationCanceledException("The user cancelled the operation");
        using var transactionLock = acquireTransactionLock();
        if (!approved.SequenceEqual(readPlan()))
            throw new InvalidOperationException("The operation plan changed during confirmation");
        return execute(approved);
    }

    internal static void SelfTest()
    {
        var caller = new Caller(new SecurityIdentifier("S-1-5-21-1-2-3-1001"), 1, 10);
        var plan = new TransactionEngine.Row("NotepadAI", "WouldSet", 0, 1);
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
        Console.WriteLine("Single-invocation caller and consent checks passed");
    }
}

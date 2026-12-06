internal static class RecoveryDecision
{
    internal sealed record Result(string Status, bool WriteAllowed = false);
    // Inputs represent observations from a future trusted inspector, not caller assertions.
    // No production trust provider exists; this is a pure decision fixture.
    internal static Result Decide(long? trustedSequence, long journalSequence, bool committedMatches,
        bool candidateMatches, bool priorCheckpointAuthenticated)
    {
        if (trustedSequence is null || trustedSequence < 1) return new("TrustUnavailable");
        long expected = trustedSequence.Value;
        if (journalSequence < expected) return new("ReplayConflict");
        if (journalSequence == expected)
            return new(committedMatches ? "Consistent" : "IntegrityConflict");
        if (expected != long.MaxValue && journalSequence == expected + 1 &&
            !committedMatches && candidateMatches && priorCheckpointAuthenticated)
            return new("ReviewCandidate");
        return new("SequenceConflict");
    }
    internal static void SelfTest()
    {
        void Check(string expected, Result actual)
        {
            if (actual.Status != expected || actual.WriteAllowed) throw new Exception("Recovery decision mismatch");
        }
        Check("TrustUnavailable", Decide(null, 2, true, false, true));
        Check("Consistent", Decide(2, 2, true, false, true));
        Check("IntegrityConflict", Decide(2, 2, false, true, true));
        Check("ReplayConflict", Decide(2, 1, true, true, true));
        Check("ReviewCandidate", Decide(2, 3, false, true, true));
        Check("SequenceConflict", Decide(2, 3, false, true, false));
        Check("SequenceConflict", Decide(2, 3, false, false, true));
        Check("SequenceConflict", Decide(2, 4, false, true, true));
        Console.WriteLine("Read-only recovery decision fixture checks passed");
    }
}

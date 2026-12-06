# Transaction simulation

In-memory single-policy state machine for the four initial candidates. Supports absent and signed DWORD states only; other types fail closed. Begin checks original observation, detects no-op and records simulated intent. Verify compares observed state to expected. Recover proposes original state only when observation matches expected; unexpected values block recovery. OriginalObserved means only that the original value was observed, not that a rollback was performed. Matching values cannot establish ownership or detect ABA changes.

No actual registry operations, persistent journal, locking, authenticated storage, restore points, multi-policy atomicity or privileged helper. Mutable objects are fixtures, not trusted records. Real recovery must independently validate identity, protect storage, persist intent before writes, serialize operations and address external writers and crash windows. Desktop Apply remains disabled.

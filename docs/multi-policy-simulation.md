# Multi-policy simulation

Coordinates up to four approved policy fixtures using the single-policy state machine. Ordered dictionaries determine application order. Failure injection before a selected simulated write triggers reverse-order recovery of attempted policies. Unexpected supported DWORD observations are preserved and reported as conflicts; other unsupported states throw. No real writes. Tests cover success, partial failure, reverse recovery, conflict preservation and input isolation.

TX-01, TX-04, TX-06, TX-07 and TX-08 have initial fixture implementations. TX-02, TX-03 and TX-05 remain pending: batch state is not persisted, the separate journal does not contain snapshots, and restart recovery is not implemented. Events are in-memory observations, not authenticated records. No power-loss durability or actual concurrency guarantee for batch execution. Do not elevate. Apply remains disabled.

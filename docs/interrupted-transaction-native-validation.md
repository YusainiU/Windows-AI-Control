# Native interrupted transaction validation

Maintainer-provided console output at 72e920224da9d8ef74249b6133bab4846b248479 confirms restore, warning-free Release build in 2.5 seconds, all C# self-tests including interrupted transaction fixtures, and complete PowerShell regression suite passed. Initial and final working tree clean. Manual-review warnings expected.

The fixture establishes pre-replacement child termination, committed journal preservation, lock release, independent reopening and stale/corrupt envelope rejection against fixed expected sequence 2. It does not establish trusted persistent checkpoints, interruption during or after replacement, power-loss durability, production ACL security or actual registry recovery. CI status not independently checked. Apply remains disabled.

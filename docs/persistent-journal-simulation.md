# Persistent journal simulation

Separate fixture-only prototype: exclusive file handle serializes cooperating callers; transaction ID and phase survive reopening; flushed temporary file is moved or replaced; existing journal cannot be overwritten by Prepare. Intent and recovery-required phases are reported as potentially interrupted, not proof of actual mutation. No automatic recovery or registry access.

This is not a trusted journal: caller-owned directory, no ACL certification, authentication, full crash durability, external-writer protection or integration with the in-memory policy state machine. Verify is a simulated phase transition, not registry verification. Multi-policy coordination remains pending. Never elevate this module. Native regression tests required; prior simulation commit has not yet been confirmed locally.

Native regression at 8c630b2 passed preceding tests including transaction simulation, but File.Replace with a null backup argument failed with an empty-path exception. The replacement now uses a unique explicit backup filename and retains the previous journal; regression checks verify its identity and phase. Retention cleanup is not implemented. Fix awaits native verification.

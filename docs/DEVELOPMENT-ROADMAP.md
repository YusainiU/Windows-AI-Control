# Remaining release roadmap

Baseline 8353279: both workflows passed. Owner explicitly prefers combined milestones and no endless manual testing.

## A — Complete trusted execution boundary
Implement actual protected provisioning and update lifecycle with fixed known-folder destinations, trusted ancestor and file validation, protected executable inventory, independent release trust pin and version floor. Decide signing/key custody with owner; never invent production credentials or elevate unsigned user-writable preview. Implement authenticated, bounded GUI/helper protocol, caller identity/scope and explicit consent. Integrate protected persistent transaction state, exclusive ownership, crash recovery and independent replay authority. Validate with disposable CI; combine related work rather than adding standalone fixtures indefinitely.

For the first consumer release, target a short-lived helper that handles one operation for the initiating Windows user and interactive session, then exits. Prompt in the trusted helper for the exact policy plan and recheck the plan before execution. If caller identity cannot be established, keep the operation blocked. Keep deployment centralized only around the signed installer and release artifacts. Defer a resident service, remote administration, cross-account delegation, and fleet policy management. This scope still requires every mandatory security gate.

## B — Functional Apply and Rollback
Connect only four compiled HKLM Registry64 DWORD targets to authorized transaction engine, with compatibility checks, backup and recovery prerequisites, durable intent, verification, conflict-aware reverse rollback and durable recovery progress. GUI shows clear results, no-change, blocked, conflict and recovery-required states. Do not enable unsupported editions/policies or bypass gates. Preserve standard-user UI. Real policy enforcement tests require disposable Windows environment, not primary PC.

## C — Consolidated acceptance
Exercise install/update/uninstall/cancellation, tamper and authorization negative tests, process kill and restart recovery, lock contention, storage failures, stale replay, compatibility and effective policy behavior on supported editions. Verify signed packaged artifact and exact source/hash. Resolve Home limitations transparently. User has no VM: arrange disposable runner/test environment or keep unverified functions disabled. Do not label controlled exit as crash/power-loss testing.

## D — Release
Complete beginner documentation, limitations, recovery guide, installer build and verification, version/changelog/checksums. Obtain owner approval before merging, tagging and publishing. Existing beta remains protected/read-only. Do not claim full O&O parity or all AI disabled.

Deferred: broad policy expansion, optional monitoring features, cosmetic redesign, extra standalone prototypes. Mandatory safety work is not deferred. If blocked by signing, VM availability or compatibility, present a concrete decision to owner rather than looping.

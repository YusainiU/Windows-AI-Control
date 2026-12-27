# Remaining release roadmap

Baseline 8353279: both workflows passed. Owner explicitly prefers combined milestones and no endless manual testing.

## Budget and release scope
Windows AI Control is free, independent and open source, with a zero budget across development, testing, signing, distribution and operation. Use existing equipment and software entitlements, free tools and standard hosted Actions within free allowances. Keep the application offline-first without a freshness service, account, subscription or telemetry. Use test certificates only in isolated fixtures.

SignPath Foundation is the first production signing candidate. Confirm eligibility and build provenance before relying on it. The repository has public GPL-3.0 source and hosted CI. Its listed public release has no installer asset, so the Foundation's requirement for a prior release in the requested format is unverified. Keep release-manifest signing independent of Authenticode. Signing procurement and paid test infrastructure are outside the roadmap.

The proposed next public scope is offline audit, preview, reports and manual policy guidance with unelevated setup. The native preview may run at normal user privilege. Production helper deployment, Apply and Rollback stay gated. See [the consumer threat model](#consumer-threat-model) for the proposed Milestone B boundary. Owner approval is required for any changed mandatory gate or public release.

## Consumer threat model

| Risk | Required protection |
| --- | --- |
| Unprivileged local processes and modified app files | Fixed protected paths and retained file identities, independently pinned publisher and signed release identity, no elevation of the user-writable application. |
| Unauthorized privileged operations | Authenticated same-user and same-session request, one helper invocation and helper-owned explicit consent for the actual plan. Fixed policy allowlist. |
| Transaction corruption, interruptions and accidental loss | Durable validated intent, exclusive ownership, read-back, conflict-aware recovery and a verified restore prerequisite. Fail closed on missing or inconsistent state. Protect the user's reports and backups during maintenance. |
| Stale records | Reject stale or substituted records against the current approved checkpoint. A coordinated disk replay can restore both a journal and its local checkpoint. Authenticating both with a protected key still leaves that case undetected. |
| Administrator or physical-device attacks | Windows and its privileged administrators are trusted while the helper runs. An active administrator can change the target policies directly. Physical access, kernel compromise and whole-machine snapshots can invalidate local trust. Detected loss or inconsistency still blocks privileged work. |

The current independent replay gate also covers coordinated disk-only replay. The Windows TPM feasibility assessment found no accepted zero-cost consumer implementation under default Windows provisioning. Do not expand the investigation without new evidence or equipment already available at no cost.

**Proposed Milestone B revision, pending owner approval.** Keep signed release identity and publisher verification mandatory. For transaction freshness only, scope automated protection to stale or conflicting records under a trusted, current Windows installation. Use the Admin/SYSTEM-only authenticated checkpoint, exclusive lock, durable intent and conflict checks. Treat restored or untrusted application state as requiring manual review whenever detected, with no automatic rollback from an unrecognized record. A coordinated restore of both protected records can still look current. Approval would accept that residual risk and replace the independent transaction freshness requirement only. Independent release identity and update rollback requirements retain their existing gates. Under the current requirements, keep both production operations blocked.

## A — Complete trusted execution boundary
Implement actual protected provisioning and update lifecycle with fixed known-folder destinations, trusted ancestor and file validation, protected executable inventory, independent release trust pin and version floor. Decide signing/key custody with owner; never invent production credentials or elevate unsigned user-writable preview. Implement authenticated, bounded GUI/helper protocol, caller identity/scope and explicit consent. Integrate protected persistent transaction state, exclusive ownership, crash recovery and independent replay authority. Validate with disposable CI; combine related work rather than adding standalone fixtures indefinitely.

For the first consumer release, target a short-lived helper that handles one operation for the initiating Windows user and interactive session, then exits. Prompt in the trusted helper for the exact policy plan and recheck the plan before execution. If caller identity cannot be established, keep the operation blocked. Keep deployment centralized only around the signed installer and release artifacts. Defer a resident service, remote administration, cross-account delegation, and fleet policy management. This scope still requires every mandatory security gate.

## B — Functional Apply and Rollback
Connect only four compiled HKLM Registry64 DWORD targets to authorized transaction engine, with compatibility checks, backup and recovery prerequisites, durable intent, verification, conflict-aware reverse rollback and durable recovery progress. GUI shows clear results, no-change, blocked, conflict and recovery-required states. Do not enable unsupported editions/policies or bypass gates. Preserve standard-user UI. Real policy enforcement tests require disposable Windows environment, not primary PC.

## C — Consolidated acceptance
Exercise install/update/uninstall/cancellation, tamper and authorization negative tests, process kill and restart recovery, lock contention, storage failures, stale replay, compatibility and effective policy behavior on supported editions. Verify signed packaged artifact and exact source/hash. Resolve Home limitations transparently. Use disposable free CI and any already available test systems. Keep unverified functions disabled when interactive or physical testing is unavailable. Do not label controlled exit as crash/power-loss testing.

## D — Release
Complete beginner documentation, limitations, recovery guide, installer build and verification, version/changelog/checksums. Obtain owner approval before merging, tagging and publishing. Existing beta remains protected/read-only. Do not claim full O&O parity or all AI disabled.

Deferred: broad policy expansion, optional monitoring features, cosmetic redesign, extra standalone prototypes. Mandatory safety work is not deferred. If blocked by signing, VM availability or compatibility, present a concrete decision to owner rather than looping.

# Remaining release roadmap

Baseline 8353279: both workflows passed. Owner explicitly prefers combined milestones and no endless manual testing.

## Budget and release scope
Windows AI Control is free, independent and open source, with a zero budget across development, testing, signing, distribution and operation. Use existing equipment and software entitlements, free tools and standard hosted Actions within free allowances. Keep the application offline-first without a freshness service, account, subscription or telemetry. Use test certificates only in isolated fixtures.

SignPath Foundation is the first production signing candidate. Confirm eligibility and build provenance before relying on it. The repository has public GPL-3.0 source and hosted CI. Its listed public release has no installer asset, so the Foundation's requirement for a prior release in the requested format is unverified. Keep release-manifest signing independent of Authenticode. Signing procurement and paid test infrastructure are outside the roadmap.

For a future owner-authorized SignPath inquiry, provide the public repository, actual release listing, supported installer format, exact-commit workflow and unsigned review status. Confirm signer approval roles, contributor MFA, installer provenance, and product metadata requirements before applying. Availability of the application form does not establish project eligibility. [SignPath application](https://signpath.org/apply.html) · [Foundation terms](https://signpath.org/terms)

The interim beta.3 offers offline audit, preview, reports and manual policy guidance in an unelevated setup. On 28 December 2026, the owner reported **15/15 checks passed** for the beta.2-to-beta.3 upgrade on their primary Windows PC, including reports and backups, Office sign-in and normal Windows use. The exact unsigned installer from `8b45f7144310686849f284aeefca028de719f066` is ready for final owner review. Fresh install, cancellation, uninstall, destructive recovery, production signing and effective policy enforcement remain separate acceptance items. Production helper deployment, Apply and Rollback stay gated. Publication requires owner approval. [Beta.3 release notes](release-notes-v0.1.0-beta.3.md)

## Consumer threat model

| Risk | Required protection |
| --- | --- |
| Unprivileged local processes and modified app files | Fixed protected paths and retained file identities, independently pinned publisher and signed release identity, no elevation of the user-writable application. |
| Unauthorized privileged operations | Authenticated same-user and same-session request, one helper invocation and helper-owned explicit consent for the actual plan. Fixed policy allowlist. |
| Transaction corruption, interruptions and accidental loss | Durable validated intent, exclusive ownership, read-back, conflict-aware recovery and a verified restore prerequisite. Fail closed on missing or inconsistent state. Protect the user's reports and backups during maintenance. |
| Stale records | Reject stale or substituted records against the current approved checkpoint. A coordinated disk replay can restore both a journal and its local checkpoint. Authenticating both with a protected key still leaves that case undetected. |
| Administrator or physical-device attacks | Windows and its privileged administrators are trusted while the helper runs. An active administrator can change the target policies directly. Physical access, kernel compromise and whole-machine snapshots can invalidate local trust. Detected loss or inconsistency still blocks privileged work. |

The owner approved this transaction freshness boundary on 28 December 2026. Use an Administrator/SYSTEM-only authenticated checkpoint, exclusive lock, durable intent and conflict checks. Require manual review for detected untrusted state and block automatic rollback from an unrecognized record. A coordinated restore of the journal and checkpoint can still look current. Dedicated TPM transaction freshness and resistance to fully privileged coordinated rollback are deferred. Independent release identity and release update rollback requirements retain their existing gates.

## A — Complete trusted execution boundary
Implement actual protected provisioning and update lifecycle with fixed known-folder destinations, trusted ancestor and file validation, protected executable inventory, independent release trust pin and version floor. Decide signing and key custody with the owner. Implement authenticated, bounded GUI/helper protocol, caller identity and scope, and explicit consent. Integrate protected persistent transaction state, exclusive ownership, crash recovery and selection by the authenticated protected checkpoint. Validate with disposable CI.

For the first consumer release, target a short-lived helper that handles one operation for the initiating Windows user and interactive session, then exits. Prompt in the trusted helper for the exact policy plan and recheck the plan before execution. If caller identity cannot be established, keep the operation blocked. Keep deployment centralized only around the signed installer and release artifacts. Defer a resident service, remote administration, cross-account delegation, and fleet policy management. This scope still requires every mandatory security gate.

## B — Functional Apply and Rollback
Connect only four compiled HKLM Registry64 DWORD targets to authorized transaction engine, with compatibility checks, backup and recovery prerequisites, durable intent, verification, conflict-aware reverse rollback and durable recovery progress. GUI shows clear results, no-change, blocked, conflict and recovery-required states. Do not enable unsupported editions/policies or bypass gates. Preserve standard-user UI. Real policy enforcement tests require disposable Windows environment, not primary PC.

## C — Consolidated acceptance
Exercise install/update/uninstall/cancellation, tamper and authorization negative tests, process kill and restart recovery, lock contention, storage failures, stale replay, compatibility and effective policy behavior on supported editions. Verify signed packaged artifact and exact source/hash. Resolve Home limitations transparently. Use disposable free CI and any already available test systems. Keep unverified functions disabled when interactive or physical testing is unavailable. Do not label controlled exit as crash/power-loss testing.

## D — Release
Complete beginner documentation, limitations, recovery guide, installer build and verification, version/changelog/checksums. Obtain owner approval before merging, tagging and publishing. Existing beta remains protected/read-only. Do not claim full O&O parity or all AI disabled.

Deferred: broad policy expansion, optional monitoring features, cosmetic redesign, extra standalone prototypes. Mandatory safety work is not deferred. If blocked by signing, VM availability or compatibility, present a concrete decision to owner rather than looping.

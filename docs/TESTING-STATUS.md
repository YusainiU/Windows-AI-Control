# Testing status — handover baseline 8353279

## Consumer beta and Milestone B checkpoint

Both hosted workflows passed for beta.3 installer source `8b45f7144310686849f284aeefca028de719f066`. The beta.3 regression suite covers staging, interrupted maintenance and rejection of installed mutation commands. The exact unsigned installer, checksums and review instructions are recorded in the [beta.3 release notes](release-notes-v0.1.0-beta.3.md).

The published `v0.1.0-beta.3` tag points directly to that source commit. All three public assets were downloaded over HTTPS and matched the accepted installer, original checksum file and build metadata by SHA-256. [Beta.3 pre-release](https://github.com/YusainiU/Windows-AI-Control/releases/tag/v0.1.0-beta.3)

On 28 December 2026, the owner reported **15/15 checks passed** for the standard-user **0.1.0-beta.2 → 0.1.0-beta.3** upgrade on their primary Windows PC. A separate pre-upgrade copy of all 147 application-data files had been verified.

| Area | Owner-reported checks passed |
| --- | --- |
| Installation (5/5) | Checksum matched. Setup launched without elevation. Upgrade completed without errors. The app launched and displayed 0.1.0-beta.3. |
| Application (6/6) | Audit all and Policy Preview completed. The HTML report was generated and opened. Manual policy guidance was accessible. Apply and actual Rollback were disabled. |
| Preservation and compatibility (4/4) | Existing reports and previous backups remained available. Excel and Office sign-in worked normally. Normal Windows functionality remained unaffected. |

Fresh installation, cancellation, uninstall, destructive recovery, production signing and effective policy enforcement remain outside this acceptance. The [owner checklist](beta3-owner-acceptance.md) tracks the remaining disposable desktop tests.

The protected fixture checks caller-token binding, restore-point identity in the journal, resumption and preservation of the preceding journal when starting a new transaction. Its restore-point evidence is synthetic. The GUI result formatter exercises preview, conflict and recovery states without exposing production controls.

The transaction fixture validates protected checkpoint selection, stages immutable records before publishing the current pointer and persists rollback intent and completion. Interactive UAC, approved production provisioning, effective policy enforcement and restore-point prerequisites still require acceptance.

The existing cross-process HKCU fixture terminates a live worker after it flushes intent and verifies recovery. The updated protected fixture also terminates a rollback worker after an isolated registry value has been restored and before publishing completion. Its assertions check recovery from the protected checkpoint, owner-scoped discovery of the interrupted transaction and removal from the available recovery results after completion. Physical power-loss behavior and abrupt termination of a production helper remain open.

On 28 December 2026, both hosted workflows completed successfully for `8367bc7b04b15ea8143649f7dae920326a5a230e` on `feature/consumer-experience`. The Windows PowerShell log confirmed the full regression suite. The Security contract log confirmed native self-tests, the separate isolated writer interruption, the protected rollback worker interruption and resumption, protected side-by-side staging, and the signed cross-process preview pipe. [PowerShell checks](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52334364496) · [Security contract job](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52334364438/job/161861280262)

Both hosted workflows also passed for `6e8f0f39be6117d86040e5c5b146127c496d712a`. The Security contract log confirmed the pipe checks, protected staging, detached and protected release agreement, and abrupt rollback recovery. [PowerShell checks](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52352982098) · [Security contract job](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52352982077/job/161925171880)

Both workflows passed for `590524f895d9a388f111c9e131bbe68340ef06fb`. The signed installed-helper test sent Apply, recovery discovery and Rollback through the shared coordinator. It checked all four isolated HKCU mappings, preservation of an independently substituted non-DWORD value, protected recovery discovery and rendering of the helper replies by the desktop formatter. Abrupt rollback recovery passed. The fixture uses a signed runner-only binary, a shared caller token, simulated confirmation and synthetic restore-point evidence. Production deployment, a genuine linked UAC token, WPF operation dispatch, Windows restore-point behavior and effective enforcement require separate acceptance. [PowerShell checks](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52354016530) · [Security contract job](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52354016676/job/161928687418)

## Existing evidence
- Earlier local PowerShell full regression passed: parser, catalogue, report cleanup, ADMX, essential services, compatibility baseline, consumer installer, application plan/readiness, transaction/journal/batch/persistent batch simulations. Verify current tests/Run-Tests.ps1 list.
- Earlier native build/self-tests passed on owner's Windows PC; latest native changes validated by CI, not locally. Prior readiness blocked WriteAllowed=false.
- The corrected beta.2 installer wizard completed and its update and registration were verified. The beta.3 upgrade and post-upgrade Office checks are recorded above.
- Native fixtures cover strict requests, authentication/tamper, checkpoint replay, directory/file identity, reparse/hardlink rejection, ACLs, manifest signatures, digest, isolated HKCU execution and rollback, conflict preservation, persistence and interruption.
- 476f77d same-process protected key/anchor reload and isolated registry recovery; 2d84c6c independent read-only protected record validation while writer alive; eabd65a controlled writer exit and recovery with caller-owned temporary storage and CurrentUser DPAPI; 8353279 protected directory/file ACL, digest/inventory and writable-file rejection using non-executable bytes. Latest baseline CI passed. These are separate fixtures, not a complete production security boundary.

## Safe development commands
Native Windows PowerShell, standard user, verify clean working tree and branch first:
```powershell
git status
git log -5 --oneline
dotnet build security/SecurityContract --configuration Release
dotnet run --project security/SecurityContract --configuration Release --no-build -- --self-test
dotnet run --project security/SecurityContract --configuration Release --no-build -- --installation-readiness
.\tests\Run-Tests.ps1
```
Review scripts before running; use CI for elevated --protected-storage-test and isolated registry fixture acceptance. Never elevate checkout on primary PC. Check exit codes and expected negative cases. Do not repeat local tests every commit; run consolidated acceptance.

## Outstanding

The opt-in development elevation route requires an interactive disposable Windows 11 desktop for UAC, native consent and WPF acceptance. The hosted Native AOT bootstrap probe tests signed provisioning and worker image, parent and pipe binding with a read-only request. [Interactive acceptance procedure](development-elevation-acceptance.md)

Outstanding production acceptance includes trusted provisioning and launch, signing credentials, interactive caller authorization, abrupt termination and power-loss behavior, supported-edition effective enforcement, real policy Apply/Rollback and the full installer lifecycle. The owner currently has no disposable Windows VM. Production readiness remains blocked.

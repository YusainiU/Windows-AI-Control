# Testing status — handover baseline 8353279

## Consumer beta and Milestone B checkpoint

Both hosted workflows passed for accepted beta.3 review commit `8b45f7144310686849f284aeefca028de719f066`. The beta.3 regression suite covers staging, interrupted maintenance and rejection of installed mutation commands. The [owner checklist](beta3-owner-acceptance.md) covers the exact unsigned artifact and the outstanding desktop tests.

For the authorized owner-run upgrade, the installed beta.2 marker and current-user registration were verified. The installer manifest requests normal-user execution, the exact beta.3 checksum matches, and a pre-upgrade copy of all 147 application-data files was verified. Owner-operated upgrade acceptance, fresh install, uninstall and production acceptance are tracked independently.

The protected fixture checks caller-token binding, restore-point identity in the journal, resumption and preservation of the preceding journal when starting a new transaction. Its restore-point evidence is synthetic. The GUI result formatter exercises preview, conflict and recovery states without exposing production controls.

The revised transaction fixture validates protected checkpoint selection, stages immutable records before publishing the current pointer and persists rollback intent and completion. Its interrupted rollback is a controlled fixture interruption after restoring an isolated registry value. Interactive UAC, approved production provisioning, effective policy enforcement and restore-point prerequisites still require acceptance.

The separate cross-process HKCU fixture now terminates a live worker after the worker reports that it has flushed intent, then reopens its records and verifies recovery. This covers abrupt process termination with isolated data. Power-loss behavior and abrupt termination of the protected production helper remain open.

Verified via GitHub at handover: PowerShell checks and Security contract both completed success. This is workflow-level evidence, not a fresh inspection of every job log. Check workflow definitions and actual logs before relying on specific coverage.

## Existing evidence
- Earlier local PowerShell full regression passed: parser, catalogue, report cleanup, ADMX, essential services, compatibility baseline, consumer installer, application plan/readiness, transaction/journal/batch/persistent batch simulations. Verify current tests/Run-Tests.ps1 list.
- Earlier native build/self-tests passed on owner's Windows PC; latest native changes validated by CI, not locally. Prior readiness blocked WriteAllowed=false.
- Beta2 corrected installer wizard succeeded, update and registration verified; exact latest installer not built. Fresh install/cancellation/uninstall/post-upgrade Office checks not established for corrected artifact.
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
Outstanding production acceptance includes trusted provisioning and launch, signing credentials, interactive caller authorization, abrupt termination and power-loss behavior, supported-edition effective enforcement, real policy Apply/Rollback and the full installer lifecycle. The owner currently has no disposable Windows VM. Production readiness remains blocked.

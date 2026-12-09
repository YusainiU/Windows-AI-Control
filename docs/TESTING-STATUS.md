# Testing status — handover baseline 8353279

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
Actual protected production provisioning, trusted launch, signing credentials, caller authorization, independent anti-replay, durable recovery progress, actual abrupt termination and power-loss behavior, supported edition effective enforcement, real policy Apply/Rollback, complete installer lifecycle and release acceptance. No VM available to owner. Production readiness must remain blocked until resolved. Current CI success does not establish these items.

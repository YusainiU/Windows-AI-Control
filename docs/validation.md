# Consolidated Windows validation checklist

Run from a reviewed development checkout in 64-bit Windows PowerShell. Use a disposable VM for mutations. Keep existing O&O configuration unchanged on the physical machine.

| Test | Expected |
|---|---|
| Parser and catalogue tests | Both pass on Windows PowerShell 5.1 and PowerShell 7 |
| Audit and ListPolicies | Reports and complete catalogue; no policy changes |
| All profile dry runs | No registry or package changes |
| Export/import dry run | Known IDs only; reject unknown IDs |
| Backup and restore | Original values and types restored, absent values removed |
| Recall and Copilot removal | Explicit confirmation; verify actual removal in VM |
| Check and Verify | Detect deliberately changed policy and package version |
| Install/update/uninstall | Local files only; prior app retained on update; reports preserved |
| Monitoring | Limited user task generates report; removal unregisters task |
| Home and Pro | Verify actual app behavior, not merely registry values |

Do not mark absent Copilot or Recall as successful removal. Record Windows build, edition, app versions, PowerShell version, results and redacted errors. No release until failures are resolved. Photos, Office and Explorer AI remain manual review; no claim of O&O parity.

## Final runtime gate

Use a disposable Windows 11 VM snapshot for actual policy changes and recovery. On the physical PC test only local installation, read-only monitoring, update and uninstall; preserve all reports. Confirm monitoring runs while signed in, and unregister it before update. Verify old installation directory remains after update. Do not remove Copilot or Recall on the physical PC for testing.

## Recorded development results (2026-12-03)

Windows 11 Home Single Language build 26300, Windows PowerShell 5.1: all six non-destructive runtime groups passed after monitoring ownership correction. Recommended 9/9, Maximum 12/12, Privacy 13/19 registry matches; enforcement unverified. Monitoring ran with exit code 0 and generated a report; corrected XML/SID ownership check removed the task. Staged update retained previous files, uninstall preserved reports directory, reinstall succeeded. GitHub workflow 14 passed. Actual mutation, restoration and removal remain untested.

## Controlled mutation test (disposable VM only)

1. Snapshot a Windows 11 VM; use an administrator session and a reviewed checkout. Run tests/Run-Tests.ps1.
2. Audit and backup. Record the original AdvertisingId policy existence, value and type. If already at target, choose a fresh VM baseline instead.
3. Run -Action Apply -Profile Custom -Feature AdvertisingId -WhatIf, then repeat without -WhatIf. Record the generated backup.json path. Check the registry and Check -Profile Custom -Feature AdvertisingId.
4. Run -Action Restore -Backup <generated backup.json> -WhatIf, then repeat without -WhatIf. Compare original existence, type and value; inspect changes.log. Restore the VM snapshot if anything differs.
5. In separate snapshots with Copilot installed and Recall available, preview and perform each removal only after explicit confirmation. Verify package/provisioning and optional feature state after restart. Never treat an absent feature as a successful removal test. Restore snapshots afterward.
6. Record edition/build and actual feature behavior; registry matching alone is not enforcement evidence.

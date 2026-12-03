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

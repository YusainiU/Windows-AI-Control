# Windows AI Control

**Your computer. Your privacy. Your choice.**

A free, open-source Windows 11 application for inspecting AI and privacy settings and previewing restrictions. No programming experience is needed for normal graphical installation.

> **Protected beta:** Installing this application does not disable AI features. The desktop Apply button is disabled while actual changes and recovery undergo further testing.

## Download and install — step by step

### 1. Download
Visit the [official download page](https://github.com/YusainiU/Windows-AI-Control/releases). Find v0.1.0-beta.1 and download **Windows-AI-Control-v0.1.0-beta.1.zip** under Assets. Do not choose Source code. If the ZIP is not listed, the release is not yet available; do not download unofficial copies.

### 2. Find the download
Open File Explorer (the folder icon on your taskbar), select Downloads, and find the ZIP file.

### 3. Extract the files
Right-click the ZIP, select **Extract All**, then **Extract**. Open the extracted folder and the Windows-AI-Control-v0.1.0-beta.1 folder inside it, if present. Keep the extracted folder for future maintenance.

### 4. Open setup
Double-click **Setup.cmd** (Windows may show it as Setup). Use your normal Windows account, not Run as administrator. The installer is unsigned; if Windows blocks it, do not disable security protections or bypass warnings blindly. See [installation help](docs/beta-installation-faq.md) or ask for help.

### 5. Install
Click **Install**, then **Yes** to confirm. Wait for the status box to report Installed. If an error appears, stop and seek help.

### 6. Create shortcuts
Click **Create shortcuts**. This creates desktop and Start menu shortcuts.

### 7. Open the app
Click **Launch**, or use the Windows AI Control shortcut. You can close setup once the application opens.

## Your first scan
Open Policies and click **Audit all**. Review the results when the scan finishes. Matching settings do not necessarily mean Windows enforces them. Select individual policies and preview proposed changes. Auditing and previewing do not change Windows policies.

## Update or uninstall
For an update, close the app, disable scheduled monitoring if enabled, download and extract the new release into a separate folder, open Setup.cmd and click Update. Confirm and wait for success before launching.
To uninstall, close the app, open Setup.cmd from a separate extracted release folder, click Uninstall and confirm. Reports, backups and Windows policy values are retained.

## Help and further reading
- [Installation troubleshooting](docs/beta-installation-faq.md)
- [Release notes and limitations](docs/release-notes-v0.1.0-beta.1.md)
- [Report a problem](https://github.com/YusainiU/Windows-AI-Control/issues) — remove personal information and credentials before sharing reports.
- [Technical and developer reference](docs/technical-reference.md) — command-line examples, policy catalogue and development notes.

No subscription or registration is required. Windows 11 and built-in Windows PowerShell 5.1 are required. Independent project, not affiliated with Microsoft or O&O Software. [GPL v3 licence](LICENSE).

## Developer command reference
The following action names are retained for developer navigation and automated documentation checks. See the [technical reference](docs/technical-reference.md) for details.

## Complete command reference

| Action | Purpose |
|---|---|
| `Menu` | Interactive menu |
| `Audit` | Read-only inventory; writes reports |
| `ListPolicies` | List policy IDs and compatibility |
| `Apply` | Preview profile changes |
| `Disable` | Alias for Apply; select IDs |
| `RemoveApps` | Preview standalone Copilot removal |
| `RemoveRecall` | Preview Recall payload removal |
| `Backup` | Save policy values; optional restore point |
| `Restore` | Preview registry rollback |
| `Verify` | Compare with earlier audit |
| `Check` | Report target drift |
| `EnableMonitoring` | Preview daily scheduled report |
| `DisableMonitoring` | Preview task removal |
| `ExportProfile` | Export policy IDs |
| `ImportProfile` | Preview imported profile |

```powershell
# Interactive menu
.\windows-ai-control.ps1 -Action Menu

# Read-only inventory; writes reports
.\windows-ai-control.ps1 -Action Audit

# List policy IDs and compatibility
.\windows-ai-control.ps1 -Action ListPolicies

# Preview profile changes
.\windows-ai-control.ps1 -Action Apply -Profile Recommended -WhatIf

# Alias for Apply; select IDs
.\windows-ai-control.ps1 -Action Disable -Feature NotepadAI -WhatIf

# Preview standalone Copilot removal
.\windows-ai-control.ps1 -Action RemoveApps -WhatIf

# Preview Recall payload removal
.\windows-ai-control.ps1 -Action RemoveRecall -WhatIf

# Save policy values; optional restore point
.\windows-ai-control.ps1 -Action Backup -CreateRestorePoint

# Preview registry rollback
.\windows-ai-control.ps1 -Action Restore -Backup 'C:\path\backup.json' -WhatIf

# Compare with earlier audit
.\windows-ai-control.ps1 -Action Verify -Backup 'C:\path\audit.json'

# Report target drift
.\windows-ai-control.ps1 -Action Check -Profile Privacy

# Preview daily scheduled report
.\windows-ai-control.ps1 -Action EnableMonitoring -Profile Recommended -WhatIf

# Preview task removal
.\windows-ai-control.ps1 -Action DisableMonitoring -WhatIf

# Export policy IDs
.\windows-ai-control.ps1 -Action ExportProfile -Profile Recommended -ProfileFile recommended.json

# Preview imported profile
.\windows-ai-control.ps1 -Action ImportProfile -ProfileFile recommended.json -WhatIf
```

Replace example paths with actual report paths. Keep `-WhatIf` for preview; do not perform experimental mutations on a primary PC. Recall and Copilot removal require typed confirmation. Audit, Check and Verify write reports, not policy changes.


## Mandatory System Restore protection (beta)

Actual Apply/Disable, ImportProfile, Restore, RemoveApps and RemoveRecall operations require a newly created and independently enumerated restore point before mutation. Failure aborts the operation. No automatic change to System Protection or Windows restore point frequency limits is made. Windows may limit creation to once per 24 hours. Restore can reuse the verified original point recorded beside the selected backup.json after explicit REUSE confirmation. This point predates the original change and is not a fresh snapshot of the pre-rollback state. A fresh registry backup is still saved. If the record is absent a new point is required; if present but invalid or expired, rollback aborts. Use native recovery or trusted manual recovery if needed. Backup remains read-only unless -CreateRestorePoint is explicitly supplied. Use elevated Windows PowerShell 5.1; native System Restore commands may not be available in PowerShell 7.

- `-Action ListRestorePoints`: enumerate available points; an empty list does not prove System Protection is disabled.
- `-Action NewRestorePoint`: create a point and save restore-point.json in a new report directory.
- `-Action DeleteRestorePoint -RestorePointRecord <path>`: match sequence, description, creation time and computer, then require DELETE confirmation. Records are local and not authenticated; only use trusted records. No automatic deletion.
- `-Action OpenSystemRestore`: open the native Windows recovery wizard; the user controls recovery and restart.

System Restore does not guarantee recovery of removed apps or deleted Recall data. Native creation/deletion and recovery remain untested. Do not test deletion or recovery on a primary PC until validated. See https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.management/checkpoint-computer and https://learn.microsoft.com/en-us/windows/win32/sr/srremoverestorepoint.


.\scripts\Install.ps1 -WhatIf
.\scripts\Install.ps1
Monitoring runs daily at 09:00 while the current user is signed in, with limited privileges; it writes reports only. No automatic reapplication or notifications. Use a stable local installation, not WSL. Disable monitoring before replacing the installation. To update, disable monitoring, review a fresh checkout outside the installed directory, then run Update.ps1 from that checkout. It stages the files, runs catalogue and parser checks, and retains the previous application directory. It does not change Windows policies or backups. Close other application sessions before updating. Re-enable monitoring manually if desired.
.\scripts\Update.ps1 -WhatIf
.\scripts\Update.ps1
.\scripts\Uninstall.ps1 -WhatIf
.\scripts\Uninstall.ps1
Run ` .\\tests\\Run-Tests.ps1` from a reviewed local checkout for consolidated automated checks. The Windows 11 Home installation, audit, monitoring, update and uninstall lifecycle passed on 3 December 2026. Actual registry mutation/restore and Copilot/Recall removal remain pending disposable-VM validation. See [validation checklist](docs/validation.md). This is not a full O&O ShutUp10++ replacement.
- `-Action ProtectionStatus`: enumerate recovery points without asserting that System Protection is enabled.
`-Action PreviewPolicy` creates a read-only report of selected eligible policies, including those already matching. No policy mutation is performed. Desktop Audit, Check, Preview and Backup use isolated report directories; the Summary tab shows structured policy rows, while Diagnostics retains engine output. Open HTML report opens the report associated with the current operation. Recovery operations without structured reports retain textual summaries. Native desktop validation of this update is pending.
Actual CLI policy changes, app removal, registry restoration and restore point creation/deletion now require explicit `-AllowExperimentalChanges`; this is an opt-in safety gate, not a security sandbox. Do not use it on a primary PC. WhatIf and read-only reports remain available. Registry backups created by Backup now include eligible policies only; older backups containing manual-review entries can be previewed but cannot be restored as-is. The native System Restore wizard remains an external Windows tool. Elevated execution trusts the reviewed local checkout and its catalogue; do not run untrusted or modified copies. HKCU refers to the executing account, including when alternate administrator credentials are used.

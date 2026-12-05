# Technical reference — historical development notes

Current installation instructions are in the [README](../README.md). Historical notes below may describe superseded behavior; the protected beta safety gates take precedence. Actual GUI mutations are disabled, CLI mutations require explicit experimental opt-in and verified recovery prerequisites.

Open-source Windows 11 PowerShell utility for auditing and restricting AI and privacy features. Development preview, not a stable release or full O&O ShutUp10++ replacement.

## Requirements and installation

Use 64-bit Windows PowerShell 5.1 on Windows 11. PowerShell 7 and Windows Home enforcement remain unverified. Run system changes as administrator using the intended user account (HKCU applies to that account). Review the checkout before execution. Do not globally relax execution policy.

```powershell
 git clone https://github.com/YusainiU/Windows-AI-Control.git
 cd Windows-AI-Control
 # For this development preview only:
 git switch feature/comprehensive-ai-privacy-control
 .\tests\Test-Parser.ps1
 .\tests\Test-Catalog.ps1
 .\windows-ai-control.ps1 -Action Audit
```

From WSL, launch `powershell.exe` to run Windows commands; Linux pwsh cannot manage Windows registry. For scheduled monitoring, install a reviewed local Windows copy.

```powershell
.\scripts\Install.ps1 -WhatIf
.\scripts\Install.ps1
Set-Location "$env:LOCALAPPDATA\Windows-AI-Control-App"
```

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

Replace example paths with actual report paths. Remove `-WhatIf` only after reviewing the proposed operation. Recall and Copilot removal require typed confirmation. Audit, Check and Verify write reports, not policy changes.

## Parameters

| Parameter | Meaning |
|---|---|
| `-Action` | Action above; defaults to Menu |
| `-Profile` | Recommended (default), Maximum, Privacy, Custom |
| `-Feature` | Comma-separated policy IDs; overrides named profile selection |
| `-Backup` | backup.json for Restore; audit.json for Verify |
| `-ProfileFile` | JSON file for export/import |
| `-OutputDirectory` | Report root; defaults to `$env:LOCALAPPDATA\Windows-AI-Control` |
| `-CreateRestorePoint` | Attempt Windows restore point during backup; failure warns and does not stop operation |
| `-WhatIf` | Preview operations without applying changes |
| `-Confirm` | PowerShell ShouldProcess confirmation |

## Profiles

Recommended: selected AI restrictions. Maximum: Recommended plus Recall and Edge sidebar restrictions. Privacy: Recommended plus privacy restrictions (not Maximum). Custom: explicit IDs. Review-only policies are skipped in all profiles. No profile automatically removes apps or optional feature payloads.

```powershell
.\windows-ai-control.ps1 -Action Apply -Profile Maximum -WhatIf
.\windows-ai-control.ps1 -Action Apply -Profile Privacy -WhatIf
.\windows-ai-control.ps1 -Action Apply -Profile Custom -Feature NotepadAI,PaintCreator -WhatIf
.\windows-ai-control.ps1 -Action ExportProfile -Profile Custom -Feature NotepadAI,PaintCreator -ProfileFile custom.json
```

## Policy catalogue

| ID | Registry value | Target | Profile | Status |
|---|---|---:|---|---|
| `RecallSnapshots` | [DisableAIDataAnalysis](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 1 | Maximum | Eligible; enforcement unverified |
| `Recall` | [AllowRecallEnablement](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 0 | Maximum | Eligible; enforcement unverified |
| `ClickToDo` | [DisableClickToDo](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 1 | Recommended | Eligible; enforcement unverified |
| `LegacyCopilot` | [TurnOffWindowsCopilot](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 1 | Recommended | Eligible; enforcement unverified |
| `StartWebSuggestions` | [DisableSearchBoxSuggestions](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-search) | 1 | Privacy | Eligible; enforcement unverified |
| `EdgeSidebar` | [HubsSidebarEnabled](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/hubssidebarenabled) | 0 | Maximum | Eligible; enforcement unverified |
| `EdgeCompose` | [ComposeInlineEnabled](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/composeinlineenabled) | 0 | Recommended | Eligible; enforcement unverified |
| `EdgeAIHistory` | [EdgeHistoryAISearchEnabled](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/edgehistoryaisearchenabled) | 0 | Recommended | Eligible; enforcement unverified |
| `EdgeAIAPIs` | [BuiltInAIAPIsEnabled](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/builtinaiapisenabled) | 0 | Recommended | Eligible; enforcement unverified |
| `AdvertisingId` | [DisabledByGroupPolicy](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 1 | Privacy | Eligible; enforcement unverified |
| `TailoredExperiences` | [DisableTailoredExperiencesWithDiagnosticData](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-experience) | 1 | Privacy | Eligible; enforcement unverified |
| `Telemetry` | [AllowTelemetry](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-system) | 1 | Privacy | Review only |
| `ConsumerFeatures` | [DisableWindowsConsumerFeatures](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-experience) | 1 | Privacy | Eligible; enforcement unverified |
| `CloudSearch` | [AllowCloudSearch](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-search) | 0 | Privacy | Eligible; enforcement unverified |
| `ActivityPublishing` | [PublishUserActivities](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 0 | Privacy | Eligible; enforcement unverified |
| `ActivityUpload` | [UploadUserActivities](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 0 | Privacy | Eligible; enforcement unverified |
| `PaintCreator` | [DisableImageCreator](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 1 | Recommended | Eligible; enforcement unverified |
| `PaintCocreator` | [DisableCocreator](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 1 | Recommended | Eligible; enforcement unverified |
| `NotepadAI` | [DisableAIFeatures](https://learn.microsoft.com/en-us/windows/client-management/manage-notepad?tabs=reg) | 1 | Recommended | Eligible; enforcement unverified |
| `PaintGenerativeFill` | [DisableGenerativeFill](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 1 | Recommended | Eligible; enforcement unverified |
| `SettingsAgent` | [DisableSettingsAgent](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai) | 1 | Recommended | Review only |
| `EdgeCopilot` | [EdgeCopilotEnabled](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/edgecopilotenabled) | 0 | Recommended | Review only |
| `VoiceActivation` | [LetAppsActivateWithVoice](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 2 | Privacy | Eligible; enforcement unverified |
| `VoiceAboveLock` | [LetAppsActivateWithVoiceAboveLock](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 2 | Privacy | Eligible; enforcement unverified |
| `ActivityFeed` | [EnableActivityFeed](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 0 | Privacy | Eligible; enforcement unverified |
| `OnlineSpeech` | [AllowInputPersonalization](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 0 | Custom | Eligible; enforcement unverified |
| `CrossDeviceClipboard` | [AllowCrossDeviceClipboard](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 0 | Custom | Eligible; enforcement unverified |
| `AccountInfo` | [LetAppsAccessAccountInfo](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) | 2 | Custom | Eligible; enforcement unverified |

## Backup, recovery and reports

Changes save a baseline first. Each run creates a GUID directory containing audit.json, audit.txt and audit.html; mutation runs also save backup.json and may write changes.log. Restore only accepts known policy paths and matching computer/user. Verify requires matching elevation too. JSON includes computer and SID; redact before sharing. Registry rollback cannot restore deleted Recall snapshots or reinstall removed apps. Restore points are optional and not guaranteed. Reboot or restart affected apps when required.

## Monitoring, updating and uninstalling

Monitoring runs daily at 09:00 while the current user is signed in, with limited privileges; it writes reports only. No automatic reapplication or notifications. Use a stable local installation, not WSL. Disable monitoring before replacing the installation. To update, disable monitoring, review a fresh checkout outside the installed directory, then run Update.ps1 from that checkout. It stages the files, runs catalogue and parser checks, and retains the previous application directory. It does not change Windows policies or backups. Close other application sessions before updating. Re-enable monitoring manually if desired.

```powershell
.\scripts\Update.ps1 -WhatIf
.\scripts\Update.ps1
```

If replacement fails, the updater attempts to restore the previous application directory. If necessary, manually rename the retained previous directory back to Windows-AI-Control-App after closing sessions and disabling monitoring.

```powershell
.\windows-ai-control.ps1 -Action DisableMonitoring
.\scripts\Uninstall.ps1 -WhatIf
.\scripts\Uninstall.ps1
```

Uninstall removes the local application and current-user monitoring, not policies or backups. Restore separately if desired. Existing installations are not overwritten.

## Safety and testing

Use a disposable VM for real changes and removal tests. Do not disable Defender, Firewall, Update, WSL, local search or servicing infrastructure. Home may ignore administrative policies; configured registry values do not prove enforcement. Photos, Office, Explorer AI, Settings AI and third-party AI are not comprehensively controlled. Existing O&O settings are not reset. See [development notes](./expanded-preview.md). Automated checks and runtime validation are pending.

## Licence and contributions

[GPL v3](../LICENSE). Independent project, not affiliated with Microsoft. Report issues with Windows build, edition, PowerShell version and redacted diagnostics.

## Consolidated validation

See [Windows validation checklist](./validation.md). Automated checks also verify that README covers every declared action and installation utility.

Mutation runs retain `before.json` as the original audit, separately from the final `audit.json`. Use matching elevation when comparing audits.

## Runtime testing notes and FAQ

Windows PowerShell may prompt for trust when scripts run from a WSL UNC path. Review the scripts and choose Run once, or use a reviewed local Windows checkout. Do not relax the global execution policy. Check reports show matching and differing eligible registry values, not verified policy enforcement. Removal previews enumerate actual removable Copilot packages and skip when none are found. Recall and Edge sidebar warnings appear only when those policies need changes.

Non-destructive Windows 11 Home testing confirmed profile export/import preview, 28-record backup creation, restoration preview, audit verification execution, profile checks and menu display. Actual mutation, rollback, installation and monitoring remain to be tested.

## Installation ownership and recovery safeguards

New installations are staged and validated before publication. Update and uninstall require the `.windows-ai-control-install` ownership marker created by the installer. Older preview installations without this marker require manual review and migration: disable monitoring, retain the old folder under a different name, then install from a reviewed checkout. Do not manually add a marker to an unknown directory. Monitoring registration refuses existing task names rather than replacing tasks. Unregistration checks task description, principal and action shape; ambiguous tasks require manual review. Restore previews list saved values and reject empty or duplicate backup records. These checks do not authenticate a backup file; use only your own trusted backups.

Restore validates and converts all saved registry values before any writes. Custom menu selection displays eligible IDs and targets; application previews show compatibility notes. Registry conversion regression tests are included in Test-Catalog.ps1. These are conversion tests, not actual registry rollback tests.

### Monitoring ownership troubleshooting

If monitoring removal refuses ownership, inspect `Export-ScheduledTask` for the current user's task. Ownership validation resolves account names to SIDs and checks the exported XML description, principal, executable and read-only arguments. Do not remove unrelated tasks or bypass the ownership check. Update and uninstall remain blocked until monitoring is removed.

## Release validation status

Run ` .\\tests\\Run-Tests.ps1` from a reviewed local checkout for consolidated automated checks. The Windows 11 Home installation, audit, monitoring, update and uninstall lifecycle passed on 3 December 2026. Actual registry mutation/restore and Copilot/Recall removal remain pending disposable-VM validation. See [validation checklist](./validation.md). This is not a full O&O ShutUp10++ replacement.

### Release candidate policy restrictions

ConsumerFeatures, TailoredExperiences, CloudSearch and StartWebSuggestions are audit-only pending independent ADMX mapping verification. Privacy now selects 15 eligible settings rather than 19. Existing exported profiles skip manual-review entries with warnings. See [policy review](./policy-review.md). Existing registry settings are not changed by updating the catalogue.

## Mandatory System Restore protection (beta)

Actual Apply/Disable, ImportProfile, Restore, RemoveApps and RemoveRecall operations require a newly created and independently enumerated restore point before mutation. Failure aborts the operation. No automatic change to System Protection or Windows restore point frequency limits is made. Windows may limit creation to once per 24 hours. Restore can reuse the verified original point recorded beside the selected backup.json after explicit REUSE confirmation. This point predates the original change and is not a fresh snapshot of the pre-rollback state. A fresh registry backup is still saved. If the record is absent a new point is required; if present but invalid or expired, rollback aborts. Use native recovery or trusted manual recovery if needed. Backup remains read-only unless -CreateRestorePoint is explicitly supplied. Use elevated Windows PowerShell 5.1; native System Restore commands may not be available in PowerShell 7.

- `-Action ListRestorePoints`: enumerate available points; an empty list does not prove System Protection is disabled.
- `-Action NewRestorePoint`: create a point and save restore-point.json in a new report directory.
- `-Action DeleteRestorePoint -RestorePointRecord <path>`: match sequence, description, creation time and computer, then require DELETE confirmation. Records are local and not authenticated; only use trusted records. No automatic deletion.
- `-Action OpenSystemRestore`: open the native Windows recovery wizard; the user controls recovery and restart.

System Restore does not guarantee recovery of removed apps or deleted Recall data. Native creation/deletion and recovery remain untested. Do not test deletion or recovery on a primary PC until validated. See https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.management/checkpoint-computer and https://learn.microsoft.com/en-us/windows/win32/sr/srremoverestorepoint.

## Desktop interface preview

From the installed native Windows folder, double-click Launch-GUI.cmd and approve elevation. The WPF interface uses Windows PowerShell 5.1 in STA mode. No permanent execution policy changes are made. The preview runs a hidden noninteractive engine process and displays results in the window. Registry restore supports preview and confirmed execution for eligible non-Recall backups, deletion is disabled, and Recall-related Apply is blocked. The existing CLI remains available. The grid displays live registry match status; use Check for a full report. GUI runtime testing is pending.

Desktop update: live registry status, text filtering, hidden noninteractive engine process, integrated results and progress, and recovery enumeration diagnostics. Diagnostics do not prove System Protection is enabled. Registry rollback supports explicit graphical confirmation; deletion remains disabled. Close is blocked during engine execution. Native GUI smoke testing remains required.

- `-Action ProtectionStatus`: enumerate recovery points without asserting that System Protection is enabled.
- `-ConfirmRollbackReuse`: explicitly authorize reuse of the original verified recovery point for registry rollback. The GUI asks for confirmation before supplying this switch. No bypass of restore point verification is provided.

The Recovery tab can open native System Protection settings. The About tab identifies the development preview and licence. GUI rollback excludes Recall and manual-review policies. Native GUI and rollback testing remain pending.

## Graphical setup (development preview)

Double-click Setup.cmd from a separate reviewed native Windows checkout. Install, Update and Uninstall use the existing lifecycle scripts. Close the installed GUI before maintenance. Create shortcuts explicitly after installation; matching shortcuts are removed by graphical uninstall. Existing unrelated shortcuts are not overwritten. The setup runs without elevation; Launch requests elevation separately. The setup window may be temporarily unresponsive during maintenance. The VERSION file identifies the planned beta, not a published release. A stock Windows icon is used pending custom branding. Native setup testing is pending. Do not run setup from the installed directory for update or uninstall.

## Pre-testing safety gate

The desktop preview disables Apply, actual registry rollback, restore point creation and deletion. Audit, Check, policy preview, registry backup and recovery enumeration remain available. Native Windows recovery and System Protection dialogs are user-controlled. The CLI remains a development tool; do not use its mutation actions on a primary PC pending validation. The 21 eligible catalogue entries are not independently verified mappings. See docs/policy-review.md and docs/desktop-validation.md.

## First desktop smoke test

Use a separate native Windows checkout (not a WSL UNC path). In the reviewed feature branch, double-click Setup.cmd, choose Install (or Update if already installed), Create shortcuts, then Launch. If execution policy blocks scripts, do not permanently weaken it; report the error. The desktop preview includes a custom vector shield header; shortcuts still use a stock Windows icon. Follow docs/desktop-validation.md. Do not execute CLI mutation actions.

### Structured desktop results

`-Action PreviewPolicy` creates a read-only report of selected eligible policies, including those already matching. No policy mutation is performed. Desktop Audit, Check, Preview and Backup use isolated report directories; the Summary tab shows structured policy rows, while Diagnostics retains engine output. Open HTML report opens the report associated with the current operation. Recovery operations without structured reports retain textual summaries. Native desktop validation of this update is pending.

Desktop results now distinguish eligible matches, differences and manual-review entries, show colour-coded status and selected-policy registry details, and expose discovered apps, provisioned packages, optional features and tasks in a separate table. Preview does not scan components. Descriptions are candidate policy labels, not verified enforcement claims.

HTML reports now use encoded tables, eligible-policy counts, separate component sections and print CSS. Open HTML report / Print opens the local report in the default browser; use its Print or Save as PDF function. JSON and text exports remain available. Restore point enumeration produces a structured inventory in Discovered components. Native testing remains pending.

Desktop worker completion uses an explicit numeric completion file with native exit-code fallback, text output and suppressed progress records. Missing completion status is not treated as success. Audit all scans the entire catalogue; use Custom and Preview for selected policies. Native regression retest required.

For Custom, tick the Select checkboxes beside eligible policies. The selection summary lists IDs and count; selections persist in memory across search, refresh and profile switches, until Clear selection or closing the app. Check and Preview use these IDs, not highlighted rows. Audit all scans the full catalogue. Native validation pending.

## Protected beta security boundary

Actual CLI policy changes, app removal, registry restoration and restore point creation/deletion now require explicit `-AllowExperimentalChanges`; this is an opt-in safety gate, not a security sandbox. Do not use it on a primary PC. WhatIf and read-only reports remain available. Registry backups created by Backup now include eligible policies only; older backups containing manual-review entries can be previewed but cannot be restored as-is. The native System Restore wizard remains an external Windows tool. Elevated execution trusts the reviewed local checkout and its catalogue; do not run untrusted or modified copies. HKCU refers to the executing account, including when alternate administrator credentials are used.

Installer lifecycle scripts reject reparse points in existing source and LOCALAPPDATA ancestors and validate staged trees before executing tests. Redirected profile directories may therefore be unsupported. These checks do not eliminate filesystem races or establish trust in user-writable scripts. System Restore requires native Windows PowerShell 5.1. Use only a reviewed checkout; elevated execution from a per-user installation remains a release risk.

### Standard-user desktop preview

The default desktop shortcut no longer requests administrator elevation. Audit covers all catalogue entries but app inventory is current-user only and provisioning/optional features are skipped, with explicit audit warnings. Recovery enumeration, backup, rollback preview and native recovery wizard buttons are disabled in standard-user sessions. System Protection can still open the native Windows UI. For development-only elevated inspection use a reviewed checkout in an explicitly elevated Windows PowerShell 5.1 session; do not elevate a user-writable installed copy. No privileged helper is provided yet. All mutation gates remain in place.

### Local ADMX evidence inspection

Run from native Windows PowerShell, without elevation:

```powershell
$result = .\scripts\Inspect-Admx.ps1
$result.Policies | Format-Table Id,Status -AutoSize
$result.Warnings
$result | ConvertTo-Json -Depth 10 | Set-Content -Encoding UTF8 .\admx-evidence.json
```

Optional -TemplateDirectory points to a separately obtained template folder (e.g. Edge). The inspector reads XML with DTD and external resolution disabled. It compares scope, key, value name and explicit decimal candidates; it does not interpret every ADMX construct, establish policy semantics, or certify enforcement. Missing templates are not evidence of unsupported policies. No registry or Group Policy writes. See https://learn.microsoft.com/en-us/windows/client-management/understanding-admx-backed-policies.

### Report cleanup

Use Reports and monitoring > Clean reports older than 30 days in the standard-user desktop. CLI: ` .\scripts\Clean-Reports.ps1 -Preview ` lists candidates; ` .\scripts\Clean-Reports.ps1 -OlderThanDays 30 -WhatIf ` previews deletion; omit WhatIf to request confirmation. Only GUID-named ordinary audit folders under the default report root (including desktop GUID containers) with exclusively audit.json/html/txt files older than the cutoff qualify. Backups, recovery records, unknown files, links and nested folders are excluded. Empty desktop containers are retained. Deletion is permanent; no scheduled cleanup. Do not run elevated or concurrently with other report operations.

The desktop now offers retention choices of 7, 14, 30, 90 or 365 days, a cleanup preview with reclaimable storage, and a local ADMX inspection button. ADMX results are textual evidence only. Cleanup is restricted to the paths approved in the confirmation scan. The fixture regression test uses an isolated temporary LOCALAPPDATA, not real reports.

### Essential service compatibility

Windows AI Control does not target Office authentication, activation or licensing. A user reported Office sign-in restored after correcting SignInOptions=3; the originating application was not established. The read-only Check Office sign-in button (or scripts/Check-OfficeSignIn.ps1) inspects common Office 15/16 user and machine policy/preferences locations. It is not a comprehensive authentication diagnosis, does not determine effective policy precedence and does not change settings. Managed restrictions should be reviewed with the administrator. The catalogue now requires exact approved path/name/target triples; additions require a code review. This does not guarantee that approved policies have no indirect compatibility effects.

### System compatibility

The System compatibility tab and `scripts/Check-SystemCompatibility.ps1` provide read-only observations of Office sign-in settings, Microsoft account restrictions, authentication/licensing/update/security services, firewall profiles, Defender real-time protection and WSL service presence. Stopped or missing optional services are not proof of failure. No sign-in attempts, license verification, network tests or repairs are performed. Standard-user queries may be unavailable. The checks are synchronous and may temporarily delay the desktop.

System compatibility now supports Save baseline / report and Compare baseline. Comparison takes a fresh snapshot, identifies added, missing, changed and unchanged observations, and rejects mismatched computer/user identity. Baselines contain computer name and SID; keep private or redact before sharing. Saving after comparison saves current observations, not the difference table. No automatic repair is performed.

After comparing a compatibility baseline, Export comparison CSV saves the displayed differences for review. The JSON baseline is machine/user-specific and includes computer name and SID. Review all exports before sharing. Comparison reports do not establish which program caused a change.

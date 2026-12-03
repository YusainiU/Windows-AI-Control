# Expanded development preview

Run in elevated Windows PowerShell 5.1 (64-bit). No O&O dependency.

```powershell
.\tests\Test-Catalog.ps1
.\windows-ai-control.ps1 -Action Audit
.\windows-ai-control.ps1 -Action Apply -Profile Recommended -WhatIf
.\windows-ai-control.ps1 -Action Apply -Profile Maximum -WhatIf
.\windows-ai-control.ps1 -Action Apply -Profile Privacy -WhatIf
.\windows-ai-control.ps1 -Action Apply -Profile Custom -Feature ClickToDo -WhatIf
.\windows-ai-control.ps1 -Action Backup
```

Recommended excludes Recall changes and the Edge sidebar. Maximum includes those and requires explicit confirmation for Recall. Privacy includes recommended plus privacy controls. Review-only entries are never applied. Catalogue source links are research starting points, not proof of applicability. Home edition may ignore policies. Telemetry is review-only because setting a fixed level could weaken an existing restriction. Paint and Notepad candidate mappings require validation. Photos, Office, AI Settings, Explorer AI and scheduled task changes remain manual review. No automatic monitoring is implemented; use Verify with an earlier audit.json. Backup and Restore cover registry values only, not removed packages or Recall data. Reports in JSON retain computer/user identity for baseline checks; text and HTML omit those fields. No claim of full O&O parity. Test in a VM before real changes. Existing restrictions are not reset.

The policy catalogue and profile selector are separate from the existing execution engine. Windows runtime tests are pending.

### Additional validation

Paint Cocreator mapping corrected to the Microsoft-documented CurrentVersion policy path. Edge built-in website AI APIs policy documented for Edge 138+. Home enforcement is not established. `-Action Check -Profile Recommended` provides read-only profile drift reporting; no scheduled monitoring is installed. Other candidate mappings remain review-only.

## Monitoring preview
Copy the complete reviewed repository to a stable local Windows directory (not WSL) before enabling monitoring. Run from the intended Windows user account. EnableMonitoring registers a daily 09:00 task running at limited privilege while that user is signed in; it only writes Check reports, does not reapply settings or send notifications. DisableMonitoring removes the task. Use -WhatIf first. Non-elevated reports have limited package/feature discovery. No execution-policy bypass is used. Review Task Scheduler history if reports are missing.

Paint Image Creator and Generative Fill now use the documented Paint policy path. Settings agent and Edge Copilot remain review-only. ComposeInlineEnabled applies to eligible commercial accounts. Sources: https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai and https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/composeinlineenabled.

## Notepad and additional privacy controls
Notepad uses HKLM:\SOFTWARE\Policies\WindowsNotepad, DisableAIFeatures=1 (Notepad 11.2503.16.0+, Windows 11 22H2+). Edge history AI search is disabled by EdgeHistoryAISearchEnabled=0 on supported profiles; Microsoft-account profiles are excluded by Edge. EdgeCopilotEnabled is mobile-only and never applied. Privacy adds voice activation restrictions (value 2); this can affect voice workflows. See the catalogue for Microsoft sources. ListPolicies displays policy IDs and compatibility notes. Home enforcement remains unverified.

## Portable profiles and local installation
ExportProfile -Profile Recommended -ProfileFile profile.json saves only policy IDs. ImportProfile -ProfileFile profile.json -WhatIf previews application; imported files cannot supply registry paths or values. Custom-only controls include online speech, clipboard sync and account information; these may break workflows. ActivityFeed is included in Privacy. Sources: https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy. Run scripts/Install.ps1 from a reviewed checkout to copy to LOCALAPPDATA/Windows-AI-Control-App. Existing installations are not overwritten. Disable monitoring before replacing an installation. Uninstall.ps1 removes app files and current-user monitoring, not policies or reports. Restore policies separately before uninstalling if desired. All install and uninstall operations support WhatIf. Windows Home enforcement remains unverified.

# Windows AI Control

An open-source PowerShell utility designed to audit, disable and remove supported Windows 11 AI features while preserving system stability and user control.

## Development status

Initial implementation available. Windows runtime testing is pending; this is a development version, not a stable release.

## Features

- Windows edition and build detection.
- Audit AI policies, installed and provisioned applications, optional features and scheduled tasks.
- Restrict Recall, Click to Do, Copilot and Edge AI integration through supported policies.
- Selective application removal and dry-run previews.
- Configuration backups, optional system restore points and policy rollback.
- HTML, JSON and text reports.
- Post-update audit comparison.
- Protect Windows Defender, Firewall, Update, local search, WSL, drivers and servicing infrastructure.

## Requirements

Windows 11 and Windows PowerShell 5.1. PowerShell 7 compatibility is pending validation. Administrator privileges are required for system-wide changes. Feature availability depends on Windows edition, build and hardware.

## Installation

```powershell
git clone https://github.com/YusainiU/Windows-AI-Control.git
cd Windows-AI-Control
```

Review the source before running it. Open PowerShell as Administrator for elevated operations.

## Usage

```powershell
# Interactive menu
.\windows-ai-control.ps1

# Audit without changing Windows
.\windows-ai-control.ps1 -Action Audit

# Preview changes
.\windows-ai-control.ps1 -Action Disable -WhatIf
.\windows-ai-control.ps1 -Action RemoveApps -WhatIf
```

| Action | Purpose |
| --- | --- |
| Audit | Discover AI-related components |
| Disable | Apply supported AI policies |
| RemoveApps | Remove standalone Copilot applications |
| RemoveRecall | Disable Recall optional feature |
| Restore | Restore backed-up policies |
| Verify | Compare with previous audit |

Additional options include `-CreateRestorePoint`, `-Feature` and `-WhatIf`. Reports and backups are intended to reside under `%LOCALAPPDATA%\Windows-AI-Control\`.

## Safety and limitations

Audit first, review dry-run output and maintain a separate system backup. Disabling Recall can permanently delete snapshots. Registry rollback cannot restore deleted snapshots or automatically reinstall removed applications. Policy enforcement depends on Windows edition and build. Windows updates may reintroduce components. Embedded AI in Paint, Photos, Notepad, Microsoft 365 and third-party applications is not comprehensively covered. This utility does not promise to eliminate all machine learning from Windows.

## Testing

Validate syntax and perform non-destructive tests first:

```powershell
.\tests\Test-Parser.ps1
.\windows-ai-control.ps1 -Action Audit
.\windows-ai-control.ps1 -Action Disable -WhatIf
.\windows-ai-control.ps1 -Action RemoveApps -WhatIf
```

Use a disposable Windows virtual machine for destructive tests. Verify policy enforcement, rollback, application removal, reporting and post-update comparison before release. Windows runtime tests are pending.

## References

- [Microsoft Windows AI policies](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai)
- [Microsoft Recall management](https://learn.microsoft.com/en-us/windows/client-management/manage-recall)

## Contributing

Issues and pull requests are welcome. Include Windows edition, build, PowerShell version, reproduction steps and redacted diagnostic output. Never include credentials or private data.

## Licence

Licensed under the [GNU General Public License v3](LICENSE).

## Disclaimer

This independent project is not affiliated with Microsoft. Review all proposed changes before applying them. Use at your own risk.

## Expanded development preview

See [expanded preview](docs/expanded-preview.md) for profile commands, limitations and validation. `-Action Check -Profile Recommended` reports registry drift without changing policies.

### Portable profiles and installation
See [development preview](docs/expanded-preview.md) for ExportProfile, ImportProfile, Install.ps1 and Uninstall.ps1. These features require Windows testing before release.

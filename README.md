# Windows AI Control

**Your computer. Your privacy. Your choice.**

A free, open-source Windows 11 application for inspecting AI and privacy settings and previewing restrictions. No programming experience is needed for normal graphical installation.

> **Consumer beta.** Audit your settings, preview proposed restrictions, and review reports and manual policy guidance. Apply and Rollback are unavailable.

## Download and install

Download **Windows-AI-Control-Setup.exe**, its SHA-256 checksum and the build metadata from the experimental beta.3 pre-release. Verify the checksum and open Setup as your normal Windows user. The installer is unsigned. If Windows warns about or blocks it, stop and keep Windows security protections enabled. [Beta.3 pre-release](https://github.com/YusainiU/Windows-AI-Control/releases/tag/v0.1.0-beta.3) · [Installation guide](docs/consumer-installation-guide.md)

## Your first scan
Open Windows AI Control from Start and select **Scan my computer**. Review the results when the scan finishes. Use **Policies → Preview changes** to see proposed settings. A matching registry value alone does not establish effective Windows enforcement.

## Update or uninstall
To upgrade, close the app, disable scheduled monitoring if enabled, and run the verified installer. Choose **Yes** at the update prompt. To uninstall, close the app, then open **Settings → Apps → Installed apps → Windows AI Control → Uninstall**. [Installation guide](docs/consumer-installation-guide.md)

## Help and further reading
- [Release notes and limitations](docs/release-notes-v0.1.0-beta.3.md)
- [Report a problem](https://github.com/YusainiU/Windows-AI-Control/issues) — remove personal information and credentials before sharing reports.
- [Technical and developer reference](docs/technical-reference.md) — command-line examples, policy catalogue and development notes.

No subscription or registration is required. Windows 11 and built-in Windows PowerShell 5.1 are required. Independent project, not affiliated with Microsoft or O&O Software. [GPL v3 licence](LICENSE).


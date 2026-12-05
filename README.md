# Windows AI Control

**Your computer. Your privacy. Your choice.**

A free, open-source Windows 11 application for inspecting AI and privacy settings and previewing restrictions. No programming experience is needed for normal graphical installation.

> **Protected beta:** Installing this application does not disable AI features. The desktop Apply button is disabled while actual changes and recovery undergo further testing.

## Download and install — step by step

For the EXE installer, when published, follow the [simple EXE installation guide](docs/consumer-installation-guide.md). Until then, the ZIP instructions below apply to beta.1 if available.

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


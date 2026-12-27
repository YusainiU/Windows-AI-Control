# Install Windows AI Control (protected beta)

1. Download the EXE from the official [releases page](https://github.com/YusainiU/Windows-AI-Control/releases) when an EXE release is published. Do not download the source archive. Check the published checksum. The current candidate is unsigned; do not disable Windows security or bypass organizational restrictions.
2. Close Windows AI Control. If updating, disable its scheduled monitoring first using the application. Double-click the EXE normally, not as administrator.
3. Follow Setup. If asked to update, confirm only after closing the application. Cancel if unsure.
4. Open Windows AI Control from Start or the desktop. Select AI and privacy scan on Start here.
5. Review the results. This protected beta supports audit and preview. Policy and recovery changes are unavailable in the installed app, including from its PowerShell command.

If an update is interrupted, close the application and run Setup again from the same Windows account. Setup checks the pending folders first. It restores the previous copy if the new one did not become active and keeps the previous copy when the new one is already installed. If Setup reports conflicting folders, leave them in place and review the log before retrying.

To remove the app, open **Settings → Apps → Installed apps → Windows AI Control → Uninstall**. Close the application before confirming. The removal keeps reports, backups and existing Windows policy settings. If removal is interrupted, run Setup again. It restores access to an unfinished uninstall or tells you where any retired app files were kept.

Setup logs are in `%LOCALAPPDATA%\Windows-AI-Control-SetupLogs` once the installer has started. Logs may contain local paths. Review them before sharing.

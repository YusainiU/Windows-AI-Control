# Windows AI Control consumer beta

Version 0.1.0-beta.3 is an unsigned experimental pre-release for x64-compatible Windows 11. Download the installer, checksum file and build metadata from the [official beta.3 release](https://github.com/YusainiU/Windows-AI-Control/releases/tag/v0.1.0-beta.3).

1. Save the three files in the same folder. In File Explorer, open that folder, type `powershell` in the address bar and press Enter. Run `Get-FileHash -Algorithm SHA256 -LiteralPath .\Windows-AI-Control-Setup.exe`. Compare the entire hash with the first value in **Windows-AI-Control-Setup.sha256** and the hash in the release notes. Stop if either differs. Leave Windows security settings enabled and stop if Windows warns about or blocks the unsigned installer.
2. Close Windows AI Control. If you enabled scheduled monitoring, turn it off in the app first. Double-click Setup from your normal Windows account. If Windows asks for administrator credentials, cancel.
3. Follow Setup. For an update, choose **Yes** at the update prompt when you are ready. Choose **No** to return to the wizard, or **Cancel** to close it before installation starts.
4. Search for **Windows AI Control** in the Start menu. On **Start here**, select **Scan my computer**.
5. Select a policy in the scan or preview results to see its current value, suggested value and compatibility notes. Use **Open HTML report / Print** to review or save the full report. Apply and Rollback are disabled. A matching value alone cannot establish which AI features Windows is enforcing on your edition.

If an update is interrupted, close the application and run Setup again from the same Windows account. Setup checks the pending folders first. It restores the previous copy if the new one did not become active and keeps the previous copy when the new one is already installed. If Setup reports conflicting folders, leave them in place and review the log before retrying.

To remove the app, open **Settings → Apps → Installed apps → Windows AI Control → Uninstall**. Close the application before confirming. The removal keeps reports, backups and existing Windows policy settings. If removal is interrupted, run Setup again. It restores access to an unfinished uninstall or tells you where any retired app files were kept.

Setup logs are in `%LOCALAPPDATA%\Windows-AI-Control-SetupLogs` once the installer has started. Logs may contain local paths. Review them before sharing.

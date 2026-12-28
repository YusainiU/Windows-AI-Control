# Windows AI Control consumer beta

Version 0.1.0-beta.3 is an unsigned review candidate for x64-compatible Windows 11. Get the installer and its SHA-256 checksum from the maintainer or, once approved for publication, from the [official releases page](https://github.com/YusainiU/Windows-AI-Control/releases).

1. Save **Windows-AI-Control-Setup.exe** in your Downloads folder. To verify it, open PowerShell and run `Get-FileHash "$HOME\Downloads\Windows-AI-Control-Setup.exe" -Algorithm SHA256`. Compare the entire hash with the checksum from the maintainer before opening Setup. A matching hash checks the file against that reference. The installer is unsigned, and Windows may report an unknown publisher. Leave Windows security settings in place and stop if Windows warns about or blocks the file.
2. Close Windows AI Control. If you enabled scheduled monitoring, turn it off in the app first. Double-click Setup from your normal Windows account. If Windows asks for administrator credentials, cancel.
3. Follow Setup. For an update, choose **Yes** at the update prompt when you are ready. Choose **No** to return to the wizard, or **Cancel** to close it before installation starts.
4. Search for **Windows AI Control** in the Start menu. On **Start here**, select **AI and privacy scan**.
5. Select a policy in the scan or preview results to see its current value, suggested value and compatibility notes. Use **Open HTML report / Print** to review or save the full report. Apply and Rollback are disabled. A matching value alone cannot establish which AI features Windows is enforcing on your edition.

If an update is interrupted, close the application and run Setup again from the same Windows account. Setup checks the pending folders first. It restores the previous copy if the new one did not become active and keeps the previous copy when the new one is already installed. If Setup reports conflicting folders, leave them in place and review the log before retrying.

To remove the app, open **Settings → Apps → Installed apps → Windows AI Control → Uninstall**. Close the application before confirming. The removal keeps reports, backups and existing Windows policy settings. If removal is interrupted, run Setup again. It restores access to an unfinished uninstall or tells you where any retired app files were kept.

Setup logs are in `%LOCALAPPDATA%\Windows-AI-Control-SetupLogs` once the installer has started. Logs may contain local paths. Review them before sharing.

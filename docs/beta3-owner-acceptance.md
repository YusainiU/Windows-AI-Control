# Beta.3 owner acceptance checklist

This checklist is for the unsigned, unpublished Windows AI Control **0.1.0-beta.3** review installer. Leave Windows security controls enabled. If Windows warns about or blocks Setup, stop and record the message.

On 28 December 2026, the owner reported **15/15 checks passed** for the beta.2-to-beta.3 upgrade. Sections 1 and 2 preserve the original procedure. The [testing status](TESTING-STATUS.md) records the reported results. Section 3 remains pending.

## 1. Verified preparation for the owner-operated upgrade

The existing installation is **0.1.0-beta.2** at `C:\Users\ASUS\AppData\Local\Windows-AI-Control-App`. Its ownership marker, installed version file, and current-user Installed apps registration agree. No app monitoring task was found. The data folder is `%LOCALAPPDATA%\Windows-AI-Control`. A separate copy of its 147 files, including 138 report files and three registry backup records, was verified file by file in the `beta3-pre-upgrade-data-20261228-124956` folder under `Windows-AI-Control-Releases` in Documents.

- [ ] Open File Explorer, paste the folder below into its address bar, and press Enter. Find `Windows-AI-Control-Setup.exe`, `Windows-AI-Control-Setup.sha256`, and `build-metadata.json`.

  ```text
  C:\Users\ASUS\Documents\Windows-AI-Control-Releases\beta3-review-8b45f7144310
  ```

- [ ] Open PowerShell from Start as your normal user. Paste the command below. Compare the full value in the **Hash** column with the expected value and with the first value in the `.sha256` file. If any differ, stop.

  ```powershell
  Get-FileHash -Algorithm SHA256 -LiteralPath 'C:\Users\ASUS\Documents\Windows-AI-Control-Releases\beta3-review-8b45f7144310\Windows-AI-Control-Setup.exe'
  ```

  Expected SHA-256 is `53f7b3d08969aff539b1d46a2f21e129d87f4f669f848cca1561ca71ae46c25e`.

- [ ] Open `build-metadata.json` in Notepad. Check that **Version** is `0.1.0-beta.3`, **Commit** is `8b45f7144310686849f284aeefca028de719f066`, **SHA256** matches, and **InstallerSignature** says `NotSigned`. The existing file was built with .NET SDK `10.0.405` and Inno Setup `7.1.1`. GitHub checked the same source commit with its own compiler. Compare the hash against the metadata for the local file. [Source commit](https://github.com/YusainiU/Windows-AI-Control/commit/8b45f7144310686849f284aeefca028de719f066)
The checked EXE manifest requests normal-user execution. The exact native preview payload rejected Apply, Rollback and privileged fixture commands. The installed PowerShell entry point rejects experimental policy and recovery changes, and the desktop disables Apply and actual rollback. Leave those blocked controls alone during acceptance.

## 2. One upgrade pass on the primary PC

- [ ] **Before Setup.** Check that Office opens with your existing sign-in if you use it. Note anything about Windows Security, Windows Update, Search, WSL or ordinary apps that already differs from normal. Close Windows AI Control.
- [ ] **Upgrade.** Open the verified EXE from File Explorer by double-clicking it normally. If Windows warns about or blocks the file, or if it requests administrator approval or credentials, stop and record the message. If Setup opens normally, continue to **Install** and choose **Yes** at the update prompt. If an update is not offered or Setup reports an error, stop and record what you saw.
- [ ] **Launch and check the version.** Open **Windows AI Control** from Start. Check the version in the app header or **About** and in **Settings → Apps → Installed apps**. Both should show `0.1.0-beta.3`. Tick **Show advanced tools**. Confirm visually that **Apply changes** in **Policies** and **Restore selected backup** in **Recovery** are disabled.
- [ ] **Run one audit and one preview.** Select **Scan my computer** in **Start here**. In **Operation results**, click **Open HTML report / Print** and check that the report opens. Select a policy and read **Selected policy details**, including compatibility and reference. Then use **Policies → Preview changes** and check that the results describe proposed changes. Leave the Windows settings as they are.
- [ ] **Check preservation.** In **Start here**, click **View saved reports** to open the existing data folder. Open one older report and check for existing `backup.json` files there using File Explorer. Verify that the separate pre-upgrade copy is still available. Setup retains the old app in a separate `Windows-AI-Control-App.previous-…` folder. Leave all retained copies in place.
- [ ] **Check normal use.** Open Office with its existing sign-in, if available, and use Search and your usual apps normally. Check Windows Security, Windows Update and WSL if they are part of your normal use. Observe their status and skip any changes or recovery actions.

Report the version and any failed or skipped bullet. A successful pass covers an owner-operated, standard-user beta.2-to-beta.3 upgrade and the read-only features observed on this PC. Fresh install, cancellation, uninstall, destructive recovery, and effective production policy enforcement remain separate acceptance items.

## 3. Remaining disposable desktop checks

Use an x64-compatible Windows 11 desktop and a normal user account. Record the Windows edition and build from **Settings → System → About**. Copy the installer, checksum and metadata together and repeat the hash check inside the test environment.

- [ ] **Fresh Setup and cancellation.** In a clean profile, first cancel before clicking **Install** and check that no app entry or shortcut appeared. Then complete fresh Setup and confirm that the Start shortcut opens beta.3 and Installed apps shows it.
- [ ] **Declined update.** With beta.3 installed, run Setup and choose **No** at the update prompt. Exit and confirm that the installed version and a saved report are unchanged.
- [ ] **Cancelled and completed removal.** Save a disposable report and, if available, a backup. Close the app and choose **Uninstall** in Installed apps. First decline and confirm the app still opens. Then confirm removal and check the owned shortcuts and registration disappear while the report and backup remain.

Record each check as **Pass**, **Fail**, or **Pending**, along with the edition, build, hash, and any message shown. A Windows security block leaves the affected steps pending.

## Free coverage

- The project's existing GitHub Actions Windows jobs provide disposable automated checks for exact-commit builds, maintenance ordering and protected fixtures. The x64 hosted image used by the project is a server image. Its results leave Windows 11 desktop and same-user UAC acceptance open. [GitHub-hosted runner documentation](https://docs.github.com/en/actions/reference/runners/github-hosted-runners)
- Windows Sandbox is included with eligible editions and can cover some desktop checks if it is already available. Windows Home does not support it, and current Sandbox images lack some inbox apps. The handover records the owner's PC as Home Single Language. [Windows Sandbox editions](https://learn.microsoft.com/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-overview) · [Sandbox limitations](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-install/)
- Microsoft offers a 90-day Windows 11 Enterprise evaluation. It is a possible guest OS if a compatible local hypervisor, hardware capacity, and applicable terms are verified. It would only establish Enterprise behavior. A local VM is not currently available, and this checklist calls for no changes to the host. [Microsoft Evaluation Center](https://www.microsoft.com/en-us/evalcenter/evaluate-windows-11-enterprise)
- A trusted volunteer with an already available disposable Windows 11 x64 desktop could do the checklist if the owner separately approves private sharing of the exact artifact. Keep the interactive checks pending until an environment is available. Paid resources are unnecessary for the ongoing implementation and automated fixture work.

All actual policy mutations, forced interruption of a privileged helper, and privileged recovery acceptance belong in a disposable environment and are outside this beta checklist.

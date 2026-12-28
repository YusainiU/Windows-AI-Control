# Beta.3 owner acceptance checklist

This checklist is for the unsigned, unpublished Windows AI Control **0.1.0-beta.3** review installer. Leave Windows security controls enabled. If Windows warns about or blocks Setup, stop and record the message.

## 1. Primary PC checks you can do now

These checks read files and settings. They do not start Setup or make changes to your installation.

- [ ] Open File Explorer, paste the folder below into its address bar, and press Enter. Find `Windows-AI-Control-Setup.exe`, `Windows-AI-Control-Setup.sha256`, and `build-metadata.json`.

  ```text
  C:\Users\ASUS\AppData\Local\Temp\wac-beta3-review-8b45f7144310
  ```

- [ ] Open PowerShell from Start as your normal user. Paste the command below. Compare the full value in the **Hash** column with the expected value and with the first value in the `.sha256` file. If any differ, stop.

  ```powershell
  Get-FileHash -Algorithm SHA256 -LiteralPath 'C:\Users\ASUS\AppData\Local\Temp\wac-beta3-review-8b45f7144310\Windows-AI-Control-Setup.exe'
  ```

  Expected SHA-256 is `53f7b3d08969aff539b1d46a2f21e129d87f4f669f848cca1561ca71ae46c25e`.

- [ ] Open `build-metadata.json` in Notepad. Check that **Version** is `0.1.0-beta.3`, **Commit** is `8b45f7144310686849f284aeefca028de719f066`, **SHA256** matches, and **InstallerSignature** says `NotSigned`. The existing file was built with .NET SDK `10.0.405` and Inno Setup `7.1.1`. GitHub checked the same source commit with its own compiler. Compare the hash against the metadata for the local file. [Source commit](https://github.com/YusainiU/Windows-AI-Control/commit/8b45f7144310686849f284aeefca028de719f066)
- [ ] If Windows AI Control is already installed, you can open it normally and check **About**, view an existing report, or use **Audit** and **Preview**. These are safe checks of that installed version. Generating a report writes a new local report. Record the version you saw. If the app is absent or a different version, leave beta.3 runtime acceptance open.

Primary-PC installation, update and uninstall require explicit owner approval. Keep clean-start, upgrade and removal acceptance on a disposable desktop so existing files and registration can be compared against a known starting state.

## 2. Disposable Windows 11 desktop

Use an x64-compatible Windows 11 desktop and a normal user account. Record the Windows edition and build from **Settings → System → About**. Copy the installer, checksum and metadata together and repeat the hash check inside the test environment.

- [ ] **Record the starting state.** Check **Settings → Apps → Installed apps** and record any Windows AI Control entry. Note which of Office, Defender, Windows Update, Windows Search, WSL and your ordinary apps are available. Observe their existing state and leave their settings in place.
- [ ] **Cancel fresh Setup.** On a clean user profile, open Setup normally. Choose **Cancel** before clicking **Install**, then confirm exit. Check that no app entry or Start shortcut appeared.
- [ ] **Install and open.** Start Setup again and complete installation. Stop if Windows requests administrator credentials. Open **Windows AI Control** from Start and check **About** and **Installed apps** for `0.1.0-beta.3`. Check that Apply and actual rollback are unavailable.
- [ ] **Audit and Preview.** On **Start here**, click **AI and privacy scan** and wait for results. In **Policies**, choose a profile or select a single policy, then click **Preview changes**. Verify that the results describe proposed changes and that a second audit shows the same settings for the selected policies.
- [ ] **Reports and manual guidance.** Open the HTML report from **Operation results** and find the saved report in **Reports**. Select a policy in the result grid and inspect **Selected policy details** for the compatibility note and reference. Read the guidance without changing settings. Save one disposable report and, if available, one application backup to check after maintenance.
- [ ] **Decline and complete an update.** Close the app. If a previously verified beta.2 is available, use a separate disposable profile with that version installed. Otherwise, use the installed beta.3 to exercise same-version replacement. In Setup, choose **No** at the update prompt, then exit. Confirm the installed version and saved report are unchanged. Run Setup again and accept the update. Verify the version, the retained previous app folder beside `%LOCALAPPDATA%\Windows-AI-Control-App`, and access to the saved report and backup. Mark the beta.2-to-beta.3 upgrade open if you only exercised same-version replacement.
- [ ] **Cancel and complete uninstall.** Close the app. In **Settings → Apps → Installed apps**, select **Windows AI Control → Uninstall**. First decline removal and confirm the app still opens. Then repeat and confirm removal. Check that the Installed apps entry and owned shortcuts disappear. Confirm that the report and backup are still available under your local application data.
- [ ] **Check Windows functionality.** Compare Windows Security, Windows Update, Search, and normal app launch with the starting state. Where Office and WSL already exist, confirm Office opens with the existing sign-in and the usual WSL distribution launches. Leave services, policies, firewalls and accounts as they were. Mark unavailable checks as pending.

Record each check as **Pass**, **Fail**, or **Pending**, along with the edition, build, hash, and any message shown. A Windows security block leaves the affected steps pending.

## Free coverage

- The project's existing GitHub Actions Windows jobs provide disposable automated checks for exact-commit builds, maintenance ordering and protected fixtures. The x64 hosted image used by the project is a server image. Its results leave Windows 11 desktop and same-user UAC acceptance open. [GitHub-hosted runner documentation](https://docs.github.com/en/actions/reference/runners/github-hosted-runners)
- Windows Sandbox is included with eligible editions and can cover some desktop checks if it is already available. Windows Home does not support it, and current Sandbox images lack some inbox apps. The handover records the owner's PC as Home Single Language. [Windows Sandbox editions](https://learn.microsoft.com/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-overview) · [Sandbox limitations](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-install/)
- Microsoft offers a 90-day Windows 11 Enterprise evaluation. It is a possible guest OS if a compatible local hypervisor, hardware capacity, and applicable terms are verified. It would only establish Enterprise behavior. A local VM is not currently available, and this checklist calls for no changes to the host. [Microsoft Evaluation Center](https://www.microsoft.com/en-us/evalcenter/evaluate-windows-11-enterprise)
- A trusted volunteer with an already available disposable Windows 11 x64 desktop could do the checklist if the owner separately approves private sharing of the exact artifact. Keep the interactive checks pending until an environment is available. Paid resources are unnecessary for the ongoing implementation and automated fixture work.

All actual policy mutations, forced interruption of a privileged helper, and privileged recovery acceptance belong in a disposable environment and are outside this beta checklist.

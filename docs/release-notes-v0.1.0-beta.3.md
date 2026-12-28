# Windows AI Control 0.1.0-beta.3

Unsigned experimental pre-release for x64-compatible Windows 11. The app runs locally and offers **Audit**, **Policy Preview**, HTML reports and manual policy guidance. Setup installs for the current Windows user. Actual Apply and Rollback are disabled. [Download beta.3](https://github.com/YusainiU/Windows-AI-Control/releases/tag/v0.1.0-beta.3)

On 28 December 2026, the owner reported **15/15 checks passed** for the standard-user upgrade from beta.2 on their primary Windows PC. Existing reports and backups remained available, and Excel and Office sign-in continued to work. Fresh installation, cancellation, uninstall, destructive recovery, production signing and effective policy enforcement remain open. [Testing status](TESTING-STATUS.md)

## Verified release files

All three files were downloaded from the public GitHub pre-release and matched the accepted local assets. Windows reports the installer signature as `NotSigned`. The metadata records .NET SDK 10.0.405, Inno Setup 7.1.1 and a `win-x64` native preview. The tag and installer source point to `8b45f7144310686849f284aeefca028de719f066`. The owner acceptance was documented in later commits. [Installer source commit](https://github.com/YusainiU/Windows-AI-Control/commit/8b45f7144310686849f284aeefca028de719f066)

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `Windows-AI-Control-Setup.exe` | 25,878,118 | `53f7b3d08969aff539b1d46a2f21e129d87f4f669f848cca1561ca71ae46c25e` |
| `Windows-AI-Control-Setup.sha256` | 96 | `bcd31d4fc60d8584a00d0c4a37aa32de52a44382512e6d0875cf84795f03a22e` |
| `build-metadata.json` | 617 | `26dac410f95adca0cf4aed96d053bf1a6cb0977aff938edee9a6d1ed1d4a2dcf` |

## Install or upgrade

1. Download and keep the three release assets together in one folder. Open that folder in File Explorer.
2. Type `powershell` in the File Explorer address bar and press Enter. In the PowerShell window, paste this command and press Enter.

   ```powershell
   Get-FileHash -Algorithm SHA256 -LiteralPath .\Windows-AI-Control-Setup.exe
   ```

3. Compare the entire value under **Hash** with the installer SHA-256 above and the first value in `Windows-AI-Control-Setup.sha256`. A matching hash verifies the file against the recorded checksum. Stop if it differs.
4. Close Windows AI Control if it is open. In File Explorer, double-click **Windows-AI-Control-Setup.exe** normally. If Windows shows a security warning, blocks the file or asks for administrator approval, stop and leave Windows security settings enabled.
5. Choose **Install** in Setup. If upgrading from beta.2, choose **Yes** at the update prompt. Open **Windows AI Control** from Start and check **About** for version **0.1.0-beta.3**.
6. Select **Scan my computer** for an audit. Use **Operation results → Open HTML report / Print** to view the report, or **Policies → Preview changes** to see proposed settings.

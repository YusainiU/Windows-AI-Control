# Beta.2 EXE acceptance record

Maintainer-reported acceptance, 2026-12-05. Candidate source 2c317afc8f81fce38e855d281d0ca570f2c070b8; SHA256 ced5afbc5686315636723dd0ae5383412ee6a31a46591eae784afb2aa9bfde97; 2159280 bytes; unsigned; checksum matched. Initial elevated launch failed with generic runtime error; existing beta.1 marker and version remained present, no monitoring task reported. Subsequent installation reported successful.

- PASS: Installer completed without errors
- PASS: Desktop shortcut is available
- PASS: Start menu shortcut is available
- PASS: Application launches from shortcut
- PASS: New beginner-friendly interface is displayed
- PASS: AI and privacy scan completes
- PASS: Application appears in Windows Installed Apps
- PASS: Existing reports and backups remain available
- PASS: Excel sign-in remains functional
- PASS: Actual Apply remains disabled
- PASS: Application closes without errors

11/11 user-reported checks. Installed version and registration values were not separately supplied after update. Fresh installation, cancellation, uninstall, signing, actual policy mutation and Office activation remain unverified. Improve preflight and persistent diagnostics before release; do not remove the standard-user guard.

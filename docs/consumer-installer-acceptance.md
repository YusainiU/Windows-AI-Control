# Consumer installer acceptance checklist

Current prototype: both uninstall routes use the same registration guard and remove the owned registration after application removal. Settings removal stages the lifecycle scripts and modules under a unique current-user directory; matching shortcuts are removed after application removal. The original entry script still runs from the installed directory, so file-lock behavior is not established.

Before release, on disposable Windows:
- Compile with reviewed Inno Setup; verify SHA-256.
- Fresh install as standard user; verify shortcuts and Installed apps entry.
- Cancel update; verify files unchanged. Update after disabling monitoring; verify previous version and reports.
- Cancel uninstall; verify application and registration unchanged.
- Uninstall through Settings; verify registration, matching shortcuts and app removed, reports and backups retained.
- Repeat with ZIP maintenance uninstall; verify registration removed.
- Test unrelated registration, shortcut conflict, reparse point, partial failure and execution policy blocking.
- Verify Office sign-in, read-only scan, advanced navigation and protected Apply.
- Capture genuine screenshots.

Source checks are not runtime lifecycle tests. No release approval, signing or compilation yet.

# Consumer installer uninstall design

Do not register an uninstall command that executes an arbitrary path or deletes the running installer directory. A future Windows Settings entry should invoke a separately staged, reviewed maintenance executable under the current user's account.

Requirements:
- Validate ownership marker and reject reparse points using the existing lifecycle guard.
- Confirm removal and close the application before deleting files.
- Unregister only the owned monitoring task and matching shortcuts.
- Preserve reports, backups, retained previous versions and all Windows policies.
- Remove only the application's own uninstall registration after successful removal.
- Test cancellation, foreign registration, missing files, shortcut conflicts and partial failures in a disposable Windows environment.

Until this is implemented and tested, use the ZIP maintenance setup. The EXE prototype is not a consumer release.

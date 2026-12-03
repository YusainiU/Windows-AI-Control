# Release candidate security review

- Install and update copy only named components from a reviewed checkout, reject reparse points in copied trees, and stage before activation. Uninstall checks each directory before descending. Update retains the previous installation and avoids moving it into an unexpectedly recreated destination.
- Monitoring uses the current SID, interactive logon, limited privilege and a read-only Check action. Removal validates description, principal, executable and arguments. This is a structural ownership check, not authentication.
- Registry writes and package removal require elevation; backup files are not authenticated. Only trust reviewed local backups and check the preview. Recall deletion is irreversible.
- Install/update/uninstall do not require elevation for the normal current-user installation. Run these from a trusted checkout. User-writable directories are not a security boundary against concurrent malicious processes; filesystem checks are not atomic.
- Reports contain machine/user identifiers; redact before sharing.
- Final runtime gate: repeat install/update/uninstall and monitoring lifecycle after the changes, plus consolidated tests. Actual registry mutation/restore and removal only in a disposable VM. Seven catalogue entries remain audit-only. No stable release certification.

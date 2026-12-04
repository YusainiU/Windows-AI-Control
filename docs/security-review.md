# Protected beta security review

- S-04: catalogue reviewed structurally; all 28 primary-source mappings still pending independent evidence and runtime enforcement tests.
- S-05: elevated GUI launches from user-writable LOCALAPPDATA. This is not a trusted administrative installation boundary. Before normal mutation support, design an administrator-owned installation or narrowly scoped elevated helper. Alternate credentials change HKCU identity.
- S-06: existing recursive reparse checks, ownership marker and staged updates reviewed. Added ancestor and staged tree checks. Residual risks include TOCTOU, concurrent processes, mutable checkout, and unsigned distribution. Marker is not authentication.
- S-07: restore creation verifies a unique new sequence; rollback/deletion compare recorded identity with live points. Records are editable and not authenticated. Native PowerShell 5.1 requirement made explicit. Restore points are not full backups; recovery and deletion remain untested on a disposable Windows VM.
- No normal policy mutations enabled. Do not treat this review as a security certification.

## Follow-up
Default desktop launch no longer requests elevation. Standard-user audit coverage is limited and administrator-only recovery controls are disabled. Explicitly elevated execution remains possible and must use a reviewed trusted source; a protected privileged helper remains outstanding. Added a junction ancestor regression check and static launcher checks. Native validation pending.

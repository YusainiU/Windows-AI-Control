# M1.1 native directory boundary validation

Maintainer console output at afaf455d34321cfb78c18f530cf3a0f5c647e66c confirms warning-free Release build in 1.4 seconds, all C# self-tests including native directory handle and junction rejection, full PowerShell regression suite and clean working tree. The original rename assertion passed after adding FILE_LIST_DIRECTORY. Expected manual-review warnings present.

M1.1 fixture validation passed. Final-component no-follow and rename protection tested in temporary directories only. Handle-relative ancestor traversal, production ACL enforcement, trusted installation, key lifecycle, checkpoint trust and authenticated IPC remain pending. No privileged operations verified. CI not independently checked. Apply remains disabled.

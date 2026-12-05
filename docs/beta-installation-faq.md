# Beta installation and troubleshooting

Use Windows 11 and native Windows PowerShell 5.1. Extract the entire archive before launching Setup.cmd. Install as a standard user. For updates, close the desktop and disable monitoring, then launch setup from a separate extracted release folder. Uninstall through setup; reports and recovery records are retained.

If execution policy blocks scripts, review the source and local policy first; do not weaken machine-wide policy. If permitted, use a temporary process-scoped policy in a dedicated PowerShell session.

If Office sign-in fails, run Check Office sign-in or System compatibility. SignInOptions=3 is a potential blocker. Do not automatically delete managed policy; consult the administrator. The checker does not repair authentication.

If a service is stopped, check its startup type and actual application functionality; trigger-start services may normally be stopped. If ADMX evidence is missing, it does not prove a policy is unsupported. If cleanup skips reports, recovery or unfamiliar files may be present; do not force-delete them.

For developers: from a clean reviewed Git checkout run scripts/Build-Release.ps1. It runs regression tests and creates a ZIP of selected tracked files plus SHA-256 checksum. Use a fresh output directory outside the checkout. Verify the archive by extracting and testing it before publication. No release is automatically published.

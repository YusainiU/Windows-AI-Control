# Protected application prototype regression record

Maintainer-provided Windows console output for source 7ec24ce1c29c978aaf45c63472b3aac4c82b82bd confirms the consolidated regression runner and separate Test-ControlApplicationPlan.ps1 passed. Manual-review warnings were expected. This validates read-only request checks, not actual policy enforcement, privileged execution or recovery. Desktop Apply remains disabled.

The preview test is now included in the consolidated runner; this runner change requires validation.

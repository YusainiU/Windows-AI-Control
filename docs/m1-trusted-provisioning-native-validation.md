# M1.2D native validation

Maintainer console output at f8fa1ba95b6c1e907b0e3d22a12aec8a90434b36 confirms warning-free Release build in 1.6 seconds, all C# self-tests including known folder resolution, protected descriptor and signed manifest fixtures, full PowerShell regression suite and clean working tree. Readiness returned Schema 1, Blocked, WriteAllowed false, expected Program Files and ProgramData paths and all three expected blockers.

Production root trust, publisher trust, release replay policy and actual protected provisioning remain unverified. No privileged operations tested. CI not independently checked. Apply remains disabled.

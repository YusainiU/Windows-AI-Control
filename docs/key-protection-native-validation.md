# Native key protection validation

Maintainer console output at 476b466e7f95a23192c13786afdf706c73d07b4c confirms successful restore, NuGet audit reporting no vulnerable packages from api.nuget.org, warning-free Release build in 2.4 seconds, all C# self-tests including DPAPI persistence and authenticated sequence fixtures, and complete PowerShell regression runner passed. Initial and final working tree clean. Expected manual-review warnings present.

CurrentUser DPAPI is not a same-user security boundary. Sequence checks remain separate from journal persistence and depend on an external expected sequence. No trusted persistent replay anchor, forced interruption recovery, administrator-owned storage or privileged registry operations validated. CI status not independently checked. Apply remains disabled.

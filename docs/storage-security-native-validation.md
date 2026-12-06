# Native storage screening validation

Maintainer output at 74571cd177621014e65d7b44d6b1c8e8ae177ed6 confirms Release build in 1.4 seconds with seven CA1416 platform compatibility warnings, all C# self-tests and the complete PowerShell runner passed, final working tree clean. The Windows-specific target and warnings-as-errors are introduced to address these warnings; clean rebuild pending. No protected persistent keys, administrator-owned storage, effective ACL evaluation, ancestor validation or privileged execution validated. CI status not independently checked.

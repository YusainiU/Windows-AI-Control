# Pre-release compatibility checklist

Run on a disposable Windows environment where possible. Record Windows edition/build, Office version and whether the device is managed. Compare before and after each approved experimental change; never change a working physical machine solely to generate evidence.

| Check | Required evidence |
|---|---|
| Office sign-in | Open Excel or Word and verify existing authorized account sign-in |
| Office activation | Verify product activation in Office Account |
| Microsoft account | Verify existing account access without collecting credentials |
| Windows activation | Verify Settings > System > Activation |
| Windows Update | Verify normal update access |
| Defender and firewall | Compare protection state with baseline |
| Store and OneDrive | Verify existing authorized functionality if installed |
| WSL | Verify existing distribution starts if installed |
| Recovery | Verify rollback in disposable environment |

Record pass, fail, not applicable or not tested. Service observations are supporting evidence only. Do not remove organization-managed policies. No credentials, account identifiers or license keys should be included in public reports.

Release gate: actual mutation and recovery testing remains outstanding. Do not claim compatibility certification based on read-only diagnostics.

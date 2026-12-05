# Beta release preparation

Candidate: 0.1.0-beta.1. Not a stable release. Do not publish until CI and native read-only desktop checks are recorded.

- Use a reviewed checkout, verify the commit and run tests/Run-Tests.ps1.
- Close the desktop, disable monitoring if enabled, and use scripts/Update.ps1 from a separate checkout.
- Verify audit, custom selection, preview, report cleanup preview, ADMX inspection, compatibility baseline save/compare and CSV export.
- Verify Office sign-in and activation manually without changing working settings.
- Verify installer, update and uninstall on a disposable environment.
- Record Windows edition/build, PowerShell version, commit, test outcomes and limitations.
- Keep experimental mutation gates enabled. Do not certify registry enforcement, rollback or destructive removal without disposable Windows testing.
- Publish a GitHub pre-release only after maintainer approval. Include source archive, SHA-256 checksums and explicit known limitations. No signed installer is currently provided.

Do not upload credentials, computer names, user SIDs, license keys or unredacted baselines.

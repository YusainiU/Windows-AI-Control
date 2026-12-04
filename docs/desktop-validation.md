# Desktop validation — planned beta

Use a reviewed native Windows checkout and Windows PowerShell 5.1. No policy changes are needed for this stage. Close the application before maintenance. Do not approve recovery or change System Protection settings.

1. Run Setup.cmd, install, create shortcuts, launch. Record any errors. If updating, disable monitoring first and retain the previous installation.
2. Confirm the five tabs load, all 28 entries appear, search and refresh work, and Apply, actual Restore, Create restore point and Delete restore point are disabled.
3. Run Audit and Check Recommended, Maximum and Privacy. Confirm operation results and report files. Preview Custom AdvertisingId without changing the registry.
4. Open Recovery, run availability and list points. Enumeration failure is a diagnostic result, not a reason to enable protection automatically. Open System Protection only to inspect, then cancel.
5. Create a registry backup (not a system restore point). Preview restoring it. Confirm no policy changes.
6. Close the GUI, test update from a separate checkout, relaunch and confirm reports remain. Test uninstall only if desired; it preserves policies and reports. Verify matching shortcuts are removed by graphical uninstall.

Record Windows edition/build, operation results, screenshots without personal identifiers, and before/after audit comparison. Native mutation, deletion, recovery and policy enforcement remain untested. Do not publish a stable release on the basis of these checks.

## Reported native validation

User reported all 24 Stage A–D desktop checks passed on 2026-12-04, including AdvertisingId preview, with feedback that raw results were difficult to interpret. This is user-reported validation of the previous GUI, not validation of the structured-results update. Actual mutations remain untested.

User screenshot confirms native custom checkbox selection, two selected IDs (ClickToDo and LegacyCopilot), dynamic counts and disabled Apply on 2026-12-04. This does not establish persistence, preview filtering or the complete reporting checklist. Follow-up layout wraps compatibility descriptions and adds alternating table rows; native validation pending.

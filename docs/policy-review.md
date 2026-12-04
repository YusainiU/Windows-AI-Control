# Policy mapping review — evidence status

The previous review claimed independent confirmation of 21 mappings. That claim is not adequately substantiated by retained source evidence and is withdrawn. The catalogue contains 28 entries: 21 eligible under its current selection rules and seven manual-review entries. Eligibility is not independent documentary verification or runtime enforcement certification. All mappings require primary-source verification before a stable release.

Candidate Microsoft references for independent review:
- https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsai
- https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy
- https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience
- https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search
- https://learn.microsoft.com/en-us/windows/client-management/manage-recall

Home edition enforcement remains unverified. Recall snapshot deletion cannot be reversed by registry rollback. No stable release certification.

## Release gate

All 28 mappings remain pending independent documentary verification. No source was independently retrieved in this change. Before enabling normal mutations, record exact registry key, value name, type, semantics, supported edition/build and primary source evidence for each entry, then test on disposable Windows systems. Keep unsupported entries audit-only. CLI mutation now requires explicit experimental opt-in; this does not certify the mappings.

## Independent evidence batch 1 — 2026-12-04

The following six catalogue entries were compared directly with Microsoft Learn. Registry mapping and target semantics agree; runtime enforcement and Windows Home remain unverified. For CSP entries, integer semantics are documented but native ADMX registry type still needs independent inspection.

| ID | Evidence | Limitation |
|---|---|---|
| Recall | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#allowrecallenablement): machine key WindowsAI, AllowRecallEnablement=0 | 24H2 build 26100.3915+, supported commercial editions; removes payload and snapshots, restart |
| AdvertisingId | [Privacy](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy#disableadvertisingid): machine AdvertisingInfo, DisabledByGroupPolicy=1 | Home not established |
| OnlineSpeech | [Privacy](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy#allowinputpersonalization): machine InputPersonalization, AllowInputPersonalization=0 | Cloud dictation affected |
| CrossDeviceClipboard | [Privacy](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy#allowcrossdeviceclipboard): machine Windows System, AllowCrossDeviceClipboard=0 | Clipboard sync affected |
| EdgeSidebar | [Edge](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/hubssidebarenabled): mandatory Edge key, HubsSidebarEnabled DWORD 0 | Personal Microsoft account profiles excluded; toolbar Copilot separate from Edge 141 |
| NotepadAI | [Notepad](https://learn.microsoft.com/en-us/windows/client-management/manage-notepad?tabs=reg): HKLM WindowsNotepad, DisableAIFeatures=1 | Commercial environment, Notepad 11.2503.16.0+, native type still to inspect |

22 other entries remain pending direct documentary comparison. No eligibility or mutation gates changed. This batch does not certify enforcement.

## Independent evidence batch 2 — 2026-12-04

| ID | Registry value and target | Evidence and limitations |
|---|---|---|
| RecallSnapshots | DisableAIDataAnalysis=1 | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#disableaidataanalysis), machine WindowsAI key matches; existing snapshots deleted; 24H2 26100.3915+ |
| ClickToDo | DisableClickToDo=1 | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#disableclicktodo), machine WindowsAI key matches; Insider Preview applicability |
| PaintCreator | DisableImageCreator=1 | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#disableimagecreator), machine Paint key matches |
| PaintCocreator | DisableCocreator=1 | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#disablecocreator), machine Paint key matches |
| PaintGenerativeFill | DisableGenerativeFill=1 | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#disablegenerativefill), machine Paint key matches |
| EdgeCompose | ComposeInlineEnabled=0 | [Edge](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/composeinlineenabled), mandatory Edge key and REG_DWORD match; Edge 115+, eligible commercial accounts |
| EdgeAIAPIs | BuiltInAIAPIsEnabled=0 | [Edge](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/builtinaiapisenabled), mandatory Edge key and REG_DWORD match; Edge 138+, personal Microsoft account profiles excluded |

Paint policies list builds 22621.4870 and 26100.3360 onward on supported editions. Windows CSP integer semantics do not independently establish native registry type; ADMX inspection remains pending. Total direct documentary comparisons: 13/28. No runtime enforcement or Home support established; no eligibility changes.

## Evidence batch 3 — 2026-12-04

Directly inspected Microsoft Learn pages in this batch:

| ID | Result | Evidence |
|---|---|---|
| LegacyCopilot | Key, name and target match; deprecated, excludes new Copilot | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#turnoffwindowscopilot) |
| SettingsAgent | Key, name and target match; Insider only, Pro excluded; retain review | [WindowsAI](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowsai#disablesettingsagent) |
| ActivityPublishing | Machine System key, name and zero target match | [Privacy](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy#publishuseractivities) |
| VoiceAboveLock | Machine AppPrivacy key and CSP target 2 match; exact ADMX element registry value pending | [Privacy](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy#letappsactivatewithvoiceabovelock) |
| AccountInfo | Machine AppPrivacy key and CSP target 2 match; exact ADMX element registry value pending; app exceptions override default | [Privacy](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy#letappsaccessaccountinfo) |
| ConsumerFeatures | Machine CloudContent key and name match; inverse CSP polarity, inspect ADMX enabled value; retain review | [Experience](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-experience#allowwindowsconsumerfeatures) |
| TailoredExperiences | User CloudContent key and name match; inverse CSP polarity, inspect ADMX enabled value; retain review | [Experience](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-experience#allowtailoredexperienceswithdiagnosticdata) |
| CloudSearch | Machine key and CSP target 0 match; exact ADMX element registry value pending; retain review | [Search](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-search#allowcloudsearch) |
| EdgeCopilot | Source inaccessible in this review; retain audit-only, no new verification | Existing catalogue source |

Three additional key/name/target matches, five partial comparisons, one inaccessible source. Cumulative recorded matches 16/28 (including earlier batches), five partial, seven unresolved. Native registry types and runtime enforcement remain separate gates. No mutation eligibility changes.

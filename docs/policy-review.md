# Policy mapping review — 2026-12-03

This is a partial documentary review, not runtime enforcement certification. All 28 catalogue entries retain their existing profile membership.

| IDs | Documentary result |
|---|---|
| RecallSnapshots, ClickToDo, PaintCreator, PaintCocreator, PaintGenerativeFill | Registry path/name and restrictive value confirmed in WindowsAI CSP |
| CrossDeviceClipboard, ActivityPublishing, ActivityUpload | Registry path/name and restrictive value confirmed in Privacy CSP |
| EdgeAIAPIs | Registry path/name and restrictive Boolean value confirmed; Edge 138+, personal Microsoft account profiles excluded |
| Remaining 19 entries | Independent mapping review still pending |

Sources:
- https://learn.microsoft.com/windows/client-management/mdm/policy-csp-windowsai
- https://learn.microsoft.com/windows/client-management/mdm/policy-csp-privacy
- https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/builtinaiapisenabled
- https://learn.microsoft.com/en-us/windows/client-management/manage-recall

Home edition enforcement remains unverified. ClickToDo is documented for Insider Preview. Registry equality is not evidence of feature enforcement. Recall snapshot deletion cannot be reversed by registry rollback.

Release blockers: remaining mapping review, controlled mutation and rollback, actual removal tests, final security review. No stable release certification.

## Additional documentary findings

Recall, LegacyCopilot, NotepadAI, EdgeCompose and EdgeSidebar registry mappings confirmed. ConsumerFeatures and CloudSearch policy intent, scope and registry key confirmed; ADMX value encoding still to be checked independently. Legacy Copilot is deprecated; Edge 141+ sidebar policy does not control the Copilot toolbar icon. ConsumerFeatures excludes Pro. No Home enforcement claim.

Sources: https://learn.microsoft.com/en-us/windows/client-management/manage-notepad?tabs=reg ; https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/composeinlineenabled ; https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/hubssidebarenabled ; https://learn.microsoft.com/windows/client-management/mdm/policy-csp-experience ; https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search

## Further source review

Microsoft Privacy CSP confirms ActivityFeed (0), AccountInfo (2), VoiceActivation (2), VoiceAboveLock (2), including scope and policy key. App-specific exceptions can override the default account-information restriction; voice-above-lock depends on voice activation. EdgeHistoryAISearchEnabled is a DWORD Boolean, supported from Edge 138, excluding personal Microsoft account profiles. AdvertisingId registry value 1 is documented in Microsoft's Windows privacy connection guide, alongside a separate non-policy setting; the policy alone is not proof of enforcement. TailoredExperiences user policy key/name confirmed; ADMX encoding still requires verification. Telemetry remains manual review, not a promise of zero diagnostics.

Sources:
- https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy
- https://learn.microsoft.com/en-us/windows/privacy/manage-connections-from-windows-operating-system-components-to-microsoft-services
- https://learn.microsoft.com/en-us/deployedge/microsoft-edge-browser-policies/edgehistoryaisearchenabled
- https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-experience

Cumulative review: 20 mappings documented, 3 partial (ConsumerFeatures, CloudSearch, TailoredExperiences), 5 outstanding (StartWebSuggestions, OnlineSpeech, Telemetry, SettingsAgent, EdgeCopilot). Earlier review findings are retained; runtime enforcement remains unverified.

## Release-candidate evidence boundary

OnlineSpeech: Microsoft Privacy CSP explicitly confirms the machine registry key, value name and restrictive value 0. ConsumerFeatures and TailoredExperiences: Experience CSP confirms key/name and restrictive intent, but CSP numeric values are not interchangeable with inverse-named ADMX registry values. CloudSearch: Search CSP confirms restrictive CSP value 0 and registry key, but does not show the registry value name in the mapping. These three remain partial. StartWebSuggestions remains unverified as a Start search restriction. Telemetry, SettingsAgent and EdgeCopilot remain manual review; no new mapping verification is claimed for them.

Sources: https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy ; https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-experience ; https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-search

Cumulative documentary status: 21 confirmed, 3 partial, 4 outstanding. For the release candidate the three partial entries and StartWebSuggestions are audit-only pending ADMX verification. This changes Privacy profile eligibility from 19 to 15. Existing registry values are not changed by this catalogue update. Existing backups remain restorable with warnings. No stable release certification.

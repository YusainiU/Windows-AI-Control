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

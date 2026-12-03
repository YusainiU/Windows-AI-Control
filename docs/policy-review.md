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

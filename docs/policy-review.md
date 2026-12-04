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

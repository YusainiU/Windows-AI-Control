# C-03–C-06 protected application contract

C-03: read-only screening reports edition, build, UBR, current-user application package version and 64-bit machine registry observation. Screening is not eligibility certification. Paint version requirements remain unresolved; all candidates remain blocked.

C-04: no executable helper shipped. Future signed administrator-owned helper must use its own fixed catalogue, authenticated caller and explicit consent; reject replay and concurrent requests; never execute caller code or accept caller paths. User-writable preview data is untrusted.

C-05: future helper must capture exact registry presence/type/value in administrator-owned transaction storage, verify a newly created restore point, persist intent before writes, and stop on any failed prerequisite. Recovery must preserve unrelated changes and distinguish partial failure from success. Existing restore point module is not a trusted transaction store.

C-06: readiness reports observed registry status (Absent, WrongType, Matches, Differs, Unknown). A match is not proof of effective policy enforcement. Future helper must independently reread after writes, compare essential compatibility observations, and report conflicts or unknowns without claiming success.

No actual writes, elevation, backup creation, restore point creation or GUI Apply activation in this commit. Native tests and signed helper implementation remain outstanding.

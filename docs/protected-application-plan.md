# Protected policy application request prototype

This module validates an in-memory request and produces a read-only plan. It is not an elevated helper, authorization mechanism or policy enforcement implementation. No registry writes, process launch or restore point creation.

Only NotepadAI, PaintCreator, PaintCocreator and PaintGenerativeFill are initial machine-scope candidates. They require separate edition, build, application version and effective policy verification before any write. Recall, account access, speech, unresolved policies and all other targets are excluded from this prototype. The existing CLI remains experimental; desktop Apply remains disabled.

A future signed administrator-owned helper must independently resolve the catalogue, authenticate the caller, verify consent, reject stale requests, serialize operations, establish recovery and verify results. Never trust this user-writable module as an elevation boundary.

# Application readiness native regression record

Maintainer-provided native Windows PowerShell output for commit 3a1324951ba7ff62053d9ed08085d45b2097e0d6 confirms all consolidated regression checks passed, including protected application preview and read-only readiness.

Observed edition CoreSingleLanguage, build 26300, UBR 10075. Notepad 11.2609.11.0: NotepadAI expected and observed DWORD 1, Matches. Paint 11.2609.441.0: PaintCreator, PaintCocreator and PaintGenerativeFill all Absent. All four candidates returned WriteAllowed false and overall Blocked, as designed.

This is read-only observation, not evidence of effective policy enforcement or successful mutation. Home edition applicability, Paint version applicability, trusted helper and transaction recovery remain unresolved. No policy changes authorized by this record.

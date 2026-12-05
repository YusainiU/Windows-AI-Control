# Consumer installer development plan

The existing verified beta ZIP remains unchanged. A future installer must be built and tested separately before publication.

## Target experience
Download a single Windows installer, double-click, confirm installation, launch from Start. No Git, shell commands or manual extraction.

## Implementation requirements
- Per-user installation, no elevation or machine-wide execution policy changes.
- Reuse the reviewed installation, update and uninstall safety checks; do not silently overwrite an existing installation or bypass monitoring ownership checks.
- Preserve reports, backups and existing Windows policies.
- Use a pinned, reviewed installer toolchain (candidate: Inno Setup), with reproducible build instructions and SHA-256 release checksums.
- Prefer Authenticode signing before general consumer distribution; unsigned builds may be blocked by Windows.
- Keep the existing protected beta gates. No automatic AI restrictions during installation.
- Test fresh install, upgrade, cancellation, failure recovery, shortcut ownership, uninstall and launch on a disposable Windows environment. Do not test destructive policy changes on the maintainer's primary computer.

## Beginner interface
Start with a plain-language overview, a Scan button and a clear explanation of matching, differing and unknown settings. Keep technical policy details under advanced controls. Explain why Apply is unavailable rather than promising AI removal.

## Illustrated guide
Use genuine screenshots of the published download page, Explorer extraction, setup window and first audit. Redact personal paths and identifiers. Do not substitute fabricated screenshots.

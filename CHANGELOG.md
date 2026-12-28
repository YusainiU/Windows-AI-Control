# Changelog

## v0.1.0-beta.3 — consumer beta review candidate

Offline Audit, Preview, reports and manual policy guidance. The per-user installer builds from an exact commit and produces SHA-256 and signing-status metadata. Packaged native commands are limited to preview. Policy and recovery mutations and privileged helper deployment are disabled. The review build is unsigned.

## v0.1.0-beta.2 — development candidate, unpublished

Beginner start screen, basic/advanced navigation, plain-language policy names, simplified scan summary, and experimental single-file installer with update and uninstall registration. Protected Apply remains disabled. EXE compilation, signing and native lifecycle acceptance remain outstanding. Not approved for distribution.


## v0.1.0-beta.1 — candidate, unpublished

Protected public beta; not a stable release. Includes 28 AI/privacy catalogue entries, desktop and graphical setup, custom selection, audit/preview, HTML reports, monitoring, retention cleanup, local ADMX inspection, Office sign-in and essential service diagnostics, compatibility baseline comparison and CSV export.

Actual Apply and destructive recovery controls remain disabled in the desktop. Experimental CLI mutations require explicit opt-in and verified recovery prerequisites. Do not use experimental mutations on a primary computer. Registry matches and ADMX evidence do not establish enforcement. Windows Home enforcement, actual rollback, Recall/Copilot removal and Office activation compatibility are not certified. No privileged helper or signed installer is provided.

Native desktop: 17/17 maintainer-reported checks passed, including existing Excel sign-in. CI workflow 50 passed before packaging changes. See native validation record for scope.

Extract the entire ZIP into a local folder, verify its SHA-256 against the separately published checksum, review source and run Setup.cmd as a standard user. Do not bypass organization-managed restrictions. Checksums verify integrity against a trusted checksum, not publisher identity.

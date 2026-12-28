# SignPath Foundation application draft

## Project

**Name** Windows AI Control

**Licence** GNU General Public License version 3. The repository publishes the licence and source. The installer includes a self-contained .NET runtime and uses Inno Setup. The requested signing scope is project-built executables. Confirm the bundled components and restrict signing configuration to project-owned binaries. [Licence](https://github.com/YusainiU/Windows-AI-Control/blob/8b45f7144310686849f284aeefca028de719f066/LICENSE)

Windows AI Control is an independent Windows 11 desktop application for auditing AI and privacy settings, previewing proposed restrictions, generating HTML reports and providing manual guidance. The public installer runs per user, and the published application works offline. It requires no application account or subscription. Actual policy Apply and Rollback are disabled in the public beta.

The project is developing an opt-in elevated helper for four fixed machine-wide policy settings in Notepad and Paint. The intended flow uses Windows UAC, binds the initiating user and session, shows the settings for explicit confirmation and checks a restore-point prerequisite. The helper records the original values and preserves conflicting changes during rollback. Production operation and supported-edition enforcement still require acceptance. The public installer has no privileged helper deployment.

- [Public repository](https://github.com/YusainiU/Windows-AI-Control)
- [Existing unsigned EXE pre-release](https://github.com/YusainiU/Windows-AI-Control/releases/tag/v0.1.0-beta.3)
- [Installer source and release tag target](https://github.com/YusainiU/Windows-AI-Control/commit/8b45f7144310686849f284aeefca028de719f066)

## Build origin

The published unsigned installer has SHA-256 `53f7b3d08969aff539b1d46a2f21e129d87f4f669f848cca1561ca71ae46c25e`. Its metadata records the exact source, .NET SDK 10.0.405 and Inno Setup 7.1.1. The accepted installer was built locally. A separate GitHub-hosted Windows job built and tested the same source revision with the runner's compiler. That run demonstrates the source build and regression results. Its output did not produce the published installer bytes or a SignPath origin attestation. [Published metadata](https://github.com/YusainiU/Windows-AI-Control/releases/download/v0.1.0-beta.3/build-metadata.json) · [Security contract build](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52268485290) · [PowerShell regression](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52268485387)

For future signing, use a GitHub-hosted release build from the exact reviewed source. Upload the unsigned build output as a GitHub Actions artifact in that workflow and submit its artifact ID through SignPath's trusted GitHub build integration. Restrict the allowed repository, workflow and release refs. Keep signing credentials outside source and away from pull-request jobs. Separate test jobs which install temporary trust from the release signing job. Record the approved source and unsigned and signed checksums. Check installer and helper product name and version restrictions before submission. SignPath onboarding and an approved policy are prerequisites for a signing request. [GitHub origin verification](https://docs.signpath.io/trusted-build-systems/github)

## Proposed approval arrangements

The development workflow retains its unsigned installer, checksum and build metadata as a short-lived GitHub Actions artifact for build-origin review. The existing beta.3 release uses its original accepted files. [Workflow definition](../.github/workflows/security-contract.yml)

The installer stage of run `52363150821` uploaded artifact `18078676469` for commit `4e1ff235687bfc75c7b6ee8c9acef9ec1fcf5f57`. The downloaded unsigned EXE matched its metadata and checksum file with SHA-256 `653cc4d5571e6e9f67d6ae881eb2f80aecec821f62ce30d62a5154a57928cc08`. The later bootstrap build in that run failed. This evidence covers installer build origin only. [Hosted run](https://github.com/YusainiU/Windows-AI-Control/actions/runs/52363150821)

The repository owner, GitHub account [YusainiU](https://github.com/YusainiU), is the proposed signing approver and project administrator. The owner should confirm their own contributor and reviewer roles and identify any other authorised maintainers using their actual accounts. A reviewed change must cover the build definition and dependencies as well as source. Require the owner or another expressly designated maintainer to approve each signing request after checking the exact source revision, automated results, artifact inventory and release scope. Retain GitHub and SignPath records. Do not self-certify an additional reviewer or approver.

## Owner review before submission

- Confirm that every authorised contributor has MFA enabled for GitHub and, once invited, SignPath. The maintainer must configure MFA and grant any requested GitHub App repository access personally. Credentials and recovery codes belong in the maintainer's own accounts.
- Confirm the repository ownership, named roles, dependency licence inventory and first artifact signing scope. Ask the Foundation to confirm whether the existing experimental EXE pre-release qualifies and how to demonstrate project reputation. Acceptance is at the Foundation's discretion.
- Review the [draft signing policy](code-signing-policy.md). Publish the policy and the provider credit on the project and release pages only when accurate. Complete the provider's account and repository steps after approval. This draft requests the free open-source programme and carries no paid commitment.

The Foundation requires an existing release in the intended format, active maintenance, documented functionality, eligible open-source licensing, build origin verification, contributor MFA and manual approval. An EXE is now publicly available. The provider's reputation review, exact signing configuration, access and MFA checks remain open. [Foundation terms](https://signpath.org/terms) · [Application form](https://signpath.org/apply.html)

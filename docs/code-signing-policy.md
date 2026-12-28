# Code signing policy

**Draft for owner review.** The current beta.3 installer and its bundled project helper are unsigned. The project plans to request free code signing through SignPath.io using a SignPath Foundation certificate, subject to acceptance.

The repository owner is the proposed release signer approver. Record confirmed authors, reviewers and approvers here before enabling signing. Contributors who can change source, build configuration or signing policy must use MFA for their GitHub and SignPath accounts. A maintainer reviews changes from contributors without commit rights.

Sign only project-owned executables built by the designated trusted GitHub Actions release workflow from an approved source revision. The workflow records source identity and asset digests. A designated maintainer approves each request after checking source, CI, package contents, product metadata and release scope. Development certificates and credentials are confined to disposable development fixtures. They cannot supply production publisher or release approval.

Windows AI Control runs locally. The application does not transmit information unless a user explicitly requests an external action, such as opening a documentation link. Audit and recovery files can contain local system information. Review them before sharing. Operating-system certificate checks and third-party tooling follow their own policies. Release notes describe installation, removal and any privileged operations enabled in that release.

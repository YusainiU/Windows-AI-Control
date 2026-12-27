# Windows AI Control — agent instructions

Read docs/DEVELOPMENT-HANDOVER.md, DEVELOPMENT-ROADMAP.md, SECURITY-REQUIREMENTS.md and TESTING-STATUS.md (all under docs/) before editing. Review current source, git status/history and CI; source and actual evidence take precedence over historical summaries. Baseline 835327922ac5306ace0bcf6bc240b80c74b8f8c5 on feature/consumer-experience. Continue existing work, not a rewrite. Initially present reconciled status and next package, await owner approval.

## Working rules
- Zero budget for development, testing, signing, distribution and operation. Use existing equipment and entitlements, free tools, standard GitHub-hosted CI within free allowances, and genuinely free resources. Do not acquire certificates, paid signing, tokens, hardware, VM hosting, cloud services, subscriptions or other paid dependencies.
- Preserve offline operation without an online freshness service, mandatory accounts, subscriptions or telemetry. Only pursue free production signing after eligibility and trust are verified. Keep development certificates in isolated fixtures. Avoid re-testing unavailable physical TPM paths. Obtain owner approval before revising mandatory gates or release scope.
- Owner wants a finished application, not endless prototypes. Combine related implementation into substantial packages; use CI, reserve manual testing for major acceptance gates. No per-test documentation commits or optional scope expansion.
- Native Windows checkout is preferred for Windows testing; VS Code and GUI must run unelevated. WSL is useful for source editing. Owner has no disposable Windows VM and primary PC must not be used for destructive tests.
- Never elevate user-writable scripts/binaries or enable production Apply/rollback until mandatory gates in SECURITY-REQUIREMENTS are met. Do not bypass gates to make tests pass.
- Never change real Windows policy settings, uninstall apps, remove Recall, change restore points or essential services on owner's PC without separate explicit approval. Use disposable fixtures and CI.
- Preserve Office sign-in, Defender, firewall, Windows Update, WSL, search indexing and normal apps.
- Keep fixed allowlisted policy targets; no arbitrary paths or commands in privileged requests. Distinguish configuration from effective enforcement and Home compatibility.
- Do not silently overwrite local changes, force push, merge main, tag or publish without approval. Keep secrets and signing private keys out of Git.
- Use normal Git hooks. Explain any narrowly scoped override that is genuinely necessary.
- Report actual commit, test results, limitations and next work. Never claim CI success from a pending run or fixture success as production acceptance. Update handover status at substantial milestones.

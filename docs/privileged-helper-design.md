# Privileged helper design — not implemented

The standard-user desktop must never elevate code from LOCALAPPDATA, a checkout, or a caller-selected path. A future helper requires administrator-owned installation under Program Files with verified ACLs, trusted signed distribution, and a fixed executable and catalogue. Do not accept arbitrary registry paths, PowerShell text, script paths or backup paths from callers.

Use a narrowly scoped request schema with fixed action and policy identifiers, validate the caller SID and target scope, and reject unknown fields. Resolve targets from the protected catalogue. Require explicit consent, verified recovery prerequisites, and a separate approval for destructive operations. Keep HKCU operations in the intended user's context; alternate administrator credentials are not equivalent.

Before enabling mutations, test tampered requests, ACLs, reparse points, concurrency, recovery failures and actual Windows enforcement in disposable environments. Until then the existing protected beta gates remain; no privileged helper is shipped.

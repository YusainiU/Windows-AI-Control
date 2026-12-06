# Storage boundary foundation

Handle fixture uses GetFileInformationByHandle to inspect volume serial, file index and link count of an already-open ordinary file. Creates a hard link only inside a fresh temporary fixture, rejects link count greater than one, removes alias and verifies original identity. Requires Windows filesystem supporting hard links; failure is not silently skipped. This is not integrated into persistence, does not open with OPEN_REPARSE_POINT, does not secure ancestors or prevent races. No privileged operations.

Compiled preview mapping matches four existing PolicyCatalog tuples, fixed HKLM/64-bit/DWORD, value 1. Uses existing strict Preview parser. No public helper command, registry access, elevation or Apply. Production provisioning design remains in privileged-helper-design.md. Future provisioning must establish trusted executable and storage identity, ancestor ACLs and handle-relative access; independently protected checkpoint state must be outside caller control. Paired replay by trusted administrators is not solved by local HMAC. Recovery remains read-only and fail closed.

SB-02/04/08/09/10 initial fixture implementation; SB-01/03/05/06/07 outstanding beyond prior design/prototypes. Native and CI verification pending.

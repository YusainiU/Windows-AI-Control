# Integrated helper preview

--preview accepts bounded UTF-8 JSON on stdin until EOF, emits JSON on stdout and exits 0 for compiled preview or 2 for invalid request/input failure. No registry access or elevation. Independent child tests valid preview, Apply rejection, arbitrary path, malformed and oversized input. Caller must close stdin and impose timeout; not an authenticated IPC service.

Persistence fixture reads and lock now inspect opened file handles; hard-linked journal rejection tested with allowed-name alias. Still follows paths before inspection, no race-resistant traversal or protected ancestor ACLs. Native API errors may propagate; no production error contract. No privileged execution. IH-01/04/08/09/10 initial implementation; IH-02/03/05/06/07 outstanding. Native/CI verification pending. No new dependencies.

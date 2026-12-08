# Registry recovery after writer exit

Disposable CI fixture creates a random HKCU test key and temporary directory. A separate writer records intent, changes the first DWORD, records the second intent and exits normally. Parent waits for exit, reloads DPAPI CurrentUser key and anchor and recovers original values. No production policy paths. This is controlled exit, not abrupt termination or power-loss acceptance. Caller-owned temporary storage and same-user DPAPI are not a privilege boundary. The separate protected storage acceptance remains distinct. Production Apply remains disabled.

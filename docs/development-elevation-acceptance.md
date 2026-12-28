# Disposable Windows desktop acceptance

Use a disposable Windows 11 x64 environment with an interactive administrator account that has UAC enabled and both linked tokens. The normal GUI and client must run under that account's limited token. The hosted job checks provisioning and protected launch with temporary signing credentials. It cannot substitute for a person approving the Windows consent prompt.

## Build and provision

Build the managed client with `dotnet build security/SecurityContract -c Release -p:WacDevelopment=true`. The Windows job shows the exact self-contained worker and Native AOT bootstrap publish commands. Sign those two binaries with a certificate trusted only inside the disposable system. Move the reviewed provisioning executable into an administrator-controlled location before running it from the disposable administrator session.

Run `--development-provision` with the signed worker path, signed bootstrap path and reviewed development certificate SHA-256 thumbprint. Provisioning stages both binaries from data streams and publishes a create-only development approval. Use a fresh disposable environment if a previous profile is present. To test the Windows restore-point prerequisite on that desktop, append `--windows-restore-points` during provisioning. That option can create actual Windows restore points. The default uses synthetic evidence.

The development installation uses `Program Files\Windows AI Control Development`, with an Administrator/SYSTEM-only `transaction-storage` directory under it. The registry backend writes only below a randomly selected development subtree in HKCU. The production paths and beta installer entry point are separate.

## One interactive pass

Open Windows PowerShell 5.1 unelevated and launch `Windows-AI-Control-GUI.ps1 -DevelopmentOperations` with `-STA`. Turn on advanced tools. In **Policies**, select **Custom** and the four Notepad and Paint policies.

1. Select **Apply to development fixture** and decline the Windows UAC prompt. The GUI should report cancellation. Repeat and accept Windows UAC, then decline the helper's confirmation. The fixture should still have no protected transaction.
2. Accept both prompts. Confirm that the helper describes all four isolated settings and the GUI shows four outcomes and a transaction ID.
3. Close and reopen the desktop. In **Recovery**, select **Find development transaction**. Confirm it shows the same ID. Select **Roll back development transaction** and approve both prompts. Verify the original development values and that discovery reports no available transaction. For the Windows restore-point variant, verify creation and reuse of the transaction's original restore point.
4. In a separate disposable account case, verify that another administrator's credentials cannot authorize the initiating request. Record the Windows edition, build and results. Keep production policies and the beta installer outside this pass.

The automated suite retains its conflict and abrupt-interruption coverage. The installed native bootstrap probe uses existing runner rights and a read-only request to check worker image and parent process. Interactive UAC, WPF clicks, native consent and real Windows restore points still need the interactive pass.

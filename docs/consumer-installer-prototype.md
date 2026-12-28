# Build the consumer beta installer

Use a clean Windows checkout at the reviewed commit, the .NET 10 SDK and a reviewed Inno Setup compiler with a valid Pyrsys B.V. signature. Use the compiler's independently reviewed SHA-256 and a new output directory outside the checkout.

```powershell
.\scripts\Build-ConsumerInstaller.ps1 `
  -Compiler 'C:\Program Files\Inno Setup 7\ISCC.exe' `
  -ExpectedCompilerSHA256 '<reviewed compiler SHA-256>' `
  -ExpectedCommit '<reviewed full commit SHA>' `
  -OutputDirectory "$env:TEMP\Windows-AI-Control-beta3"
```

The build runs the regression suite, archives the specified commit, packages the self-contained x64 preview and checks that the installed native command surface rejects fixture and mutation commands. Keep the installer, checksum and build metadata together. The candidate is unsigned. Obtain owner approval before any release.

For exact-artifact acceptance, use a disposable Windows 11 desktop with a normal user account. Verify the checksum before testing. Start and cancel fresh Setup, then verify the app and Installed apps entry are absent. Install, open Windows AI Control from Start, and verify the displayed version, Audit, Preview and HTML report. Cancel an offered update and verify the installed files and registration are unchanged. Complete the update and verify the version, retained previous copy and reports. Cancel removal from Installed apps, then complete it and check that app registration and shortcuts are gone and reports remain. Record the version, artifact hash, Windows edition, and outcome of each operation.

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

Use the [beta.3 owner acceptance checklist](beta3-owner-acceptance.md) for the accepted review artifact and exact Windows 11 desktop test steps.

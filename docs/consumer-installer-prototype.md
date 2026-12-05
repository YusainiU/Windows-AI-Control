# Consumer installer development build

The prototype supports fresh installation and confirmed updates using the existing lifecycle scripts. Close the app and disable monitoring before updates. Existing installation ownership checks remain mandatory. Shortcut errors are reported separately from successful installation.

Build on Windows with a reviewed, validly signed Inno Setup 6 compiler. Verify the publisher and compiler version independently. Run scripts/Build-ConsumerInstaller.ps1 with -Compiler pointing to ISCC.exe and -OutputDirectory pointing to a new directory outside the checkout. The build records compiler version/hash, source commit and installer SHA-256. It does not sign the installer or pin a compiler version.

The installer is not yet compiled or runtime tested. It does not register a Windows uninstaller; use the existing ZIP maintenance setup for uninstall until a separately staged maintenance mechanism is implemented. No automatic policy changes. Do not distribute this prototype. The application version remains beta.1 pending release preparation.

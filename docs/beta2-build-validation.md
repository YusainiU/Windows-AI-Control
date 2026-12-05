# Beta.2 build and validation

The development branch is version 0.1.0-beta.2, not a published release. CI #63 passed on the preceding commit. Build from a clean checkout using native Windows PowerShell. Obtain Inno Setup from https://jrsoftware.org/isinfo.php and independently verify the publisher and exact compiler hash. The build requires that reviewed hash and a valid signature; it does not supply a trusted hash itself.

Example (replace placeholders with independently verified values):

    .\scripts\Build-ConsumerInstaller.ps1 -Compiler 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' -ExpectedCompilerSHA256 '<reviewed SHA256>' -OutputDirectory "$env:TEMP\Windows-AI-Control-beta2-build"

The output directory must not exist and its parent must exist. Build uses a tracked Git archive, not arbitrary ignored working files, and retains source.zip, extracted source, EXE, checksum and build-metadata.json. Do not distribute the entire build directory. No signing is performed.

Run read-only GUI acceptance on the primary computer if desired; use disposable Windows for fresh install/update/uninstall lifecycle. Do not publish until the acceptance checklist passes. The existing ZIP route remains available. No actual AI changes are enabled in the desktop.

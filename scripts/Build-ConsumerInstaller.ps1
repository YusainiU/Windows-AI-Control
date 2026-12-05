#Requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Compiler,[Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/InstallSafety.psm1') -Force
$compilerPath=(Resolve-Path -LiteralPath $Compiler).ProviderPath
if([IO.Path]::GetFileName($compilerPath) -ne 'ISCC.exe'){throw 'Select a reviewed Inno Setup compiler (ISCC.exe).'}
Assert-ControlAncestors $compilerPath
$signature=Get-AuthenticodeSignature -LiteralPath $compilerPath
if($signature.Status -ne 'Valid'){throw 'Compiler signature is not valid.'}
Write-Host "Compiler signer: $($signature.SignerCertificate.Subject)"
$dirty=@(& git -C $root status --porcelain --untracked-files=normal)
if($LASTEXITCODE -ne 0 -or $dirty.Count){throw 'Use a clean reviewed checkout.'}
$commit=& git -C $root rev-parse HEAD
if($LASTEXITCODE -ne 0){throw 'Cannot determine commit.'}
$out=[IO.Path]::GetFullPath($OutputDirectory)
Assert-ControlAncestors ([IO.Path]::GetDirectoryName($out))
if(Test-Path -LiteralPath $out){throw 'Choose a new output directory.'}
& (Join-Path $root 'tests/Run-Tests.ps1')
New-Item -ItemType Directory -Path $out|Out-Null
& $compilerPath "/O$out" (Join-Path $root 'installer/Windows-AI-Control.iss')
if($LASTEXITCODE -ne 0){throw 'Installer compilation failed.'}
$file=Join-Path $out 'Windows-AI-Control-Setup.exe'
$hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  Windows-AI-Control-Setup.exe"|Set-Content -LiteralPath (Join-Path $out 'Windows-AI-Control-Setup.sha256') -Encoding ASCII
[pscustomobject]@{Commit=$commit;Installer=$file;SHA256=$hash;CompilerVersion=(Get-Item -LiteralPath $compilerPath).VersionInfo.FileVersion;CompilerSHA256=(Get-FileHash -LiteralPath $compilerPath).Hash}

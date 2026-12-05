#Requires -Version 5.1
[CmdletBinding()]
param([string]$OutputDirectory=(Join-Path $env:TEMP 'Windows-AI-Control-release'))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$version=(Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+-beta\.\d+$'){throw 'Expected beta version'}
$commit=(& git -C $root rev-parse HEAD)
if($LASTEXITCODE -ne 0){throw 'Git revision unavailable'}
$dirty=@(& git -C $root status --porcelain --untracked-files=normal)
if($LASTEXITCODE -ne 0 -or $dirty.Count){throw 'Use a clean reviewed checkout'}
& (Join-Path $root 'tests/Run-Tests.ps1')
$name="Windows-AI-Control-v$version"
New-Item -ItemType Directory -Path $OutputDirectory -Force|Out-Null
Import-Module (Join-Path $root 'modules/InstallSafety.psm1') -Force
Assert-ControlAncestors $OutputDirectory
$zip=Join-Path $OutputDirectory "$name.zip"
$sum=Join-Path $OutputDirectory "$name.sha256"
if((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath $sum)){throw 'Output already exists; choose a fresh directory'}
$paths=@('Setup.cmd','Setup-GUI.ps1','Launch-GUI.cmd','Windows-AI-Control-GUI.ps1','windows-ai-control.ps1','config','modules','scripts','tests','docs','README.md','CHANGELOG.md','LICENSE','VERSION')
& git -C $root archive --format=zip "--prefix=$name/" "--output=$zip" $commit -- @paths
if($LASTEXITCODE -ne 0){throw 'Git archive failed'}
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name.zip"|Set-Content -LiteralPath $sum -Encoding ASCII
[pscustomobject]@{Version=$version;Commit=$commit;Archive=$zip;Checksum=$sum;SHA256=$hash}

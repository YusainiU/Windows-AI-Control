#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param()
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
if(Test-Path -LiteralPath $dest){throw 'Installation already exists. Disable monitoring and rename the existing folder before installing an update.'}
if($PSCmdlet.ShouldProcess($dest,'Install reviewed local copy')){
 New-Item -ItemType Directory -Path $dest|Out-Null
 foreach($name in @('windows-ai-control.ps1','modules','config','docs','tests','README.md','LICENSE','scripts')){
 Copy-Item -LiteralPath (Join-Path $root $name) -Destination $dest -Recurse -ErrorAction Stop
 }
 & (Join-Path $dest 'tests/Test-Catalog.ps1')
 Write-Host "Installed: $dest"
}

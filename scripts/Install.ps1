#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param()
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/InstallSafety.psm1') -Force
$root=Split-Path $PSScriptRoot -Parent
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
Assert-ControlAncestors $env:LOCALAPPDATA
Assert-ControlAncestors $PSScriptRoot
if(Test-Path -LiteralPath $dest){throw 'Installation already exists. Disable monitoring and rename the existing folder before installing an update.'}
if($PSCmdlet.ShouldProcess($dest,'Install reviewed local copy')){
 $stage="$dest.stage-$([guid]::NewGuid())"
 try{
 New-Item -ItemType Directory -Path $stage|Out-Null
 foreach($name in @('windows-ai-control.ps1','Windows-AI-Control-GUI.ps1','Launch-GUI.cmd','Setup-GUI.ps1','Setup.cmd','VERSION','modules','config','docs','tests','README.md','LICENSE','CHANGELOG.md','scripts')){
 Assert-ControlTree (Join-Path $root $name)
 Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage -Recurse -ErrorAction Stop
 }
 $native=Join-Path $root 'native-preview'
 if(Test-Path -LiteralPath $native){
  Assert-ControlTree $native
  Copy-Item -LiteralPath $native -Destination $stage -Recurse -ErrorAction Stop
 }
 Assert-ControlTree $stage
 & (Join-Path $stage 'tests/Test-Catalog.ps1')
 Set-Content -LiteralPath (Join-Path $stage '.windows-ai-control-install') -Value 'WindowsAIControl-v1'
 if(Test-Path -LiteralPath $dest){throw 'Destination appeared during installation'}
 Move-Item -LiteralPath $stage -Destination $dest
 }catch{if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force};throw}
 Write-Host "Installed: $dest"
}

#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param()
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/InstallSafety.psm1') -Force
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
Assert-ControlAncestors $env:LOCALAPPDATA
Assert-ControlAncestors $PSScriptRoot
if(!(Test-Path -LiteralPath $dest)){return}
if((Get-Item -LiteralPath $dest).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Refusing reparse point'}
Assert-ControlTree $dest
if(!(Test-Path -LiteralPath (Join-Path $dest '.windows-ai-control-install') -PathType Leaf) -or (Get-Content -LiteralPath (Join-Path $dest '.windows-ai-control-install') -Raw).Trim() -ne 'WindowsAIControl-v1'){throw 'Installation ownership marker missing or invalid; review directory manually'}
Assert-ControlTree $dest
Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerRegistration.psm1') -Force
Assert-ConsumerRegistration
if($PSCmdlet.ShouldProcess($dest,'Remove application files and current user monitoring task; preserve reports and policies')){
 Import-Module (Join-Path $PSScriptRoot '../modules/Monitoring.psm1') -Force
 Unregister-ControlMonitor
 # Move the owned application out of its live location before deleting files.
 $retired=Join-Path $env:LOCALAPPDATA ('Windows-AI-Control-App.removed-'+[guid]::NewGuid())
 Assert-ControlAncestors $retired
 Move-Item -LiteralPath $dest -Destination $retired -ErrorAction Stop
 try {
  Unregister-ConsumerUninstall
 } catch {
  if(!(Test-Path -LiteralPath $dest)){Move-Item -LiteralPath $retired -Destination $dest -ErrorAction Stop}
  throw
 }
 Assert-ControlTree $retired
 try { Remove-Item -LiteralPath $retired -Recurse -Force -ErrorAction Stop }
 catch { Write-Warning "Application unregistered; retired files remain at $retired. Review manually." }
}

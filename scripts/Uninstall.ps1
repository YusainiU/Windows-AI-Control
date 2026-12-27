#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param()
$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
try {
 if([Security.Principal.WindowsPrincipal]::new($identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
  throw 'Close setup and use your normal Windows account.'
 }
} finally { $identity.Dispose() }
Import-Module (Join-Path $PSScriptRoot '../modules/InstallSafety.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerLifecycle.psm1') -Force
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
Assert-ControlAncestors $env:LOCALAPPDATA
Assert-ControlAncestors $PSScriptRoot
Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerRegistration.psm1') -Force
if($PSCmdlet.ShouldProcess($dest,'Remove application files and current user monitoring task; preserve reports and policies')){
 $lock=Enter-ControlMaintenance
 try {
  Assert-ConsumerRegistration
  Repair-ControlMaintenance $dest -RegistrationPresent:(Test-Path -LiteralPath (Get-ConsumerRegistration).Key)
  if(!(Test-Path -LiteralPath $dest)){return}
  Assert-ControlInstallation $dest
  Import-Module (Join-Path $PSScriptRoot '../modules/Monitoring.psm1') -Force
  Unregister-ControlMonitor
  $retired="$dest.uninstall-pending"
  Move-ControlInstallation $dest $retired
  try {
   Unregister-ConsumerUninstall
  } catch {
   if(!(Test-Path -LiteralPath $dest)){Move-ControlInstallation $retired $dest}
   throw
  }
  $removed="$dest.removed-$([guid]::NewGuid())"
  try { Move-ControlInstallation $retired $removed }
  catch {
   Write-Warning "Application unregistered. Setup retained its files at $retired."
   return
  }
  Remove-ControlStage $removed
 } finally { Exit-ControlMaintenance $lock }
}

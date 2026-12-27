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
Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerLifecycle.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerRegistration.psm1') -Force
$root=Split-Path $PSScriptRoot -Parent
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
if([IO.Path]::GetFullPath($root).TrimEnd('\') -eq [IO.Path]::GetFullPath($dest).TrimEnd('\')){
 throw 'Run Update.ps1 from a separate reviewed checkout.'
}
if(!$PSCmdlet.ShouldProcess($dest,'Stage the update and retain the previous application')){return}
$lock=Enter-ControlMaintenance
try {
 Assert-ConsumerRegistration
 Repair-ControlMaintenance $dest -RegistrationPresent:(Test-Path -LiteralPath (Get-ConsumerRegistration).Key)
 Assert-ControlInstallation $dest
 $owner=[Security.Principal.WindowsIdentity]::GetCurrent()
 try { $name="WindowsAIControl-$($owner.User.Value)" } finally { $owner.Dispose() }
 if(Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue){throw 'Disable monitoring before updating.'}
 $stage=New-ControlApplicationStage -Source $root -Destination $dest
 $pending="$dest.update-pending"
 try {
  Move-ControlInstallation $dest $pending
  try { Move-ControlInstallation $stage $dest }
  catch {
   if(!(Test-Path -LiteralPath $dest)){Move-ControlInstallation $pending $dest}
   throw
  }
  try { Repair-ControlMaintenance $dest }
  catch { Write-Warning "The update is installed. Setup retained the previous application at $pending." }
  Write-Host "Updated: $dest"
 } finally { Remove-ControlStage $stage }
} finally { Exit-ControlMaintenance $lock }

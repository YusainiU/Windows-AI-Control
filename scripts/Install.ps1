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
if(!$PSCmdlet.ShouldProcess($dest,'Install the reviewed local copy')){return}
$lock=Enter-ControlMaintenance
try {
 Assert-ConsumerRegistration
 Repair-ControlMaintenance $dest -RegistrationPresent:(Test-Path -LiteralPath (Get-ConsumerRegistration).Key)
 if(Test-Path -LiteralPath $dest){throw 'An installation already exists. Use Update.ps1 or run the setup wizard.'}
 $stage=New-ControlApplicationStage -Source $root -Destination $dest
 try { Move-ControlInstallation $stage $dest }
 finally { Remove-ControlStage $stage }
 Write-Host "Installed: $dest"
} finally { Exit-ControlMaintenance $lock }

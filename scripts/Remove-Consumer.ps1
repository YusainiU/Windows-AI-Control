#Requires -Version 5.1
param()
$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
try {
 if([Security.Principal.WindowsPrincipal]::new($identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
  throw 'Close setup and use your normal Windows account.'
 }
} finally { $identity.Dispose() }
Add-Type -AssemblyName System.Windows.Forms
$maintenanceLock=$null
try{
 $root=Split-Path $PSScriptRoot -Parent
 Import-Module (Join-Path $root 'modules\InstallSafety.psm1') -Force
 Import-Module (Join-Path $root 'modules\ConsumerLifecycle.psm1') -Force
 Import-Module (Join-Path $root 'modules\ConsumerRegistration.psm1') -Force
 $r=Get-ConsumerRegistration
 if([IO.Path]::GetFullPath($root) -ne [IO.Path]::GetFullPath($r.Location)){throw 'Run from the installed application.'}
 Assert-ConsumerRegistration
 Assert-ControlInstallation $root
 if([Windows.Forms.MessageBox]::Show('Close Windows AI Control before continuing. Remove the application? Reports, backups and Windows settings will be retained.','Uninstall Windows AI Control','YesNo','Question') -ne 'Yes'){exit 2}
 $maintenanceLock=Enter-ControlMaintenance
 Assert-ConsumerRegistration
 Assert-ControlInstallation $root
 $stage=Join-Path $env:LOCALAPPDATA ('Windows-AI-Control-maintenance-'+[guid]::NewGuid())
 Assert-ControlAncestors $env:LOCALAPPDATA
 New-Item -ItemType Directory -Path $stage -ErrorAction Stop|Out-Null
 try{
  Copy-Item -LiteralPath (Join-Path $root 'modules') -Destination $stage -Recurse
  New-Item -ItemType Directory -Path (Join-Path $stage 'scripts')|Out-Null
  foreach($name in @('Uninstall.ps1','Shortcuts.ps1')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $stage 'scripts')}
  Assert-ControlTree $stage
  & (Join-Path $stage 'scripts/Uninstall.ps1')
  try{& (Join-Path $stage 'scripts/Shortcuts.ps1') -Remove}catch{[void][Windows.Forms.MessageBox]::Show("Application removed; shortcut cleanup failed: $($_.Exception.Message)",'Windows AI Control')}
 }finally{
  Remove-ControlStage $stage
 }
 [void][Windows.Forms.MessageBox]::Show('Application removed. Reports and backups retained.','Windows AI Control')
 exit 0
}catch{
 [void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'Uninstall failed')
 exit 1
}finally{
 if($maintenanceLock){Exit-ControlMaintenance $maintenanceLock}
}

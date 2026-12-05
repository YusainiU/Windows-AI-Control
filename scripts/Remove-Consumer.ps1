#Requires -Version 5.1
param()
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
try{
 $principal=[Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
 if($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Use your normal Windows account.'}
 $root=Split-Path $PSScriptRoot -Parent
 Import-Module (Join-Path $root 'modules\InstallSafety.psm1') -Force
 Import-Module (Join-Path $root 'modules\ConsumerRegistration.psm1') -Force
 $r=Get-ConsumerRegistration
 if([IO.Path]::GetFullPath($root) -ne [IO.Path]::GetFullPath($r.Location)){throw 'Run from the installed application.'}
 Assert-ControlAncestors $root
 Assert-ControlTree $root
 Assert-ConsumerRegistration
 if((Get-Content -LiteralPath (Join-Path $root '.windows-ai-control-install') -Raw).Trim() -ne 'WindowsAIControl-v1'){throw 'Invalid installation marker.'}
 if([Windows.Forms.MessageBox]::Show('Close Windows AI Control before continuing. Remove the application? Reports, backups and Windows settings will be retained.','Uninstall Windows AI Control','YesNo','Question') -ne 'Yes'){exit 2}
 & (Join-Path $PSScriptRoot 'Shortcuts.ps1') -Remove
 & (Join-Path $PSScriptRoot 'Uninstall.ps1')
 Unregister-ConsumerUninstall
 [void][Windows.Forms.MessageBox]::Show('Application removed. Reports and backups retained.','Windows AI Control')
 exit 0
}catch{
 [void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'Uninstall failed')
 exit 1
}

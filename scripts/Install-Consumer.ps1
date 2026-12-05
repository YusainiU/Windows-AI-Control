#Requires -Version 5.1
param([switch]$UpdateConfirmed)
$ErrorActionPreference='Stop'
$logging=$false
$log=$null
try {
 $principal=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
 if($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Run setup as your normal Windows user, not as administrator.'}
 Import-Module (Join-Path $PSScriptRoot '../modules/InstallSafety.psm1') -Force
 Assert-ControlAncestors $env:LOCALAPPDATA
 $logDir=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-SetupLogs'
 Assert-ControlAncestors $logDir
 New-Item -ItemType Directory -Path $logDir -Force|Out-Null
 Assert-ControlAncestors $logDir
 $log=Join-Path $logDir ("setup-"+[guid]::NewGuid()+".txt")
 Start-Transcript -LiteralPath $log -NoClobber|Out-Null
 $logging=$true
 Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerRegistration.psm1') -Force
 Assert-ConsumerRegistration
 $dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
 if(Test-Path -LiteralPath $dest){
  Add-Type -AssemblyName System.Windows.Forms
  if(!$UpdateConfirmed -and [Windows.Forms.MessageBox]::Show('Close Windows AI Control and disable scheduled monitoring before updating. Continue?','Update Windows AI Control','YesNo','Question') -ne 'Yes'){Write-Host 'Update declined; no application changes made.';exit 2}
  & (Join-Path $PSScriptRoot 'Update.ps1')
 }else{
  & (Join-Path $PSScriptRoot 'Install.ps1')
 }
 $shortcutWarning=$false
 try { & (Join-Path $PSScriptRoot 'Shortcuts.ps1') } catch {
  $shortcutWarning=$true
  Write-Host ($_ | Out-String)
  Add-Type -AssemblyName System.Windows.Forms
  [void][Windows.Forms.MessageBox]::Show("Application installed, but shortcuts could not be created: $($_.Exception.Message)",'Windows AI Control setup')
 }
 Register-ConsumerUninstall
 Write-Host 'Installation and registration completed.'
 Add-Type -AssemblyName System.Windows.Forms
 if(!$shortcutWarning){[void][Windows.Forms.MessageBox]::Show('Windows AI Control is installed. Open it from the Start menu or desktop.','Windows AI Control setup')}
 exit 0
} catch {
 Add-Type -AssemblyName System.Windows.Forms
 Write-Host ($_ | Out-String)
 [void][Windows.Forms.MessageBox]::Show("Setup failed: $($_.Exception.Message)`nLog: $log`nCheck the installed version before retrying.",'Windows AI Control setup')
 exit 1
} finally {
 if($logging){Stop-Transcript|Out-Null}
}

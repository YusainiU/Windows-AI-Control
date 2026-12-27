#Requires -Version 5.1
param([switch]$UpdateConfirmed)
$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
try {
 if([Security.Principal.WindowsPrincipal]::new($identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
  throw 'Close setup and use your normal Windows account.'
 }
} finally { $identity.Dispose() }
$logging=$false
$log=$null
$maintenanceLock=$null
try {
 Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerLifecycle.psm1') -Force
 Import-Module (Join-Path $PSScriptRoot '../modules/InstallSafety.psm1') -Force
 Assert-ControlAncestors $env:LOCALAPPDATA
 $logDir=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-SetupLogs'
 Assert-ControlNewPath $logDir
 New-Item -ItemType Directory -Path $logDir -Force|Out-Null
 Assert-ControlAncestors $logDir
 $log=Join-Path $logDir ("setup-"+[guid]::NewGuid()+".txt")
 Start-Transcript -LiteralPath $log -NoClobber|Out-Null
 $logging=$true
 Import-Module (Join-Path $PSScriptRoot '../modules/ConsumerRegistration.psm1') -Force
 $maintenanceLock=Enter-ControlMaintenance
 Assert-ConsumerRegistration
 $dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
 Repair-ControlMaintenance $dest -RegistrationPresent:(Test-Path -LiteralPath (Get-ConsumerRegistration).Key)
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
 try { if($logging){Stop-Transcript|Out-Null} }
 finally { if($maintenanceLock){Exit-ControlMaintenance $maintenanceLock} }
}

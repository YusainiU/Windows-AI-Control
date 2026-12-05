#Requires -Version 5.1
param()
$ErrorActionPreference='Stop'
try {
 $principal=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
 if($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Run setup as your normal Windows user, not as administrator.'}
 $dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
 if(Test-Path -LiteralPath $dest){
  Add-Type -AssemblyName System.Windows.Forms
  if([Windows.Forms.MessageBox]::Show('Close Windows AI Control and disable scheduled monitoring before updating. Continue?','Update Windows AI Control','YesNo','Question') -ne 'Yes'){exit 2}
  & (Join-Path $PSScriptRoot 'Update.ps1')
 }else{
  & (Join-Path $PSScriptRoot 'Install.ps1')
 }
 try { & (Join-Path $PSScriptRoot 'Shortcuts.ps1') } catch {
  Add-Type -AssemblyName System.Windows.Forms
  [void][Windows.Forms.MessageBox]::Show("Application installed, but shortcuts could not be created: $($_.Exception.Message)",'Windows AI Control setup')
 }
 exit 0
} catch {
 Add-Type -AssemblyName System.Windows.Forms
 [void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'Windows AI Control setup')
 exit 1
}

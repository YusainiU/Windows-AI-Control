#Requires -Version 5.1
param()
$ErrorActionPreference='Stop'
try {
 $principal=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
 if($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Run setup as your normal Windows user, not as administrator.'}
 $dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
 if(Test-Path -LiteralPath $dest){throw 'An installation already exists. Use the existing ZIP setup Update option for now.'}
 & (Join-Path $PSScriptRoot 'Install.ps1')
 & (Join-Path $PSScriptRoot 'Shortcuts.ps1')
 exit 0
} catch {
 Add-Type -AssemblyName System.Windows.Forms
 [void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'Windows AI Control setup')
 exit 1
}

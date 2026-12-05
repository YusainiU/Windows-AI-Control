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
 Remove-Item -LiteralPath $dest -Recurse -Force -ErrorAction Stop
 Unregister-ConsumerUninstall
}

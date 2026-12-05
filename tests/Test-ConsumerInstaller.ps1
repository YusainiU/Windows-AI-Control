#Requires -Version 5.1
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/ConsumerRegistration.psm1') -Force
$r=Get-ConsumerRegistration
$expected=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
if($r.Location -ne $expected){throw 'Unexpected installation location'}
if($r.Key -ne 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowsAIControlConsumer'){throw 'Unexpected registration key'}
if($r.Command -notlike '* -NoProfile -STA -File "*\scripts\Remove-Consumer.ps1"'){throw 'Unexpected uninstall command'}
if($r.Command -match 'ExecutionPolicy|RunAs|EncodedCommand'){throw 'Unsafe uninstall command'}
foreach($file in @('scripts/Install-Consumer.ps1','scripts/Remove-Consumer.ps1','scripts/Uninstall.ps1','scripts/Build-ConsumerInstaller.ps1','modules/ConsumerRegistration.psm1')){
 $tokens=$null;$errors=$null
 [void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $root $file),[ref]$tokens,[ref]$errors)
 if($errors.Count){throw "Parser error: $file"}
}
$u=Get-Content -LiteralPath (Join-Path $root 'scripts/Uninstall.ps1') -Raw
if($u.IndexOf('Assert-ConsumerRegistration') -lt 0 -or $u.IndexOf('Assert-ConsumerRegistration') -gt $u.IndexOf('Move-Item -LiteralPath $dest')){throw 'Missing registration guard'}
if($u.IndexOf('Unregister-ConsumerUninstall') -lt $u.IndexOf('Move-Item -LiteralPath $dest')){throw 'Registration removed prematurely'}
if($u.IndexOf('Remove-Item -LiteralPath $retired') -lt $u.IndexOf('Unregister-ConsumerUninstall')){throw 'Retired files removed prematurely'}
$installer=Get-Content -LiteralPath (Join-Path $root 'scripts/Install-Consumer.ps1') -Raw
foreach($token in @('Start-Transcript','Stop-Transcript','UpdateConfirmed','Assert-ControlAncestors','Register-ConsumerUninstall')){
 if(!$installer.Contains($token)){throw "Missing installer safeguard: $token"}
}
Write-Host 'Consumer installer command and source checks passed (no registry changes)'

Import-Module (Join-Path $root 'modules/InstallSafety.psm1') -Force
$probe=Join-Path ([IO.Path]::GetTempPath()) ('wac-path-test-'+[guid]::NewGuid())
New-Item -ItemType Directory -Path $probe | Out-Null
try {
 $child=Join-Path $probe 'new-directory'
 Assert-ControlNewPath $child
 if(Test-Path -LiteralPath $child){throw 'Path validation unexpectedly created a directory'}
 New-Item -ItemType Directory -Path $child | Out-Null
 Assert-ControlAncestors $child
 Assert-ControlNewPath $child
 $rejected=$false
 try {Assert-ControlNewPath (Join-Path $probe 'missing-parent/child')} catch {$rejected=$true}
 if(!$rejected){throw 'Missing parent was accepted'}
} finally {Remove-Item -LiteralPath $probe -Recurse -Force}
Write-Host 'New directory path checks passed'

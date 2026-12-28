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
foreach($file in @('scripts/Install-Consumer.ps1','scripts/Remove-Consumer.ps1','scripts/Install.ps1','scripts/Update.ps1','scripts/Uninstall.ps1','scripts/Build-ConsumerInstaller.ps1','modules/ConsumerRegistration.psm1','modules/ConsumerLifecycle.psm1')){
 $tokens=$null;$errors=$null
 [void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $root $file),[ref]$tokens,[ref]$errors)
 if($errors.Count){throw "Parser error: $file"}
}
$u=Get-Content -LiteralPath (Join-Path $root 'scripts/Uninstall.ps1') -Raw
$retire=$u.IndexOf('Move-ControlInstallation $dest $retired')
if($retire -lt 0 -or $u.IndexOf('Assert-ConsumerRegistration') -lt 0 -or $u.IndexOf('Assert-ConsumerRegistration') -gt $retire){throw 'Missing registration guard'}
if($u.IndexOf('Unregister-ConsumerUninstall') -lt $retire){throw 'Registration removed prematurely'}
if($u.IndexOf('Remove-ControlStage $removed') -lt $u.IndexOf('Unregister-ConsumerUninstall')){throw 'Retired files removed prematurely'}
$installer=Get-Content -LiteralPath (Join-Path $root 'scripts/Install-Consumer.ps1') -Raw
foreach($token in @('Start-Transcript','Stop-Transcript','UpdateConfirmed','Assert-ControlAncestors','Register-ConsumerUninstall')){
 if(!$installer.Contains($token)){throw "Missing installer safeguard: $token"}
}
Write-Host 'Consumer installer command and source checks passed (no registry changes)'

Import-Module (Join-Path $root 'modules/InstallSafety.psm1') -Force
Import-Module (Join-Path $root 'modules/ConsumerLifecycle.psm1') -Force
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

 function New-FixtureInstallation([string]$Path,[string]$Version){
  New-Item -ItemType Directory -Path $Path | Out-Null
  Set-Content -LiteralPath (Join-Path $Path '.windows-ai-control-install') -Value 'WindowsAIControl-v1'
  Set-Content -LiteralPath (Join-Path $Path 'VERSION') -Value $Version
 }
 function Assert-FixtureVersion([string]$Path,[string]$Version){
  if((Get-Content -LiteralPath (Join-Path $Path 'VERSION') -Raw).Trim() -cne $Version){throw "Unexpected fixture version at $Path"}
 }

 $live=Join-Path $probe 'application'
 $update="$live.update-pending"
 $removing="$live.uninstall-pending"
 $history="$live.previous-older"
 New-FixtureInstallation $history '0'
 Repair-ControlMaintenance $live
 if(Test-Path -LiteralPath $live){throw 'Setup selected a historical backup without a pending update'}
 New-FixtureInstallation $update '1'
 Repair-ControlMaintenance $live
 Assert-FixtureVersion $live '1'
 if(Test-Path -LiteralPath $update){throw 'Interrupted update left a duplicate pending directory'}

 Move-ControlInstallation $live $update
 New-FixtureInstallation $live '2'
 Repair-ControlMaintenance $live
 Assert-FixtureVersion $live '2'
 $retained=@(Get-ChildItem -LiteralPath $probe -Directory -Filter 'application.previous-*' |
  Where-Object FullName -NE $history)
 if($retained.Count -ne 1){throw 'Interrupted update did not retain the previous application'}
 Assert-FixtureVersion $retained[0].FullName '1'
 Assert-FixtureVersion $history '0'
 $collision=Join-Path $probe 'foreign-destination'
 New-Item -ItemType Directory -Path $collision | Out-Null
 $rejected=$false
 try {Move-ControlInstallation $live $collision} catch {$rejected=$true}
 if(!$rejected -or @(Get-ChildItem -LiteralPath $collision -Force).Count){throw 'Publication used an existing destination'}
 Assert-FixtureVersion $live '2'

 Move-ControlInstallation $live $removing
 Repair-ControlMaintenance $live -RegistrationPresent
 Assert-FixtureVersion $live '2'
 Move-ControlInstallation $live $removing
 Repair-ControlMaintenance $live -WarningAction SilentlyContinue
 if(Test-Path -LiteralPath $live){throw 'A completed uninstall was reversed'}
 $removed=@(Get-ChildItem -LiteralPath $probe -Directory -Filter 'application.removed-*')
 if($removed.Count -ne 1){throw 'Files from an interrupted uninstall were not preserved'}
 Assert-FixtureVersion $removed[0].FullName '2'

 New-Item -ItemType Directory -Path $update | Out-Null
 $rejected=$false
 try {Repair-ControlMaintenance $live} catch {$rejected=$true}
 if(!$rejected -or (Test-Path -LiteralPath $live)){throw 'Setup recovered a folder with no ownership marker'}

 $staged=New-ControlApplicationStage -Source $root -Destination $live
 Move-ControlInstallation $staged $live
 Assert-FixtureVersion $live ((Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw).Trim())
 if(!(Test-Path -LiteralPath (Join-Path $live 'scripts/Remove-Consumer.ps1') -PathType Leaf)){
  throw 'Published installation is missing its maintenance entry point'
 }
 foreach($switch in @(@{AllowExperimentalChanges=$true},@{CreateRestorePoint=$true})){
  $rejected=$false
  try { & (Join-Path $live 'windows-ai-control.ps1') -Action PreviewPolicy -WhatIf @switch }
  catch { $rejected=$_.Exception.Message -like '*Experimental policy and recovery changes are unavailable*' }
  if(!$rejected){throw 'Installed CLI accepted experimental flags'}
 }
 foreach($action in @('Apply','Disable','ImportProfile','RemoveApps','RemoveRecall','Restore','NewRestorePoint','DeleteRestorePoint')){
  $rejected=$false
  try { & (Join-Path $live 'windows-ai-control.ps1') -Action $action }
  catch { $rejected=$_.Exception.Message -like '*Experimental policy and recovery changes are unavailable*' }
  if(!$rejected){throw "Installed CLI did not reject $action before loading the policy engine"}
 }
} finally {Remove-Item -LiteralPath $probe -Recurse -Force}
Write-Host 'New directory path checks passed'
Write-Host 'Interrupted consumer update and uninstall checks passed'

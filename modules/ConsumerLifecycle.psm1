#Requires -Version 5.1
Import-Module (Join-Path $PSScriptRoot 'InstallSafety.psm1')

function Enter-ControlMaintenance {
 $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
 try { $name='Global\WindowsAIControl-Setup-'+$identity.User.Value }
 finally { $identity.Dispose() }
 $mutex=[Threading.Mutex]::new($false,$name)
 try {
  try { $entered=$mutex.WaitOne(0) }
  catch [Threading.AbandonedMutexException] { $entered=$true }
  if(!$entered){throw 'Windows AI Control setup or removal is already running. Close the other window and try again.'}
  return $mutex
 } catch { $mutex.Dispose();throw }
}

function Exit-ControlMaintenance {
 param([Parameter(Mandatory)][Threading.Mutex]$Lock)
 try { $Lock.ReleaseMutex() } finally { $Lock.Dispose() }
}

function Assert-ControlInstallation {
 param([Parameter(Mandatory)][string]$Destination)
 Assert-ControlAncestors $Destination
 if(!(Test-Path -LiteralPath $Destination -PathType Container)){throw 'Expected an application directory.'}
 Assert-ControlTree $Destination
 $marker=Join-Path $Destination '.windows-ai-control-install'
 if(!(Test-Path -LiteralPath $marker -PathType Leaf) -or
    ([IO.FileInfo]::new($marker).Length -gt 128) -or
    (Get-Content -LiteralPath $marker -Raw).Trim() -cne 'WindowsAIControl-v1'){
  throw "Installation ownership marker missing or invalid. Review this folder before retrying: $Destination"
 }
}

function Move-ControlInstallation {
 param([Parameter(Mandatory)][string]$Source,[Parameter(Mandatory)][string]$Destination)
 Assert-ControlInstallation $Source
 Assert-ControlNewPath $Destination
 # Directory.Move fails when the exact destination exists, including a directory.
 [IO.Directory]::Move($Source,$Destination)
}

# Called while the maintenance mutex is held. Historical backups never
# participate in recovery. Only the fixed name of an interrupted operation does.
function Repair-ControlMaintenance {
 param([Parameter(Mandatory)][string]$Destination,[switch]$RegistrationPresent)
 Assert-ControlNewPath $Destination
 $update="$Destination.update-pending"
 $uninstall="$Destination.uninstall-pending"
 $hasUpdate=Test-Path -LiteralPath $update
 $hasUninstall=Test-Path -LiteralPath $uninstall
 if(!$hasUpdate -and !$hasUninstall){return}
 $hasLive=Test-Path -LiteralPath $Destination
 if(($hasUpdate -and $hasUninstall) -or ($hasUninstall -and $hasLive)){
  throw "Setup found conflicting application folders. Review the installation and pending folders beside $Destination."
 }
 if($hasUpdate){
  if($hasLive){
   Assert-ControlInstallation $Destination
   $previous="$Destination.previous-$([guid]::NewGuid())"
   Move-ControlInstallation $update $previous
   Write-Host "Completed the interrupted update. Previous application retained at $previous"
  } else {
   Move-ControlInstallation $update $Destination
   Write-Host 'Restored the previous application after the update was interrupted.'
  }
 } elseif($RegistrationPresent){
  Move-ControlInstallation $uninstall $Destination
  Write-Host 'Restored the application so its incomplete uninstall can be retried.'
 } else {
  $removed="$Destination.removed-$([guid]::NewGuid())"
  Move-ControlInstallation $uninstall $removed
  Write-Warning "Retained the files from the interrupted uninstall at $removed."
 }
}

function Remove-ControlStage {
 param([Parameter(Mandatory)][string]$Path)
 if(!(Test-Path -LiteralPath $Path)){return}
 try {
  $full=[IO.Path]::GetFullPath($Path)
  $parent=[IO.Directory]::GetParent($full)
  $local=[IO.Path]::GetFullPath($env:LOCALAPPDATA).TrimEnd('\')
  $name=[IO.Path]::GetFileName($full)
  if(!$parent -or $parent.FullName -ne $local -or
     $name -notmatch '^Windows-AI-Control-(?:(?:App\.(?:stage|removed))|maintenance)-[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$'){
   throw 'Expected a setup-owned temporary path under Local AppData.'
  }
  Assert-ControlAncestors $full
  Assert-ControlTree $full
  Remove-Item -LiteralPath $full -Recurse -Force -ErrorAction Stop
 } catch { Write-Warning "Setup retained the temporary folder $Path. $($_.Exception.Message)" }
}

function New-ControlApplicationStage {
 param([Parameter(Mandatory)][string]$Source,[Parameter(Mandatory)][string]$Destination)
 Assert-ControlAncestors $Source
 Assert-ControlNewPath $Destination
 $stage="$Destination.stage-$([guid]::NewGuid())"
 New-Item -ItemType Directory -Path $stage -ErrorAction Stop|Out-Null
 try {
  $files=@('windows-ai-control.ps1','Windows-AI-Control-GUI.ps1','Launch-GUI.cmd','Setup-GUI.ps1','Setup.cmd',
   'VERSION','modules','config','docs','tests','README.md','LICENSE','CHANGELOG.md','scripts')
  if(Test-Path -LiteralPath (Join-Path $Source 'native-preview')){ $files+='native-preview' }
  foreach($name in $files){
   $item=Join-Path $Source $name
   Assert-ControlTree $item
   Copy-Item -LiteralPath $item -Destination $stage -Recurse -ErrorAction Stop
  }
  Assert-ControlTree $stage
  & (Join-Path $stage 'tests/Test-Catalog.ps1') | Out-Host
  Set-Content -LiteralPath (Join-Path $stage '.windows-ai-control-install') -Value 'WindowsAIControl-v1'
  return $stage
 } catch { Remove-ControlStage $stage;throw }
}

Export-ModuleMember -Function Enter-ControlMaintenance,Exit-ControlMaintenance,
 Assert-ControlInstallation,Move-ControlInstallation,Repair-ControlMaintenance,Remove-ControlStage,New-ControlApplicationStage

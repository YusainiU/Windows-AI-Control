# Simulation journal only. Caller-owned fixture directory, not a trusted recovery store.
function Invoke-ControlJournalSimulation {
 [CmdletBinding()]
 param([Parameter(Mandatory)][string]$Directory,[Parameter(Mandatory)][ValidateSet('Inspect','Prepare','RecordIntent','Verify','RequireRecovery')][string]$Action,[guid]$TransactionId)
 $ErrorActionPreference='Stop'
 Import-Module (Join-Path $PSScriptRoot 'InstallSafety.psm1') -Force
 Assert-ControlAncestors $Directory
 $root=[IO.Path]::GetFullPath($Directory)
 $lockPath=Join-Path $root 'simulation.lock'
 Assert-ControlNewPath $lockPath
 $lock=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
 try {
  $path=Join-Path $root 'simulation.json'
  Assert-ControlNewPath $path
  $record=$null
  if(Test-Path -LiteralPath $path){
   if((Get-Item -LiteralPath $path).Length -gt 16384){throw 'Oversized journal'}
   $record=Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
   $parsed=[guid]::Empty
   if($record.Schema -ne 1 -or $record.SimulationOnly -isnot [bool] -or !$record.SimulationOnly -or ![guid]::TryParse([string]$record.Id,[ref]$parsed) -or $parsed -eq [guid]::Empty -or $record.Phase -cnotin @('Prepared','IntentRecorded','Verified','RecoveryRequired')){throw 'Invalid simulation journal'}
  }
  if($Action -eq 'Inspect'){
   return [pscustomobject]@{Record=$record;Interrupted=($null -ne $record -and $record.Phase -in @('IntentRecorded','RecoveryRequired'));WriteAllowed=$false}
  }
  if($TransactionId -eq [guid]::Empty){throw 'Transaction ID required'}
  if($Action -eq 'Prepare'){
   if($null -ne $record){throw 'Existing journal must be retained'}
   $record=[pscustomobject]@{Schema=1;SimulationOnly=$true;Id=$TransactionId.ToString();Phase='Prepared'}
  }else{
   if($null -eq $record -or $record.Id -ne $TransactionId.ToString()){throw 'Transaction identity mismatch'}
   $next=switch($Action){
    'RecordIntent'{if($record.Phase -ne 'Prepared'){throw 'Invalid transition'};'IntentRecorded'}
    'Verify'{if($record.Phase -ne 'IntentRecorded'){throw 'Invalid transition'};'Verified'}
    'RequireRecovery'{if($record.Phase -ne 'IntentRecorded'){throw 'Invalid transition'};'RecoveryRequired'}
   }
   $record.Phase=$next
  }
  $temp=Join-Path $root ('simulation-'+[guid]::NewGuid()+'.tmp')
  $bytes=[Text.Encoding]::UTF8.GetBytes(($record|ConvertTo-Json -Compress))
  $stream=[IO.File]::Open($temp,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
  try{$stream.Write($bytes,0,$bytes.Length);$stream.Flush($true)}finally{$stream.Dispose()}
  if(Test-Path -LiteralPath $path){
   $backup=Join-Path $root ('simulation-previous-'+[guid]::NewGuid()+'.json')
   Assert-ControlNewPath $backup
   [IO.File]::Replace($temp,$path,$backup)
  }else{[IO.File]::Move($temp,$path)}
  return [pscustomobject]@{Record=$record;Interrupted=($record.Phase -in @('IntentRecorded','RecoveryRequired'));WriteAllowed=$false}
 }finally{$lock.Dispose()}
}
Export-ModuleMember -Function Invoke-ControlJournalSimulation

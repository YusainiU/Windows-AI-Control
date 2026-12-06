#Requires -Version 5.1
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/ControlJournalSimulation.psm1') -Force
$dir=Join-Path ([IO.Path]::GetTempPath()) ('control-journal-'+[guid]::NewGuid())
New-Item -ItemType Directory -Path $dir|Out-Null
try{
 $id=[guid]::NewGuid()
 $r=Invoke-ControlJournalSimulation $dir Prepare $id
 if($r.Record.Phase -ne 'Prepared' -or $r.WriteAllowed){throw 'Prepare failed'}
 $r=Invoke-ControlJournalSimulation $dir RecordIntent $id
 if(!$r.Interrupted){throw 'Intent detection failed'}
 $previous=@(Get-ChildItem -LiteralPath $dir -Filter 'simulation-previous-*.json' -File)
 if($previous.Count -ne 1){throw 'Previous journal not retained'}
 $prior=Get-Content -LiteralPath $previous[0].FullName -Raw | ConvertFrom-Json
 if($prior.Phase -ne 'Prepared' -or $prior.Id -ne $id.ToString()){throw 'Previous journal mismatch'}
 $r=Invoke-ControlJournalSimulation $dir Inspect
 if(!$r.Interrupted -or $r.Record.Id -ne $id.ToString()){throw 'Persistent inspection failed'}
 $rejected=$false
 try{Invoke-ControlJournalSimulation $dir Verify ([guid]::NewGuid())|Out-Null}catch{$rejected=$true}
 if(!$rejected){throw 'Foreign identity accepted'}
 $lock=[IO.File]::Open((Join-Path $dir 'simulation.lock'),'Open','ReadWrite','None')
 try{
  $rejected=$false
  try{Invoke-ControlJournalSimulation $dir Inspect|Out-Null}catch{$rejected=$true}
  if(!$rejected){throw 'Concurrent access accepted'}
 }finally{$lock.Dispose()}
 $r=Invoke-ControlJournalSimulation $dir RequireRecovery $id
 if(!$r.Interrupted -or $r.Record.Phase -ne 'RecoveryRequired'){throw 'Recovery marker failed'}
 $rejected=$false
 try{Invoke-ControlJournalSimulation $dir Prepare ([guid]::NewGuid())|Out-Null}catch{$rejected=$true}
 if(!$rejected){throw 'Existing journal overwritten'}
}finally{Remove-Item -LiteralPath $dir -Recurse -Force}
Write-Host 'Persistent simulation journal checks passed'

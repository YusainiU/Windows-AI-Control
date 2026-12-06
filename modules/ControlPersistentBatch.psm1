# Simulation only: caller-owned fixture storage, not a privileged journal.
function Get-BatchDigest($Text){
 $sha=[Security.Cryptography.SHA256]::Create()
 try{[Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text)))}finally{$sha.Dispose()}
}
function Assert-BatchFields($Object,[string[]]$Names){
 if($Object -isnot [pscustomobject] -or @($Object.PSObject.Properties).Count -ne $Names.Count){throw 'Invalid object schema'}
 foreach($n in $Object.PSObject.Properties.Name){if($n -cnotin $Names){throw 'Unexpected field'}}
}
function Assert-BatchRecord($Record){
 Assert-BatchFields $Record @('Schema','Id','SimulationOnly','Rows')
 $id=[guid]::Empty
 if($Record.Schema -ne 1 -or $Record.SimulationOnly -isnot [bool] -or !$Record.SimulationOnly -or ![guid]::TryParse([string]$Record.Id,[ref]$id) -or $id -eq [guid]::Empty){throw 'Invalid journal identity'}
 if($Record.Rows -isnot [array] -or $Record.Rows.Count -lt 1 -or $Record.Rows.Count -gt 4){throw 'Invalid rows'}
 $seen=@{};$pending=$false
 foreach($row in $Record.Rows){
  Assert-BatchFields $row @('PolicyId','Before','Phase')
  Assert-BatchFields $row.Before @('Exists','Kind','Value')
  $null=New-ControlSimulatedTransaction $row.PolicyId $row.Before
  if($seen.ContainsKey($row.PolicyId)){throw 'Duplicate policy'}
  $seen[$row.PolicyId]=$true
  if($row.Phase -cnotin @('Prepared','IntentRecorded','Verified','NoChange')){throw 'Invalid phase'}
  if($pending -and $row.Phase -ne 'Prepared'){throw 'Invalid operation order'}
  if($row.Phase -in @('Prepared','IntentRecorded')){$pending=$true}
  if($row.Phase -eq 'NoChange' -and (!$row.Before.Exists -or $row.Before.Value -ne 1)){throw 'Invalid no-change state'}
 }
}
function Invoke-ControlPersistentBatch {
 [CmdletBinding()]
 param([Parameter(Mandatory)][string]$Directory,[Parameter(Mandatory)][ValidateSet('Prepare','Begin','Verify','Inspect','Recover')][string]$Action,[guid]$TransactionId,[System.Collections.IDictionary]$States,[string]$PolicyId,$Observed)
 $ErrorActionPreference='Stop'
 Import-Module (Join-Path $PSScriptRoot 'InstallSafety.psm1') -Force
 Import-Module (Join-Path $PSScriptRoot 'ControlTransactionSimulation.psm1') -Force
 Assert-ControlAncestors $Directory
 $root=[IO.Path]::GetFullPath($Directory)
 $path=Join-Path $root 'batch.json';$lockPath=Join-Path $root 'batch.lock'
 Assert-ControlNewPath $lockPath
 $lock=[IO.File]::Open($lockPath,'OpenOrCreate','ReadWrite','None')
 try{
  Assert-ControlNewPath $path
  $record=$null
  if(Test-Path -LiteralPath $path){
   if((Get-Item -LiteralPath $path).Length -gt 65536){throw 'Oversized journal'}
   $envelope=Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
   Assert-BatchFields $envelope @('Payload','Digest')
   if($envelope.Payload -isnot [string] -or $envelope.Digest -cne (Get-BatchDigest $envelope.Payload)){throw 'Journal integrity failure'}
   $record=ConvertFrom-Json $envelope.Payload
   Assert-BatchRecord $record
  }
  if($TransactionId -eq [guid]::Empty){throw 'Transaction identity required'}
  if($Action -eq 'Prepare'){
   if($record){throw 'Existing journal retained'}
   $record=[pscustomobject]@{Schema=1;Id=$TransactionId.ToString();SimulationOnly=$true;Rows=@(foreach($id in $States.Keys){$t=New-ControlSimulatedTransaction $id $States[$id];[pscustomobject]@{PolicyId=$id;Before=$t.Before;Phase='Prepared'}})}
  }else{
   if(!$record -or $record.Id -cne $TransactionId.ToString()){throw 'Journal identity mismatch'}
   if($Action -eq 'Inspect'){return $record}
   if($Action -eq 'Recover'){
    $plans=@(for($i=$record.Rows.Count-1;$i -ge 0;$i--){
     $row=$record.Rows[$i]
     if($row.Phase -notin @('IntentRecorded','Verified')){continue}
     if(!$States -or !$States.Contains($row.PolicyId)){throw 'Missing recovery observation'}
     $t=New-ControlSimulatedTransaction $row.PolicyId $row.Before
     $t.Phase=$row.Phase
     $step=Step-ControlSimulatedTransaction $t Recover $States[$row.PolicyId]
     [pscustomobject]@{PolicyId=$row.PolicyId;Phase=$step.Phase;ProposedState=$step.ProposedState}
    })
    return [pscustomobject]@{SimulationOnly=$true;WriteAllowed=$false;Plans=$plans}
   }
   $row=@($record.Rows|Where-Object PolicyId -ceq $PolicyId)
   if($row.Count -ne 1){throw 'Unknown policy'}
   $row=$row[0]
   $t=New-ControlSimulatedTransaction $row.PolicyId $row.Before
   $t.Phase=$row.Phase
   $step=Step-ControlSimulatedTransaction $t $Action $Observed
   if($step.Phase -notin @('IntentRecorded','Verified','NoChange')){throw 'Observation mismatch; journal retained for recovery'}
   $row.Phase=$step.Phase
  }
  Assert-BatchRecord $record
  $payload=$record|ConvertTo-Json -Depth 8 -Compress
  $bytes=[Text.Encoding]::UTF8.GetBytes(([pscustomobject]@{Payload=$payload;Digest=(Get-BatchDigest $payload)}|ConvertTo-Json -Compress))
  $temp=Join-Path $root ('batch-'+[guid]::NewGuid()+'.tmp')
  $stream=[IO.File]::Open($temp,'CreateNew','Write','None')
  try{$stream.Write($bytes,0,$bytes.Length);$stream.Flush($true)}finally{$stream.Dispose()}
  if(Test-Path -LiteralPath $path){
   $backup=Join-Path $root ('batch-previous-'+[guid]::NewGuid()+'.json')
   Assert-ControlNewPath $backup
   [IO.File]::Replace($temp,$path,$backup)
  }else{[IO.File]::Move($temp,$path)}
  [pscustomobject]@{Record=$record;SimulationOnly=$true;WriteAllowed=$false}
 }finally{$lock.Dispose()}
}
Export-ModuleMember -Function Invoke-ControlPersistentBatch

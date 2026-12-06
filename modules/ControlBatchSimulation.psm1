# Fixture-only batch coordinator. No registry access or privileged execution.
function Invoke-ControlBatchSimulation {
 [CmdletBinding()]
 param([Parameter(Mandatory)][System.Collections.IDictionary]$States,[string]$FailAt,[System.Collections.IDictionary]$RecoveryOverrides=@{})
 $ErrorActionPreference='Stop'
 Import-Module (Join-Path $PSScriptRoot 'ControlTransactionSimulation.psm1') -Force
 if($States.Count -lt 1 -or $States.Count -gt 4){throw 'Invalid batch size'}
 $transactions=@(foreach($id in $States.Keys){New-ControlSimulatedTransaction -PolicyId $id -Before $States[$id]})
 if($FailAt -and $FailAt -cnotin $transactions.PolicyId){throw 'Unknown failure target'}
 foreach($id in $RecoveryOverrides.Keys){if($id -cnotin $transactions.PolicyId){throw 'Unknown recovery target'}}
 $current=@{}
 foreach($t in $transactions){$current[$t.PolicyId]=$t.Before}
 $events=New-Object 'System.Collections.Generic.List[object]'
 $attempted=New-Object 'System.Collections.Generic.List[object]'
 $failed=$false
 foreach($t in $transactions){
  $id=$t.PolicyId
  $step=Step-ControlSimulatedTransaction $t Begin $current[$id]
  $events.Add([pscustomobject]@{PolicyId=$id;Phase=$step.Phase})
  if($step.Phase -eq 'NoChange'){continue}
  if($step.Phase -ne 'IntentRecorded'){$failed=$true;break}
  $attempted.Add($t)
  if($id -ceq $FailAt){
   $step=Step-ControlSimulatedTransaction $t Verify $current[$id]
   $events.Add([pscustomobject]@{PolicyId=$id;Phase=$step.Phase})
   $failed=$true;break
  }
  $current[$id]=$step.ProposedState
  $step=Step-ControlSimulatedTransaction $t Verify $current[$id]
  $events.Add([pscustomobject]@{PolicyId=$id;Phase=$step.Phase})
  if($step.Phase -ne 'Verified'){$failed=$true;break}
 }
 $conflict=$false
 if($failed){
  foreach($id in $RecoveryOverrides.Keys){$current[$id]=$RecoveryOverrides[$id]}
  for($i=$attempted.Count-1;$i -ge 0;$i--){
   $t=$attempted[$i];$id=$t.PolicyId
   $step=Step-ControlSimulatedTransaction $t Recover $current[$id]
   $events.Add([pscustomobject]@{PolicyId=$id;Phase=$step.Phase})
   if($step.Phase -eq 'RollbackProposed'){
    $current[$id]=$step.ProposedState
    $step=Step-ControlSimulatedTransaction $t Recover $current[$id]
    $events.Add([pscustomobject]@{PolicyId=$id;Phase=$step.Phase})
   }
   if($step.Phase -ne 'OriginalObserved'){$conflict=$true}
  }
 }
 $status=if(!$failed){'SimulatedVerified'}elseif($conflict){'RecoveryConflict'}else{'SimulatedRecovered'}
 [pscustomobject]@{Schema=1;Id=[guid]::NewGuid().ToString();Status=$status;SimulationOnly=$true;WriteAllowed=$false;Events=$events.ToArray();States=$current}
}
Export-ModuleMember -Function Invoke-ControlBatchSimulation

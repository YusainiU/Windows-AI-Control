# Pure transaction simulation. No registry, filesystem, elevation or recovery side effects.
function New-ControlSimulatedTransaction {
 param([Parameter(Mandatory)][string]$PolicyId,[Parameter(Mandatory)]$Before)
 if($PolicyId -cnotin @('NotepadAI','PaintCreator','PaintCocreator','PaintGenerativeFill')){throw 'Unsupported policy'}
 Assert-ControlSimulatedState $Before
 [pscustomobject]@{Id=[guid]::NewGuid().ToString();PolicyId=$PolicyId;Phase='Prepared';Before=(Copy-ControlSimulatedState $Before);Expected=[pscustomobject]@{Exists=$true;Kind='DWord';Value=1};Journal=@('Prepared');SimulationOnly=$true}
}
function Assert-ControlSimulatedState {
 param($State)
 if($null -eq $State -or $State.Exists -isnot [bool]){throw 'Invalid state'}
 if(!$State.Exists){if($null -ne $State.Kind -or $null -ne $State.Value){throw 'Invalid absent state'};return}
 if($State.Kind -cne 'DWord' -or ($State.Value -isnot [int] -and $State.Value -isnot [long]) -or $State.Value -lt -2147483648 -or $State.Value -gt 2147483647){throw 'Unsupported simulated registry state'}
}
function Copy-ControlSimulatedState {
 param($State)
 [pscustomobject]@{Exists=$State.Exists;Kind=$State.Kind;Value=$State.Value}
}
function Test-ControlSimulatedStateEqual {
 param($Left,$Right)
 Assert-ControlSimulatedState $Left
 Assert-ControlSimulatedState $Right
 return ($Left.Exists -eq $Right.Exists -and $Left.Kind -ceq $Right.Kind -and $Left.Value -eq $Right.Value)
}
function Step-ControlSimulatedTransaction {
 param([Parameter(Mandatory)]$Transaction,[Parameter(Mandatory)][ValidateSet('Begin','Verify','Recover')][string]$Action,[Parameter(Mandatory)]$Observed)
 Assert-ControlSimulatedState $Observed
 if($Transaction.SimulationOnly -ne $true){throw 'Simulation only'}
 $phase=$Transaction.Phase
 $proposed=$null
 switch($Action){
 'Begin' {
  if($phase -ne 'Prepared'){throw 'Invalid transition'}
  if(!(Test-ControlSimulatedStateEqual $Observed $Transaction.Before)){$phase='Conflict'}
  elseif(Test-ControlSimulatedStateEqual $Observed $Transaction.Expected){$phase='NoChange'}
  else{$phase='IntentRecorded';$proposed=Copy-ControlSimulatedState $Transaction.Expected}
 }
 'Verify' {
  if($phase -ne 'IntentRecorded'){throw 'Invalid transition'}
  if(Test-ControlSimulatedStateEqual $Observed $Transaction.Expected){$phase='Verified'}
  else{$phase='RecoveryRequired'}
 }
 'Recover' {
  if($phase -notin @('IntentRecorded','RecoveryRequired','Verified','RollbackProposed')){throw 'Invalid transition'}
  if(Test-ControlSimulatedStateEqual $Observed $Transaction.Before){$phase='OriginalObserved'}
  elseif(Test-ControlSimulatedStateEqual $Observed $Transaction.Expected){$phase='RollbackProposed';$proposed=Copy-ControlSimulatedState $Transaction.Before}
  else{$phase='Conflict'}
 }
 }
 $Transaction.Phase=$phase
 $Transaction.Journal+=@($phase)
 [pscustomobject]@{Phase=$phase;ProposedState=$proposed;SimulationOnly=$true;WriteAllowed=$false}
}
Export-ModuleMember -Function New-ControlSimulatedTransaction,Step-ControlSimulatedTransaction

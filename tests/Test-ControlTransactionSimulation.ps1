#Requires -Version 5.1
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/ControlTransactionSimulation.psm1') -Force
$a=[pscustomobject]@{Exists=$false;Kind=$null;Value=$null}
$b=[pscustomobject]@{Exists=$true;Kind='DWord';Value=1}
$c=[pscustomobject]@{Exists=$true;Kind='DWord';Value=2}
$t=New-ControlSimulatedTransaction NotepadAI $a
$x=Step-ControlSimulatedTransaction $t Begin $a
if($x.Phase -ne 'IntentRecorded' -or $x.WriteAllowed -or $x.ProposedState.Value -ne 1){throw 'Invalid intent'}
$x=Step-ControlSimulatedTransaction $t Verify $b
if($x.Phase -ne 'Verified'){throw 'Verification failed'}
$x=Step-ControlSimulatedTransaction $t Recover $b
if($x.Phase -ne 'RollbackProposed' -or $x.ProposedState.Exists){throw 'Absent value recovery failed'}
$x=Step-ControlSimulatedTransaction $t Recover $a
if($x.Phase -ne 'OriginalObserved'){throw 'Recovery observation failed'}
$t=New-ControlSimulatedTransaction PaintCreator $a
$x=Step-ControlSimulatedTransaction $t Begin $c
if($x.Phase -ne 'Conflict' -or $null -ne $x.ProposedState){throw 'Conflict not blocked'}
$t=New-ControlSimulatedTransaction PaintCreator $a
$x=Step-ControlSimulatedTransaction $t Begin $a
$x=Step-ControlSimulatedTransaction $t Recover $c
if($x.Phase -ne 'Conflict'){throw 'Interrupted conflict not blocked'}
$t=New-ControlSimulatedTransaction NotepadAI $b
$x=Step-ControlSimulatedTransaction $t Begin $b
if($x.Phase -ne 'NoChange'){throw 'No-op not detected'}
$t=New-ControlSimulatedTransaction NotepadAI $c
$x=Step-ControlSimulatedTransaction $t Begin $c
$x=Step-ControlSimulatedTransaction $t Verify $c
if($x.Phase -ne 'RecoveryRequired'){throw 'Failed verification not detected'}
$x=Step-ControlSimulatedTransaction $t Recover $b
if($x.ProposedState.Value -ne 2){throw 'Original DWORD not preserved'}
Write-Host 'Transaction simulation and recovery checks passed'

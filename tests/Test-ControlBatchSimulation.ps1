#Requires -Version 5.1
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/ControlBatchSimulation.psm1') -Force
$a=[pscustomobject]@{Exists=$false;Kind=$null;Value=$null}
$b=[pscustomobject]@{Exists=$true;Kind='DWord';Value=2}
$c=[pscustomobject]@{Exists=$true;Kind='DWord';Value=3}
$states=[ordered]@{NotepadAI=$a;PaintCreator=$b;PaintCocreator=$a}
$r=Invoke-ControlBatchSimulation $states
if($r.Status -ne 'SimulatedVerified' -or $r.WriteAllowed -or $r.States.NotepadAI.Value -ne 1){throw 'Batch verification failed'}
$r=Invoke-ControlBatchSimulation $states -FailAt PaintCocreator
if($r.Status -ne 'SimulatedRecovered' -or $r.States.NotepadAI.Exists -or $r.States.PaintCreator.Value -ne 2){throw 'Batch recovery failed'}
$recovered=@($r.Events|Where-Object Phase -eq 'OriginalObserved')
if(($recovered.PolicyId -join ',') -ne 'PaintCocreator,PaintCreator,NotepadAI'){throw 'Reverse recovery order failed'}
$r=Invoke-ControlBatchSimulation $states -FailAt PaintCocreator -RecoveryOverrides @{PaintCreator=$c}
if($r.Status -ne 'RecoveryConflict' -or $r.States.PaintCreator.Value -ne 3 -or $r.States.NotepadAI.Exists){throw 'Conflict preservation failed'}
if($states.NotepadAI.Exists -or $states.PaintCreator.Value -ne 2){throw 'Input fixture mutated'}
Write-Host 'Multi-policy transaction simulation checks passed'

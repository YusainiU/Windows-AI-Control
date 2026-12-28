#Requires -Version 5.1
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/ControlApplicationReadiness.psm1') -Force
$r=Get-ControlApplicationReadiness '{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI","PaintCreator"]}'
if($r.Status -ne 'Blocked' -or $r.WriteAllowed -or $r.Policies.Count -ne 2){throw 'Readiness must remain blocked'}
if($r.RestorePointStatus -notin @('Unavailable','ExistingPointsRequireVerification','NoRestorePoints')){
 throw 'Readiness must distinguish observation from verification of a restore point'
}
foreach($row in $r.Policies){
 if($row.WriteAllowed -or !$row.Blockers.Count -or $row.RegistryStatus -notin @('Unknown','Absent','WrongType','Matches','Differs')){throw 'Invalid readiness result'}
}
Write-Host 'Read-only application readiness checks passed'

Import-Module (Join-Path $PSScriptRoot '../modules/NativeOperationResults.psm1') -Force
$result='{"Schema":1,"Action":"Rollback","Status":"Conflict","Rows":[{"PolicyId":"PaintCreator","Status":"Conflict"}]}' | ConvertFrom-Json
$view=ConvertTo-ControlNativeResult $result
if($view.Rows[0].Outcome -ne 'Conflicting value preserved' -or $view.Rows[0].Category -ne 'Review'){
 throw 'Rollback conflict was not surfaced'
}
$result.Status='RolledBack'
$rejected=$false
try { $null=ConvertTo-ControlNativeResult $result } catch { $rejected=$true }
if(!$rejected){throw 'GUI result accepted an unfinished rollback as successful'}
$result='{"Schema":1,"Action":"RecoveryStatus","Status":"RollbackAvailable","TransactionId":"8d46b66a-7fb9-4a2c-8acb-947391eec8fa","Rows":[{"PolicyId":"PaintCreator","Status":"Applied"}]}' | ConvertFrom-Json
$view=ConvertTo-ControlNativeResult $result
if($view.TransactionId -cne $result.TransactionId -or $view.Title -ne 'Policy recovery status'){
 throw 'The current transaction was not surfaced for recovery'
}
$result.TransactionId=$null
$rejected=$false
try { $null=ConvertTo-ControlNativeResult $result } catch { $rejected=$true }
if(!$rejected){throw 'Recovery status without a transaction ID was accepted'}
Write-Host 'Native operation result presentation checks passed'

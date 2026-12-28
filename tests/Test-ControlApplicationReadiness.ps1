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

$applyRequest=New-ControlNativeRequest -Action Apply -PolicyId NotepadAI,PaintCreator
$result='{"Schema":1,"Action":"Apply","Status":"Applied","TransactionId":"8d46b66a-7fb9-4a2c-8acb-947391eec8fa","Rows":[{"PolicyId":"NotepadAI","Status":"Applied"},{"PolicyId":"PaintCreator","Status":"NoChange"}]}' | ConvertFrom-Json
$null=ConvertTo-ControlNativeResult -Result $result -Request $applyRequest
$result.Rows[1].PolicyId='PaintCocreator'
$rejected=$false
try { $null=ConvertTo-ControlNativeResult -Result $result -Request $applyRequest } catch { $rejected=$true }
if(!$rejected){throw 'An Apply response for different policies was accepted'}

$rollbackRequest=New-ControlNativeRequest -Action Rollback -TransactionId 'c07a7b62-827a-48dd-8d97-ae1825e27e8f'
$result='{"Schema":1,"Action":"Rollback","Status":"RolledBack","TransactionId":"8d46b66a-7fb9-4a2c-8acb-947391eec8fa","Rows":[{"PolicyId":"PaintCreator","Status":"Restored"}]}' | ConvertFrom-Json
$rejected=$false
try { $null=ConvertTo-ControlNativeResult -Result $result -Request $rollbackRequest } catch { $rejected=$true }
if(!$rejected){throw 'A Rollback response for a different transaction was accepted'}

$gui=Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Windows-AI-Control-GUI.ps1') -Raw
if($gui -match 'Invoke-ProfileAction Apply|Invoke-DesktopEngine -Action (?:Apply|NewRestorePoint|DeleteRestorePoint)|-ConfirmRollbackReuse' -or
   $gui -notmatch [regex]::Escape("' -WhatIf -Backup '")){
 throw 'The desktop exposes a legacy mutation path or lost backup preview.'
}
Write-Host 'Native operation result presentation checks passed'

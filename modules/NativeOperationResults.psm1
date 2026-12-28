function ConvertTo-ControlNativeResult {
 param([Parameter(Mandatory)][psobject]$Result)
 if($Result.Schema -ne 1 -or @($Result.Rows).Count -gt 4){throw 'Invalid native operation result.'}

 $preview=$Result.Status -ceq 'PreviewOnly'
 $transactionId=$null
 if($preview){
  if($Result.WriteAllowed -isnot [bool] -or $Result.WriteAllowed){throw 'Invalid preview result.'}
  $title='Native transaction preview'
  $summary='No Windows settings changed.'
  $allowed=@('NoChange','WouldSet','WouldCreate','Blocked')
 }else{
  if($Result.Action -cnotin @('Apply','Rollback','RecoveryStatus')){throw 'Unknown native operation.'}
  if($null -ne $Result.TransactionId){
   $parsed=[guid]::Empty
   if($Result.TransactionId -isnot [string] -or ![guid]::TryParseExact($Result.TransactionId,'D',[ref]$parsed) -or $parsed -eq [guid]::Empty){
    throw 'Invalid native transaction ID.'
   }
   $transactionId=$parsed.ToString('D')
  }
  if(($Result.Status -ceq 'Applied' -and $Result.Action -cne 'Apply') -or
     ($Result.Status -ceq 'RolledBack' -and $Result.Action -cne 'Rollback') -or
     ($Result.Status -ceq 'RollbackAvailable' -and $Result.Action -cne 'RecoveryStatus')){throw 'Inconsistent native operation result.'}
  if($Result.Action -ceq 'RecoveryStatus' -and $Result.Status -cin @('RollbackAvailable','Conflict','RecoveryRequired') -and !$transactionId){
   throw 'The recovery status is missing its transaction ID.'
  }
  $title=switch -CaseSensitive ($Result.Action){
   'Apply' {'Apply policy changes'}
   'Rollback' {'Roll back policy changes'}
   'RecoveryStatus' {'Policy recovery status'}
  }
  $summary=switch -CaseSensitive ($Result.Status){
   'Applied' {'The helper verified the registry values after applying the changes.'}
   'RolledBack' {'The helper verified the restored registry values.'}
   'RollbackAvailable' {'The current protected transaction has policy changes available for rollback.'}
   'NoChange' {'There were no registry changes to make.'}
   'Cancelled' {'The operation was cancelled.'}
   'Blocked' {'A security or recovery prerequisite blocked the operation.'}
   'Conflict' {'A registry value changed independently. Review the policy results before retrying.'}
   'RecoveryRequired' {'The transaction may be incomplete. Review its recovery status before starting another operation.'}
   default {throw 'Unknown native operation status.'}
  }
  $allowed=@('Applied','Restored','NoChange','NotAttempted','Conflict','RecoveryRequired')
 }
 $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
 $rows=@(foreach($row in $Result.Rows){
  if($row.PolicyId -cnotin @('NotepadAI','PaintCreator','PaintCocreator','PaintGenerativeFill') -or
     !$seen.Add($row.PolicyId) -or $row.Status -cnotin $allowed){throw 'Invalid policy result.'}
  $label=switch -CaseSensitive ($row.Status){
   'NoChange' {'Already matches'}
   'WouldSet' {'Would change the value'}
   'WouldCreate' {'Would create the value'}
   'Blocked' {'Current value unavailable or unsupported'}
   'Applied' {'Applied and verified'}
   'Restored' {'Original value verified'}
   'NotAttempted' {'Not attempted'}
   'Conflict' {'Conflicting value preserved'}
   'RecoveryRequired' {'Recovery required'}
  }
  $category=switch -CaseSensitive ($row.Status){
   {$_ -cin @('NoChange','Applied','Restored')} {'Match'}
   {$_ -cin @('WouldSet','WouldCreate')} {'Different'}
   default {'Review'}
  }
  $current=if($preview){
   if($null -ne $row.Before){[string]$row.Before}elseif($row.Status -ceq 'WouldCreate'){'Absent'}else{'Unknown'}
  }else{''}
  [pscustomobject]@{PolicyId=$row.PolicyId;Status=$row.Status;Outcome=$label;Category=$category;Current=$current;Target=$row.Desired}
 })
 if(($Result.Status -ceq 'Applied' -and (!$rows.Count -or @($rows|Where-Object Status -cnotin @('Applied','NoChange')).Count)) -or
    ($Result.Status -ceq 'RolledBack' -and (!$rows.Count -or @($rows|Where-Object Status -cnotin @('Restored','NoChange','NotAttempted')).Count))){
  throw 'A success result contains an unfinished policy.'
 }
 [pscustomobject]@{Title=$title;Summary=$summary;Rows=$rows;TransactionId=$transactionId}
}

Export-ModuleMember -Function ConvertTo-ControlNativeResult

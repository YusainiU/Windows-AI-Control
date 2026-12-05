function Get-CompatibilityIdentity {
 [pscustomobject]@{Computer=$env:COMPUTERNAME;UserSid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value}
}
function Get-ObservationKey($row){
 if($row.Area -isnot [string] -or $row.Name -isnot [string] -or $row.State -isnot [string] -or $row.Detail -isnot [string]){throw 'Invalid observation'}
 # Office and account policy observations repeat names; use stable location prefix.
 $location=if($row.Area -eq 'Office'){($row.Detail -split '; value:',2)[0]}elseif($row.Name -eq 'Microsoft account policy'){($row.Detail -split ' = ',2)[0] -replace '\\NoConnectedUser$',''}else{''}
 "$($row.Area)|$($row.Name)|$location"
}
function New-CompatibilityBaseline {
 param([Parameter(Mandatory)]$Rows)
 $identity=Get-CompatibilityIdentity
 [pscustomobject]@{Schema=1;Computer=$identity.Computer;UserSid=$identity.UserSid;CapturedUtc=[DateTime]::UtcNow.ToString('o');Observations=@($Rows)}
}
function Compare-CompatibilityBaseline {
 param([Parameter(Mandatory)]$Baseline,[Parameter(Mandatory)]$Rows)
 $identity=Get-CompatibilityIdentity
 if($Baseline.Schema -ne 1 -or $Baseline.Computer -ne $identity.Computer -or $Baseline.UserSid -ne $identity.UserSid){throw 'Baseline schema, computer or user does not match'}
 $old=@{};$new=@{}
 foreach($row in $Baseline.Observations){$k=Get-ObservationKey $row;if($old.ContainsKey($k)){throw 'Duplicate baseline observation'};$old[$k]=$row}
 foreach($row in $Rows){$k=Get-ObservationKey $row;if($new.ContainsKey($k)){throw 'Duplicate current observation'};$new[$k]=$row}
 foreach($k in @(@($old.Keys)+@($new.Keys)|Sort-Object -Unique)){
 $a=$old[$k];$b=$new[$k]
 $change=if(!$a){'Added'}elseif(!$b){'Missing'}elseif($a.State -cne $b.State -or $a.Detail -cne $b.Detail){'Changed'}else{'Unchanged'}
 $row=if($b){$b}else{$a}
 [pscustomobject]@{Area=$row.Area;Name=$row.Name;State=$change;Detail=("Before: {0} {1}; After: {2} {3}" -f $a.State,$a.Detail,$b.State,$b.Detail)}
 }
}
Export-ModuleMember -Function New-CompatibilityBaseline,Compare-CompatibilityBaseline

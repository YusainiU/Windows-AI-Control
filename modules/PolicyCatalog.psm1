function Get-ControlPolicy {
 param([Parameter(Mandatory)][string]$Path)
 $decoded=Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
 $items=@($decoded | ForEach-Object { $_ })
 if(!$items.Count){throw 'Empty policy catalogue'}
 $duplicates=@($items|Group-Object Id|Where-Object Count -gt 1)
 if($duplicates.Count){throw ('Duplicate policy IDs: '+($duplicates.Name -join ', '))}
 foreach($p in $items){
 if(($p.Path -notin @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint','HKLM:\SOFTWARE\Policies\WindowsNotepad','HKLM:\SOFTWARE\Policies\Microsoft\InputPersonalization') -and $p.Path -notmatch '^HK(LM|CU):\\SOFTWARE\\Policies\\Microsoft\\(Windows\\|Edge$)') -or $p.Value -notin @(0,1,2) -or !$p.Name){throw "Invalid policy $($p.Id)"}
 }
 $items
}
function Select-ControlPolicy {
 param($Policies,[string]$Profile,[string[]]$Feature)
 if($Feature){
 if(@($Feature|Where-Object {$_ -notin $Policies.Id}).Count){throw 'Unknown feature ID'}
 $selected=@($Policies|Where-Object Id -in $Feature)
 }else{
 if($Profile -eq 'Custom'){throw 'Custom requires -Feature'}
 $groups=switch($Profile){'Recommended'{ 'Recommended' };'Maximum'{'Recommended';'Maximum'};'Privacy'{'Recommended';'Privacy'};default{throw 'Invalid profile'}}
 $selected=@($Policies|Where-Object Profile -in $groups)
 }
 foreach($p in $selected){if($p.Review){Write-Warning "Manual review only: $($p.Id)";continue};$p}
}
Export-ModuleMember -Function Get-ControlPolicy,Select-ControlPolicy

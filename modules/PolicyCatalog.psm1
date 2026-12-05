function Test-ControlApprovedTarget {
 param($Policy)
 $allowed=@(
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|DisableAIDataAnalysis|1'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|AllowRecallEnablement|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|DisableClickToDo|1'
 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot|TurnOffWindowsCopilot|1'
 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\Explorer|DisableSearchBoxSuggestions|1'
 'HKLM:\SOFTWARE\Policies\Microsoft\Edge|HubsSidebarEnabled|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Edge|ComposeInlineEnabled|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Edge|EdgeHistoryAISearchEnabled|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Edge|BuiltInAIAPIsEnabled|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo|DisabledByGroupPolicy|1'
 'HKCU:\SOFTWARE\Policies\Microsoft\Windows\CloudContent|DisableTailoredExperiencesWithDiagnosticData|1'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection|AllowTelemetry|1'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\CloudContent|DisableWindowsConsumerFeatures|1'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search|AllowCloudSearch|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|PublishUserActivities|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|UploadUserActivities|0'
 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint|DisableImageCreator|1'
 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint|DisableCocreator|1'
 'HKLM:\SOFTWARE\Policies\WindowsNotepad|DisableAIFeatures|1'
 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint|DisableGenerativeFill|1'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|DisableSettingsAgent|1'
 'HKLM:\SOFTWARE\Policies\Microsoft\Edge|EdgeCopilotEnabled|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy|LetAppsActivateWithVoice|2'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy|LetAppsActivateWithVoiceAboveLock|2'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|EnableActivityFeed|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\InputPersonalization|AllowInputPersonalization|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|AllowCrossDeviceClipboard|0'
 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy|LetAppsAccessAccountInfo|2'
 )
 return ("$($Policy.Path)|$($Policy.Name)|$($Policy.Value)" -in $allowed)
}
function Get-ControlPolicy {
 param([Parameter(Mandatory)][string]$Path)
 $decoded=Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
 $items=@($decoded | ForEach-Object { $_ })
 if(!$items.Count){throw 'Empty policy catalogue'}
 foreach($p in $items){
 if($p.Id -isnot [string] -or $p.Id -notmatch '^[A-Za-z][A-Za-z0-9]+$' -or $p.Review -isnot [bool] -or $p.Profile -notin @('Recommended','Maximum','Privacy','Custom') -or $p.Name -isnot [string] -or $p.Name -notmatch '^[A-Za-z][A-Za-z0-9]+$' -or ($p.Value -isnot [int] -and $p.Value -isnot [long])){throw 'Invalid catalogue field type or identifier'}
 }
 if(@($items|Group-Object -Property Path,Name|Where-Object Count -gt 1).Count){throw 'Duplicate registry target'}
 $duplicates=@($items|Group-Object Id|Where-Object Count -gt 1)
 if($duplicates.Count){throw ('Duplicate policy IDs: '+($duplicates.Name -join ', '))}
 foreach($p in $items){
 if(!(Test-ControlApprovedTarget $p)){throw "Unapproved registry target: $($p.Id)"}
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

function Test-ControlApprovedTarget {
 param($Policy)
 $allowed=@(
 'RecallSnapshots|HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|DisableAIDataAnalysis|1|Maximum|False'
 'Recall|HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|AllowRecallEnablement|0|Maximum|False'
 'ClickToDo|HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|DisableClickToDo|1|Recommended|False'
 'LegacyCopilot|HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot|TurnOffWindowsCopilot|1|Recommended|False'
 'StartWebSuggestions|HKCU:\SOFTWARE\Policies\Microsoft\Windows\Explorer|DisableSearchBoxSuggestions|1|Privacy|True'
 'EdgeSidebar|HKLM:\SOFTWARE\Policies\Microsoft\Edge|HubsSidebarEnabled|0|Maximum|False'
 'EdgeCompose|HKLM:\SOFTWARE\Policies\Microsoft\Edge|ComposeInlineEnabled|0|Recommended|False'
 'EdgeAIHistory|HKLM:\SOFTWARE\Policies\Microsoft\Edge|EdgeHistoryAISearchEnabled|0|Recommended|False'
 'EdgeAIAPIs|HKLM:\SOFTWARE\Policies\Microsoft\Edge|BuiltInAIAPIsEnabled|0|Recommended|False'
 'AdvertisingId|HKLM:\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo|DisabledByGroupPolicy|1|Privacy|False'
 'TailoredExperiences|HKCU:\SOFTWARE\Policies\Microsoft\Windows\CloudContent|DisableTailoredExperiencesWithDiagnosticData|1|Privacy|True'
 'Telemetry|HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection|AllowTelemetry|1|Privacy|True'
 'ConsumerFeatures|HKLM:\SOFTWARE\Policies\Microsoft\Windows\CloudContent|DisableWindowsConsumerFeatures|1|Privacy|True'
 'CloudSearch|HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search|AllowCloudSearch|0|Privacy|True'
 'ActivityPublishing|HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|PublishUserActivities|0|Privacy|False'
 'ActivityUpload|HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|UploadUserActivities|0|Privacy|False'
 'PaintCreator|HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint|DisableImageCreator|1|Recommended|False'
 'PaintCocreator|HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint|DisableCocreator|1|Recommended|False'
 'NotepadAI|HKLM:\SOFTWARE\Policies\WindowsNotepad|DisableAIFeatures|1|Recommended|False'
 'PaintGenerativeFill|HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint|DisableGenerativeFill|1|Recommended|False'
 'SettingsAgent|HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI|DisableSettingsAgent|1|Recommended|True'
 'EdgeCopilot|HKLM:\SOFTWARE\Policies\Microsoft\Edge|EdgeCopilotEnabled|0|Recommended|True'
 'VoiceActivation|HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy|LetAppsActivateWithVoice|2|Privacy|False'
 'VoiceAboveLock|HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy|LetAppsActivateWithVoiceAboveLock|2|Privacy|False'
 'ActivityFeed|HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|EnableActivityFeed|0|Privacy|False'
 'OnlineSpeech|HKLM:\SOFTWARE\Policies\Microsoft\InputPersonalization|AllowInputPersonalization|0|Custom|False'
 'CrossDeviceClipboard|HKLM:\SOFTWARE\Policies\Microsoft\Windows\System|AllowCrossDeviceClipboard|0|Custom|False'
 'AccountInfo|HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy|LetAppsAccessAccountInfo|2|Custom|False'
 )
 return ("$($Policy.Id)|$($Policy.Path)|$($Policy.Name)|$($Policy.Value)|$($Policy.Profile)|$($Policy.Review)" -in $allowed)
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

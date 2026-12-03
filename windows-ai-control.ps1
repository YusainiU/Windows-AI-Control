#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param([ValidateSet('Menu','Audit','Disable','RemoveApps','RemoveRecall','Restore','Verify')][string]$Action='Menu', [string[]]$Feature, [string]$Backup, [string]$OutputDirectory="$env:LOCALAPPDATA\Windows-AI-Control", [switch]$CreateRestorePoint)
$ErrorActionPreference='Stop'
$policies=@(
 @{Id='RecallSnapshots'; Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name='DisableAIDataAnalysis'; Value=1},
 @{Id='Recall'; Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name='AllowRecallEnablement'; Value=0},
 @{Id='ClickToDo'; Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name='DisableClickToDo'; Value=1},
 @{Id='LegacyCopilot'; Path='HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot'; Name='TurnOffWindowsCopilot'; Value=1},
 @{Id='StartWebSuggestions'; Path='HKCU:\SOFTWARE\Policies\Microsoft\Windows\Explorer'; Name='DisableSearchBoxSuggestions'; Value=1},
 @{Id='EdgeSidebar'; Path='HKLM:\SOFTWARE\Policies\Microsoft\Edge'; Name='HubsSidebarEnabled'; Value=0}
)
$appNames=@('Microsoft.Copilot','Microsoft.Windows.Ai.Copilot.Provider')
# Provider is discovery-only; never remove system providers.
$removable=@('Microsoft.Copilot')
$admin=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$os=Get-CimInstance Win32_OperatingSystem
if ([int]$os.BuildNumber -lt 22000 -or $os.ProductType -ne 1) {throw 'Windows 11 client required.'}
function Read-Policy($p) {
 $k=Get-Item -LiteralPath $p.Path -ErrorAction SilentlyContinue
 $exists=$null -ne $k -and $k.GetValueNames() -contains $p.Name
 [pscustomobject]@{Id=$p.Id;Path=$p.Path;Name=$p.Name;Exists=$exists;Kind=if($exists){$k.GetValueKind($p.Name).ToString()}else{$null};Value=if($exists){$k.GetValue($p.Name,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)}else{$null};Target=$p.Value;Status=if($exists -and $k.GetValue($p.Name) -eq $p.Value){'Policy configured (enforcement unverified)'}else{'Not configured to target'}}
}
function Save-Json($obj,$path) { $obj | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $path -Encoding UTF8 }
function New-RunDirectory { $d=Join-Path $OutputDirectory ([guid]::NewGuid().ToString()); New-Item -ItemType Directory -Path $d -Force | Out-Null; $d }
function Get-Audit {
 $errors=@(); $apps=@(); $provisioned=@(); $optional=@(); $tasks=@()
 try { $apps=@($(if($admin){Get-AppxPackage -AllUsers}else{Get-AppxPackage}) | Where-Object {$_.Name -match 'Copilot|Recall|WindowsAI|AIHost|AIX|Paint|Photos|Notepad|OfficeHub'} | Select-Object Name,PackageFullName,NonRemovable) } catch {$errors+="Apps: $_"}
 if($admin){
 try {$provisioned=@(Get-AppxProvisionedPackage -Online | Where-Object {$_.DisplayName -match 'Copilot|Recall|WindowsAI|AIHost|AIX|Paint|Photos|Notepad|OfficeHub'} | Select-Object DisplayName,PackageName)}catch{$errors+="Provisioning: $_"}
 try {$optional=@(Get-WindowsOptionalFeature -Online | Where-Object {$_.FeatureName -match 'Recall|Copilot|WindowsAI'} | Select-Object FeatureName,@{n='State';e={$_.State.ToString()}})}catch{$errors+="Optional features: $_"}
 }else{$errors+='Not elevated: provisioning and optional features not scanned; apps limited to current user.'}
 try {$tasks=@(Get-ScheduledTask | Where-Object {($_.TaskName+$_.TaskPath) -match 'Copilot|Recall|WindowsAI|AIHost|AIX'} | Select-Object TaskName,TaskPath,@{n='State';e={$_.State.ToString()}})}catch{$errors+="Tasks: $_"}
 [pscustomobject]@{Timestamp=(Get-Date).ToString('o');Computer=$env:COMPUTERNAME;Build=$os.BuildNumber;Edition=$os.Caption;Elevated=$admin;UserSid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value;Policies=@($policies|ForEach-Object {Read-Policy $_});Apps=$apps;Provisioned=$provisioned;Optional=$optional;Tasks=$tasks;Warnings=$errors;ManualReview=@('Paint, Photos, Notepad, Microsoft 365, browser extensions, third-party AI and semantic search require manual review; detection is not proof of AI use.')}
}
function Export-Audit($a,$dir){
 Save-Json $a (Join-Path $dir 'audit.json')
 $s=$a|ConvertTo-Json -Depth 12
 $s|Set-Content (Join-Path $dir 'audit.txt') -Encoding UTF8
 $encoded=[System.Net.WebUtility]::HtmlEncode($s)
 "<!doctype html><html><meta charset='utf-8'><title>Windows AI audit</title><style>body{font:16px system-ui;margin:3rem;color:#17283b}pre{white-space:pre-wrap;background:#eef2f6;padding:1rem}</style><h1>Windows AI audit</h1><p>Policy configuration is not proof of enforcement.</p><pre>$encoded</pre></html>"|Set-Content (Join-Path $dir 'audit.html') -Encoding UTF8
 Write-Host "Reports: $dir"
}
function Assert-Admin {if(!$admin){throw 'Run PowerShell as administrator.'}}
function Save-Baseline($selected){
 $dir=New-RunDirectory
 $a=Get-Audit; Export-Audit $a $dir
 Save-Json ([pscustomobject]@{Computer=$env:COMPUTERNAME;UserSid=$a.UserSid;Policies=@($selected|ForEach-Object {Read-Policy $_});Recall=@($a.Optional|Where-Object FeatureName -eq 'Recall')}) (Join-Path $dir 'backup.json')
 if($CreateRestorePoint){try{Checkpoint-Computer -Description 'Windows AI Control' -RestorePointType MODIFY_SETTINGS}catch{Write-Warning "Restore point failed: $_"}}
 Write-Host "Backup: $dir\backup.json"; $dir
}
function Invoke-Action([string]$mode){
 switch($mode){
 'Audit' {if($PSCmdlet.ShouldProcess($OutputDirectory,'Export read-only audit')){Export-Audit (Get-Audit) (New-RunDirectory)}}
 'Verify' {if(!$Backup){throw 'Specify -Backup pointing to an earlier audit.json.'}; $old=Get-Content -LiteralPath $Backup -Raw|ConvertFrom-Json; $now=Get-Audit; if($old.Computer -ne $now.Computer -or $old.UserSid -ne $now.UserSid -or $old.Elevated -ne $now.Elevated){throw 'Baseline must match computer, user and elevation.'}; $before=@($old.Apps.PackageFullName)+@($old.Provisioned.PackageName); $added=@(@($now.Apps.PackageFullName)+@($now.Provisioned.PackageName)|Where-Object {$_ -and $_ -notin $before}); $drift=@($now.Policies|Where-Object {$p=$_; $o=$old.Policies|Where-Object Id -eq $p.Id; $o.Exists -ne $p.Exists -or "$($o.Value)" -ne "$($p.Value)"}); $now|Add-Member NoteProperty NewOrUpdatedPackages $added; $now|Add-Member NoteProperty PolicyDrift $drift; if($PSCmdlet.ShouldProcess($OutputDirectory,'Export verification')){Export-Audit $now (New-RunDirectory)}}
 'Disable' {Assert-Admin; $selected=@($policies|Where-Object {!$Feature -or $_.Id -in $Feature}); if($Feature -and @($Feature|Where-Object {$_ -notin $policies.Id}).Count){throw 'Unknown feature ID.'}; if(!$PSCmdlet.ShouldProcess('Selected policies','Disable (Recall snapshots may be permanently deleted; Edge sidebar also affected)')){return}; if(!$WhatIfPreference -and ($selected.Id -contains 'Recall' -or $selected.Id -contains 'RecallSnapshots')){if((Read-Host 'Recall snapshots may be permanently deleted. Type DELETE to proceed') -cne 'DELETE'){return}}; $dir=Save-Baseline $selected; foreach($p in $selected){try{New-Item -Path $p.Path -Force|Out-Null; New-ItemProperty -LiteralPath $p.Path -Name $p.Name -Value $p.Value -PropertyType DWord -Force|Out-Null; "OK $($p.Id)"|Add-Content (Join-Path $dir 'changes.log')}catch{Write-Warning "Failed $($p.Id): $_"; "FAILED $($p.Id): $_"|Add-Content (Join-Path $dir 'changes.log')}}; Export-Audit (Get-Audit) $dir}
 'RemoveApps' {Assert-Admin; if(!$PSCmdlet.ShouldProcess('Microsoft.Copilot','Remove for all users and deprovision')){return}; if((Read-Host 'Reinstallation may require Microsoft Store. Type REMOVE') -cne 'REMOVE'){return}; $dir=Save-Baseline @(); foreach($a in @(Get-AppxPackage -AllUsers|Where-Object {$_.Name -in $removable -and !$_.NonRemovable})){try{Remove-AppxPackage -Package $a.PackageFullName -AllUsers; "Removed $($a.PackageFullName)"|Add-Content (Join-Path $dir 'changes.log')}catch{Write-Warning "$_"; "FAILED: $_"|Add-Content (Join-Path $dir 'changes.log')}}; foreach($a in @(Get-AppxProvisionedPackage -Online|Where-Object DisplayName -in $removable)){try{Remove-AppxProvisionedPackage -Online -PackageName $a.PackageName|Out-Null; "Deprovisioned $($a.PackageName)"|Add-Content (Join-Path $dir 'changes.log')}catch{Write-Warning "$_"; "FAILED: $_"|Add-Content (Join-Path $dir 'changes.log')}}; Export-Audit (Get-Audit) $dir}
 'RemoveRecall' {Assert-Admin; $r=Get-WindowsOptionalFeature -Online -FeatureName Recall -ErrorAction SilentlyContinue; if(!$r){Write-Warning 'Recall feature unavailable';return}; if($PSCmdlet.ShouldProcess('Recall','Disable optional feature; snapshots may be deleted')){if((Read-Host 'Type DELETE to proceed') -cne 'DELETE'){return}; $dir=Save-Baseline @(); Disable-WindowsOptionalFeature -Online -FeatureName Recall -NoRestart|Out-Host; Export-Audit (Get-Audit) $dir}}
 'Restore' {Assert-Admin; if(!$Backup){throw 'Specify -Backup pointing to backup.json.'}; $b=Get-Content -LiteralPath $Backup -Raw|ConvertFrom-Json; if($b.Computer -ne $env:COMPUTERNAME -or $b.UserSid -ne [Security.Principal.WindowsIdentity]::GetCurrent().User.Value){throw 'Backup computer/user mismatch.'}; foreach($entry in $b.Policies){$p=$policies|Where-Object Id -eq $entry.Id; if(!$p -or $entry.Path -ne $p.Path -or $entry.Name -ne $p.Name){throw 'Invalid backup policy.'}; if($entry.Exists -and $entry.Kind -notin @('DWord','QWord','String','ExpandString','MultiString','Binary')){throw 'Unsupported registry type.'}}; if(!$PSCmdlet.ShouldProcess('Saved policies','Restore')){return}; $dir=Save-Baseline @($policies|Where-Object Id -in @($b.Policies.Id)); foreach($entry in $b.Policies){if($entry.Exists){New-Item -Path $entry.Path -Force|Out-Null; $v=switch($entry.Kind){'DWord'{[int]$entry.Value};'QWord'{[long]$entry.Value};'Binary'{,[byte[]]$entry.Value};'MultiString'{,[string[]]$entry.Value};default{[string]$entry.Value}}; New-ItemProperty -LiteralPath $entry.Path -Name $entry.Name -PropertyType $entry.Kind -Value $v -Force|Out-Null}else{if(Test-Path $entry.Path){Remove-ItemProperty -LiteralPath $entry.Path -Name $entry.Name -ErrorAction SilentlyContinue}}}; Write-Warning 'Apps and Recall optional feature are not automatically restored. See README.'; Export-Audit (Get-Audit) $dir}
 }
}
if($Action -eq 'Menu'){do{Write-Host "`nWindows AI Control 1.0.0`n1 Audit`n2 Disable policies`n3 Remove Copilot app`n4 Disable Recall optional feature`n5 Restore policies`n6 Verify against audit`n0 Exit"; $choice=Read-Host 'Choice'; try{switch($choice){'1'{Invoke-Action Audit};'2'{Invoke-Action Disable};'3'{Invoke-Action RemoveApps};'4'{Invoke-Action RemoveRecall};'5'{$Backup=Read-Host 'backup.json path';Invoke-Action Restore};'6'{$Backup=Read-Host 'audit.json path';Invoke-Action Verify}}}catch{Write-Warning "$_"}}while($choice -ne '0')}else{Invoke-Action $Action}

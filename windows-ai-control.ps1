#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param([ValidateSet('Menu','Audit','Disable','RemoveApps','RemoveRecall','Restore','Verify','Apply','Backup','Check','EnableMonitoring','DisableMonitoring','ListPolicies','ExportProfile','ImportProfile','ListRestorePoints','NewRestorePoint','DeleteRestorePoint','OpenSystemRestore','ProtectionStatus','PreviewPolicy')][string]$Action='Menu', [string[]]$Feature, [ValidateSet('Recommended','Maximum','Privacy','Custom')][string]$Profile='Recommended', [string]$Backup, [string]$ProfileFile, [string]$OutputDirectory="$env:LOCALAPPDATA\Windows-AI-Control", [switch]$CreateRestorePoint, [string]$RestorePointRecord, [switch]$ConfirmRollbackReuse, [switch]$AllowExperimentalChanges)
$ErrorActionPreference='Stop'
$entryScript=$PSCommandPath
$consumerInstalled=Test-Path -LiteralPath (Join-Path $PSScriptRoot '.windows-ai-control-install')
if($consumerInstalled){
 if($AllowExperimentalChanges -or $CreateRestorePoint -or
    $Action -in @('Apply','Disable','ImportProfile','RemoveApps','RemoveRecall','NewRestorePoint','DeleteRestorePoint') -or
    ($Action -eq 'Restore' -and !$WhatIfPreference)){
  throw 'The installed consumer app supports audit and preview. Experimental policy and recovery changes are unavailable.'
 }
 $consumerIdentity=[Security.Principal.WindowsIdentity]::GetCurrent()
 try {
  if([Security.Principal.WindowsPrincipal]::new($consumerIdentity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
   throw 'Close the installed consumer app and open it from your normal Windows account.'
  }
 } finally { $consumerIdentity.Dispose() }
 if($Action -eq 'Menu'){
  Write-Host 'Open Windows AI Control from Start for Audit, Preview and reports.'
  return
 }
}
Import-Module (Join-Path $PSScriptRoot 'modules/PolicyCatalog.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'modules/RegistryValues.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'modules/SystemRestore.psm1') -Force
$policies=@(Get-ControlPolicy -Path (Join-Path $PSScriptRoot 'config/ai-policies.json'))
$appNames=@('Microsoft.Copilot','Microsoft.Windows.Ai.Copilot.Provider')
# Provider is discovery-only; never remove system providers.
$removable=@('Microsoft.Copilot')
$discoveryNames=@($appNames)+@('Microsoft.Paint','Microsoft.Windows.Photos','Microsoft.WindowsNotepad','Microsoft.MicrosoftOfficeHub','Microsoft.Microsoft365Copilot')
$admin=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$os=Get-CimInstance Win32_OperatingSystem
if(-not [Environment]::Is64BitProcess){throw 'Use 64-bit Windows PowerShell.'}
if ([int]$os.BuildNumber -lt 22000 -or $os.ProductType -ne 1) {throw 'Windows 11 client required.'}
function Read-Policy($p) {
 $k=$null
 try{$k=Get-Item -LiteralPath $p.Path -ErrorAction Stop}catch [System.Management.Automation.ItemNotFoundException]{} 
 $exists=$null -ne $k -and $k.GetValueNames() -contains $p.Name
 [pscustomobject]@{Id=$p.Id;Path=$p.Path;Name=$p.Name;Exists=$exists;Kind=if($exists){$k.GetValueKind($p.Name).ToString()}else{$null};Value=if($exists){,($k.GetValue($p.Name,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames))}else{$null};Target=$p.Value;Profile=$p.Profile;Source=$p.Source;Review=$p.Review;Compatibility=$p.Compatibility;Status=if($exists -and $k.GetValueKind($p.Name).ToString() -eq 'DWord' -and $k.GetValue($p.Name) -eq $p.Value){'Policy configured (enforcement unverified)'}else{'Not configured to target'}}
}
function Save-Json($obj,$path) { $obj | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $path -Encoding UTF8 }
function New-RunDirectory { $d=Join-Path $OutputDirectory ([guid]::NewGuid().ToString()); New-Item -ItemType Directory -Path $d -Force | Out-Null; $d }
function Get-Audit {
 $errors=@(); $apps=@(); $provisioned=@(); $optional=@(); $tasks=@()
 try { $apps=@($(if($admin){Get-AppxPackage -AllUsers}else{Get-AppxPackage}) | Where-Object {$_.Name -in $discoveryNames} | Select-Object Name,PackageFullName,NonRemovable) } catch {$errors+="Apps: $_"}
 if($admin){
 try {$provisioned=@(Get-AppxProvisionedPackage -Online | Where-Object {$_.DisplayName -in $discoveryNames} | Select-Object DisplayName,PackageName)}catch{$errors+="Provisioning: $_"}
 try {$optional=@(Get-WindowsOptionalFeature -Online | Where-Object {$_.FeatureName -match 'Recall|Copilot|WindowsAI'} | Select-Object FeatureName,@{n='State';e={$_.State.ToString()}})}catch{$errors+="Optional features: $_"}
 }else{$errors+='Not elevated: provisioning and optional features not scanned; apps limited to current user.'}
 try {$tasks=@(Get-ScheduledTask | Where-Object {($_.TaskName+$_.TaskPath) -match 'Copilot|Recall|WindowsAI|AIHost|AIX|ClickToDo'} | Select-Object TaskName,TaskPath,@{n='State';e={$_.State.ToString()}})}catch{$errors+="Tasks: $_"}
 [pscustomobject]@{Timestamp=(Get-Date).ToString('o');Computer=$env:COMPUTERNAME;Build=$os.BuildNumber;Edition=$os.Caption;Elevated=$admin;UserSid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value;Policies=@($policies|ForEach-Object {Read-Policy $_});Apps=$apps;Provisioned=$provisioned;Optional=$optional;Tasks=$tasks;Warnings=$errors;ManualReview=@('Paint, Photos, Notepad, Microsoft 365, browser extensions, third-party AI and semantic search require manual review; detection is not proof of AI use.')}
}
function Export-Audit($a,$dir){
 Save-Json $a (Join-Path $dir 'audit.json')
 $s=$a|ConvertTo-Json -Depth 12
 $lines=@("Windows AI Control audit", "Windows: $($a.Edition), build $($a.Build)", "Elevated: $($a.Elevated)", "", "POLICIES")
 $lines+=@($a.Policies|ForEach-Object {"$($_.Id): $($_.Status); current=$($_.Value); target=$($_.Target); review=$($_.Review)"})
 foreach($section in @('Apps','Provisioned','Optional','Tasks','Warnings','ManualReview','PolicyDrift','NewOrUpdatedPackages')) { $lines+=@("",$section); $lines+=@($a.$section|Out-String -Width 180) }
 $lines|Set-Content (Join-Path $dir 'audit.txt') -Encoding UTF8
 Write-Host "Policies: $($a.Policies.Count); apps: $($a.Apps.Count); warnings: $($a.Warnings.Count)"
 $enc={param($v) [System.Net.WebUtility]::HtmlEncode([string]$v)}
 $rows=@($a.Policies)
 if($null -ne $a.SelectedPolicyIds){$rows=@($rows|Where-Object Id -in @($a.SelectedPolicyIds))}
 $eligible=@($rows|Where-Object {!$_.Review})
 $matches=@($eligible|Where-Object Status -eq 'Policy configured (enforcement unverified)').Count
 $review=@($rows|Where-Object Review).Count
 $title=if($a.ReportType -eq 'Preview'){'Policy change preview'}elseif($null -ne $a.SelectedPolicyIds){'Profile check'}else{'Windows configuration audit'}
 $body=@("<h1>$title</h1><p>Windows AI Control | $(& $enc $a.Edition) | Build $(& $enc $a.Build)</p>","<p>Registry configuration is not proof of enforcement. Reports do not certify that AI features are disabled.</p>","<div class='metrics'><b>Eligible: $($eligible.Count)</b><b>Matching: $matches</b><b>Different: $($eligible.Count-$matches)</b><b>Manual review: $review</b></div>","<h2>Policy results</h2><table><thead><tr><th>Policy</th><th>Current</th><th>Target</th><th>Status</th></tr></thead><tbody>")
 foreach($row in $rows){
 $current=if($row.Exists){ConvertTo-Json -InputObject $row.Value -Compress -Depth 8}else{'Not configured'}
 $class=if($row.Review){'review'}elseif($row.Status -eq 'Policy configured (enforcement unverified)'){'match'}else{'different'}
 $status=if($row.Review){'Manual review only'}elseif($class -eq 'match'){'Matches target'}elseif($a.ReportType -eq 'Preview'){'Would set target DWORD; no change made'}else{'Differs from target'}
 $body+="<tr><td>$(& $enc $row.Id)</td><td>$(& $enc $current)</td><td>$(& $enc $row.Target)</td><td class='$class'>$(& $enc $status)</td></tr>"
 }
 $body+='</tbody></table>'
 foreach($section in @('Apps','Provisioned','Optional','Tasks','Warnings','ManualReview','PolicyDrift','NewOrUpdatedPackages')){
 if($a.ReportType -eq 'Preview' -and $section -in @('Apps','Provisioned','Optional','Tasks')){continue}
 $items=@($a.$section|Where-Object {$null -ne $_})
 $body+="<h2>$section</h2>"
 if(!$items.Count){$body+='<p>No entries reported.</p>';continue}
 if($items[0] -is [string]){$body+='<ul>';foreach($item in $items){$body+="<li>$(& $enc $item)</li>"};$body+='</ul>';continue}
 $columns=switch($section){'Apps'{@('Name','PackageFullName','NonRemovable')};'Provisioned'{@('DisplayName','PackageName')};'Optional'{@('FeatureName','State')};'Tasks'{@('TaskName','TaskPath','State')};'PolicyDrift'{@('Id','Value','Target','Status')};default{@($items[0].PSObject.Properties.Name)}}
 $body+='<table><thead><tr>'
 foreach($column in $columns){$body+="<th>$(& $enc $column)</th>"}
 $body+='</tr></thead><tbody>'
 foreach($item in $items){$body+='<tr>';foreach($column in $columns){$body+="<td>$(& $enc ($item.$column -join ', '))</td>"};$body+='</tr>'}
 $body+='</tbody></table>'
 }
 $style='body{font:15px Segoe UI,Arial,sans-serif;margin:32px;color:#17283b}h1{color:#173b63}h2{margin-top:28px}table{border-collapse:collapse;width:100%;table-layout:auto}th,td{text-align:left;padding:9px;border-bottom:1px solid #dbe3eb;overflow-wrap:anywhere}th{background:#e8eef5}tr:nth-child(even){background:#f7f9fc}.metrics{display:flex;flex-wrap:wrap;gap:12px}.metrics b{padding:12px;background:#eef2f6}.match{color:#166534}.different{color:#92400e}.review{color:#475569}@media print{body{margin:0;font-size:10pt}thead{display:table-header-group}tr{break-inside:avoid}h2{break-after:avoid}}'
 ("<!doctype html><html lang='en'><head><meta charset='utf-8'><title>$title</title><style>$style</style></head><body>"+($body -join [Environment]::NewLine)+"</body></html>")|Set-Content (Join-Path $dir 'audit.html') -Encoding UTF8
 Write-Host "Reports: $dir"
}
function Assert-Admin {if(!$admin){throw 'Run PowerShell as administrator.'}}
function Save-Baseline($selected,[switch]$RequireRestorePoint,[string]$RollbackRecord){
 if(($RequireRestorePoint -or $CreateRestorePoint) -and !$RollbackRecord -and !$AllowExperimentalChanges){throw 'Restore point creation requires -AllowExperimentalChanges.'}
 $dir=New-RunDirectory
 $a=Get-Audit; Export-Audit $a $dir
 Save-Json $a (Join-Path $dir 'before.json')
 Save-Json ([pscustomobject]@{Computer=$env:COMPUTERNAME;UserSid=$a.UserSid;Policies=@($selected|ForEach-Object {Read-Policy $_});Recall=@($a.Optional|Where-Object FeatureName -eq 'Recall')}) (Join-Path $dir 'backup.json')
 if($RollbackRecord){
 $record=Get-VerifiedControlRestorePoint -RecordPath $RollbackRecord
 if(!$ConfirmRollbackReuse -and (Read-Host "Reuse original recovery point $($record.SequenceNumber) for registry rollback? Type REUSE") -cne 'REUSE'){throw 'Rollback cancelled'}
 Save-Json $record (Join-Path $dir 'reused-restore-point.json')
 }elseif($RequireRestorePoint -or $CreateRestorePoint){New-ControlRestorePoint -Directory $dir}
 Write-Host "Backup: $dir\backup.json"; $dir
}
function Invoke-Action([string]$mode){
 if($mode -in @('Apply','Disable','ImportProfile','RemoveApps','RemoveRecall','Restore','NewRestorePoint','DeleteRestorePoint') -and !$WhatIfPreference -and !$AllowExperimentalChanges){
 throw 'Protected beta: actual policy and recovery mutations require explicit -AllowExperimentalChanges. Use a disposable test VM; mappings and recovery are not certified.'
 }
 if($mode -in @('ExportProfile','ImportProfile')){
 if(!$ProfileFile){throw 'Specify -ProfileFile'}
 if($mode -eq 'ExportProfile'){
 $selected=@(Select-ControlPolicy -Policies $policies -Profile $Profile -Feature $Feature)
 if(!$selected.Count){throw 'No eligible policies'}
 if(Test-Path -LiteralPath $ProfileFile){throw 'Profile file already exists'}
 if($PSCmdlet.ShouldProcess($ProfileFile,'Export policy IDs')){Save-Json ([pscustomobject]@{Schema=1;Features=@($selected.Id)}) $ProfileFile}
 }else{
 $import=Get-Content -LiteralPath $ProfileFile -Raw|ConvertFrom-Json
 if($import.Schema -ne 1 -or !$import.Features -or @($import.Features|Where-Object {$_ -isnot [string] -or $_ -notin $policies.Id}).Count){throw 'Invalid profile'}
 $Feature=@($import.Features); $Profile='Custom'
 Invoke-Action Disable
 }
 return
 }
 if($mode -eq 'ListPolicies'){ $policies|Select-Object Id,Profile,Review,Compatibility,Source|Format-List|Out-Host; return }
 if($mode -in @('EnableMonitoring','DisableMonitoring')){
 Import-Module (Join-Path $PSScriptRoot 'modules/Monitoring.psm1') -Force
 if($PSCmdlet.ShouldProcess('Current user scheduled task',$mode)){
 if($mode -eq 'EnableMonitoring'){Register-ControlMonitor -ScriptPath $entryScript -Profile $Profile -OutputDirectory $OutputDirectory}else{Unregister-ControlMonitor}
 }
 return
 }
 if($mode -eq 'PreviewPolicy'){
 $selected=@(Select-ControlPolicy -Policies $policies -Profile $Profile -Feature $Feature)
 $rows=@($selected|ForEach-Object {Read-Policy $_})
 $a=[pscustomobject]@{ReportType='Preview';Edition=$os.Caption;Build=$os.BuildNumber;Policies=$rows;Warnings=@('Preview only: no registry changes. Enforcement unverified. Recall snapshot deletion may be irreversible if later applied.');Apps=@();Provisioned=@();Optional=@();Tasks=@()}
 Export-Audit $a (New-RunDirectory)
 return
 }
 if($mode -eq 'Check'){
 $a=Get-Audit
 $selected=@(Select-ControlPolicy -Policies $policies -Profile $Profile -Feature $Feature)
 $drift=@($a.Policies|Where-Object {$_.Id -in $selected.Id -and $_.Status -ne 'Policy configured (enforcement unverified)'})
 $a|Add-Member NoteProperty PolicyDrift $drift
 $a|Add-Member NoteProperty SelectedPolicyIds @($selected.Id)
 if($PSCmdlet.ShouldProcess($OutputDirectory,'Export profile compliance report')){Export-Audit $a (New-RunDirectory)}
 Write-Host "Profile $Profile : $($selected.Count - $drift.Count) of $($selected.Count) eligible settings match; $($drift.Count) differ. Enforcement unverified."
 if($drift.Count){$drift|Select-Object Id,Exists,Kind,Value,Target|Format-Table -AutoSize|Out-Host}
 return
 }
 switch($mode){
 'ProtectionStatus' {Assert-Admin; try{$points=@(Get-ControlRestorePoints); Write-Host "System Restore enumeration succeeded; $($points.Count) points found. This does not establish that protection is enabled or creation is available. Open System Protection to inspect drive settings."}catch{throw "System Restore enumeration failed: $_"}}
 'ListRestorePoints' {Assert-Admin; $points=@(Get-ControlRestorePoints | Select-Object SequenceNumber,Description,CreationTime); $points | Format-Table -AutoSize | Out-Host; if($PSCmdlet.ShouldProcess($OutputDirectory,'Export restore point inventory')){Save-Json ([pscustomobject]@{Points=$points}) (Join-Path (New-RunDirectory) 'restore-points.json')}}
 'NewRestorePoint' {Assert-Admin; if($PSCmdlet.ShouldProcess('Windows System Restore','Create verified restore point')){$dir=New-RunDirectory; New-ControlRestorePoint -Directory $dir; Write-Host "Restore point record: $dir\restore-point.json"}}
 'DeleteRestorePoint' {Assert-Admin; if(!$RestorePointRecord){throw 'Specify -RestorePointRecord'}; if($PSCmdlet.ShouldProcess($RestorePointRecord,'Delete matching application restore point')){if((Read-Host 'Type DELETE to remove this recovery option') -ceq 'DELETE'){Remove-ControlRestorePoint -RecordPath $RestorePointRecord}}}
 'OpenSystemRestore' {Assert-Admin; if($PSCmdlet.ShouldProcess('Windows System Restore','Open native recovery wizard')){Start-Process (Join-Path $env:SystemRoot 'System32\rstrui.exe')}}

 'Audit' {if($PSCmdlet.ShouldProcess($OutputDirectory,'Export read-only audit')){Export-Audit (Get-Audit) (New-RunDirectory)}}
 'Verify' {if(!$Backup){throw 'Specify -Backup pointing to an earlier audit.json.'}; $old=Get-Content -LiteralPath $Backup -Raw|ConvertFrom-Json; $now=Get-Audit; if($old.Computer -ne $now.Computer -or $old.UserSid -ne $now.UserSid -or $old.Elevated -ne $now.Elevated){throw 'Baseline must match computer, user and elevation.'}; $before=@($old.Apps.PackageFullName)+@($old.Provisioned.PackageName); $added=@(@($now.Apps.PackageFullName)+@($now.Provisioned.PackageName)|Where-Object {$_ -and $_ -notin $before}); $drift=@($now.Policies|Where-Object {$p=$_; $o=$old.Policies|Where-Object Id -eq $p.Id; $o.Kind -ne $p.Kind -or $o.Exists -ne $p.Exists -or (ConvertTo-Json -InputObject $o.Value -Compress -Depth 12) -cne (ConvertTo-Json -InputObject $p.Value -Compress -Depth 12)}); $now|Add-Member NoteProperty NewOrUpdatedPackages $added; $now|Add-Member NoteProperty PolicyDrift $drift; if($PSCmdlet.ShouldProcess($OutputDirectory,'Export verification')){Export-Audit $now (New-RunDirectory)}; Write-Host "Verification: $($drift.Count) policy differences; $($added.Count) new or updated packages. Enforcement unverified."; if($drift.Count){$drift|Select-Object Id,Exists,Kind,Value,Target|Format-Table -AutoSize|Out-Host}}
 'Backup' {Assert-Admin; if($PSCmdlet.ShouldProcess($OutputDirectory,'Save configuration backup')){Save-Baseline @($policies|Where-Object {!$_.Review})|Out-Host}}
 'Apply' {Invoke-Action Disable}
 'Disable' {Assert-Admin; $selected=@(Select-ControlPolicy -Policies $policies -Profile $Profile -Feature $Feature); $selected=@($selected|Where-Object { (Read-Policy $_).Status -ne 'Policy configured (enforcement unverified)' }); if(!$selected.Count){Write-Host 'No eligible policy changes required.';return}; $selected|Select-Object Id,Path,Name,Value|Format-Table -AutoSize|Out-Host; if($os.Caption -match 'Home'){Write-Warning 'Windows Home: administrative policy enforcement is not established.'}; $selected|Select-Object Id,Compatibility|Format-Table -Wrap|Out-Host; if($Feature -and @($Feature|Where-Object {$_ -notin $policies.Id}).Count){throw 'Unknown feature ID.'}; if($selected.Id -contains 'Recall' -or $selected.Id -contains 'RecallSnapshots'){Write-Warning 'Recall snapshots may be permanently deleted.'}; if($selected.Id -contains 'EdgeSidebar'){Write-Warning 'Edge sidebar functionality will be restricted.'}; if(!$PSCmdlet.ShouldProcess('Selected policies','Apply registry restrictions')){return}; if(!$WhatIfPreference -and ($selected.Id -contains 'Recall' -or $selected.Id -contains 'RecallSnapshots')){if((Read-Host 'Recall snapshots may be permanently deleted. Type DELETE to proceed') -cne 'DELETE'){return}}; $dir=Save-Baseline $selected -RequireRestorePoint; $failures=0; foreach($p in $selected){try{if(!(Test-Path -LiteralPath $p.Path)){New-Item -Path $p.Path -Force|Out-Null}; New-ItemProperty -LiteralPath $p.Path -Name $p.Name -Value $p.Value -PropertyType DWord -Force|Out-Null; "OK $($p.Id)"|Add-Content (Join-Path $dir 'changes.log')}catch{$failures++;Write-Warning "Failed $($p.Id): $_"; "FAILED $($p.Id): $_"|Add-Content (Join-Path $dir 'changes.log')}}; Export-Audit (Get-Audit) $dir; if($failures){throw "$failures policy changes failed; review changes.log and backup.json"}}
 'RemoveApps' {Assert-Admin; $installed=@(Get-AppxPackage -AllUsers|Where-Object {$_.Name -in $removable -and !$_.NonRemovable}); $staged=@(Get-AppxProvisionedPackage -Online|Where-Object DisplayName -in $removable); if(!$installed.Count -and !$staged.Count){Write-Host 'No removable Copilot packages or provisioned packages found.';return}; $installed|Select-Object Name,PackageFullName|Format-Table|Out-Host; $staged|Select-Object DisplayName,PackageName|Format-Table|Out-Host; if(!$PSCmdlet.ShouldProcess('Microsoft.Copilot','Remove for all users and deprovision')){return}; if((Read-Host 'Reinstallation may require Microsoft Store. Type REMOVE') -cne 'REMOVE'){return}; $dir=Save-Baseline @() -RequireRestorePoint; $failures=0; foreach($a in $installed){try{Remove-AppxPackage -Package $a.PackageFullName -AllUsers; "Removed $($a.PackageFullName)"|Add-Content (Join-Path $dir 'changes.log')}catch{$failures++;Write-Warning "$_"; "FAILED: $_"|Add-Content (Join-Path $dir 'changes.log')}}; foreach($a in $staged){try{Remove-AppxProvisionedPackage -Online -PackageName $a.PackageName|Out-Null; "Deprovisioned $($a.PackageName)"|Add-Content (Join-Path $dir 'changes.log')}catch{$failures++;Write-Warning "$_"; "FAILED: $_"|Add-Content (Join-Path $dir 'changes.log')}}; Export-Audit (Get-Audit) $dir; if($failures){throw "$failures package operations failed; review changes.log"}}
 'RemoveRecall' {Assert-Admin; $r=Get-WindowsOptionalFeature -Online -FeatureName Recall -ErrorAction SilentlyContinue; if(!$r){Write-Warning 'Recall feature unavailable';return}; if($r.State -eq 'DisabledWithPayloadRemoved'){Write-Host 'Recall payload already removed.';return}; if($PSCmdlet.ShouldProcess('Recall','Disable optional feature; snapshots may be deleted')){if((Read-Host 'Type DELETE to proceed') -cne 'DELETE'){return}; $dir=Save-Baseline @() -RequireRestorePoint; Disable-WindowsOptionalFeature -Online -FeatureName Recall -Remove -NoRestart|Out-Host; Export-Audit (Get-Audit) $dir}}
 'Restore' {Assert-Admin; if(!$Backup){throw 'Specify -Backup pointing to backup.json.'}; $b=Get-Content -LiteralPath $Backup -Raw|ConvertFrom-Json; if($b.Computer -ne $env:COMPUTERNAME -or $b.UserSid -ne [Security.Principal.WindowsIdentity]::GetCurrent().User.Value){throw 'Backup computer/user mismatch.'}; if(!$b.Policies -or @($b.Policies|Group-Object Id|Where-Object Count -gt 1).Count){throw 'Empty or duplicate backup policies'}; foreach($entry in $b.Policies){if($entry.Exists -isnot [bool]){throw 'Invalid backup existence flag'}; $p=$policies|Where-Object Id -eq $entry.Id; if(!$p -or $entry.Path -ne $p.Path -or $entry.Name -ne $p.Name){throw 'Invalid backup policy.'}; if($entry.Exists -and $entry.Kind -notin @('DWord','QWord','String','ExpandString','MultiString','Binary')){throw 'Unsupported registry type.'}; if($entry.Exists){$null=Convert-SavedRegistryValue $entry}; if($p.Review -and !$WhatIfPreference){throw "Restoration of manual-review policy $($p.Id) is blocked. Use a backup limited to eligible policies."}}; $b.Policies|Select-Object Id,Exists,Kind,Value|Format-Table -AutoSize|Out-Host; if(!$PSCmdlet.ShouldProcess('Saved policies','Restore')){return}; $rollbackRecord=Join-Path (Split-Path -Parent (Get-Item -LiteralPath $Backup).FullName) 'restore-point.json'; if(!(Test-Path -LiteralPath $rollbackRecord -PathType Leaf)){$rollbackRecord=$null}; $dir=Save-Baseline @($policies|Where-Object Id -in @($b.Policies.Id)) -RequireRestorePoint -RollbackRecord $rollbackRecord;  $failures=0; foreach($entry in $b.Policies){try{if($entry.Exists){if(!(Test-Path -LiteralPath $entry.Path)){New-Item -Path $entry.Path -Force|Out-Null}; $v=Convert-SavedRegistryValue $entry; New-ItemProperty -LiteralPath $entry.Path -Name $entry.Name -PropertyType $entry.Kind -Value $v -Force|Out-Null}else{if(Test-Path $entry.Path){if((Get-Item -LiteralPath $entry.Path).GetValueNames() -contains $entry.Name){Remove-ItemProperty -LiteralPath $entry.Path -Name $entry.Name -ErrorAction Stop}}}; "OK $($entry.Id)"|Add-Content (Join-Path $dir 'changes.log')}catch{$failures++;Write-Warning "Restore failed $($entry.Id): $_"; "FAILED $($entry.Id): $_"|Add-Content (Join-Path $dir 'changes.log')}}; Write-Warning 'Apps and Recall optional feature are not automatically restored. See README.'; Export-Audit (Get-Audit) $dir; if($failures){throw "$failures restore operations failed; review changes.log and backup.json"}}
 }
}
if($Action -eq 'Menu'){if($WhatIfPreference){Write-Host 'Menu preview: use explicit -Action with -WhatIf to preview individual operations.';return};do{Write-Host "`nWindows AI Control development`n1 Audit`n2 Apply selected profile`n3 Remove Copilot app`n4 Disable Recall optional feature`n5 Restore policies`n6 Verify against audit`n7 Backup configuration`n8 List policies`n9 Check profile`n10 Export profile`n11 Import profile`n12 Enable monitoring`n13 Disable monitoring`n14 List restore points / check availability`n15 Create restore point`n16 Delete application restore point`n17 Open Windows recovery wizard`n0 Exit"; $choice=Read-Host 'Choice'; try{switch($choice){'1'{Invoke-Action Audit};'2'{$Profile=Read-Host 'Recommended, Maximum, Privacy or Custom'; if($Profile -notin @('Recommended','Maximum','Privacy','Custom')){throw 'Invalid profile'}; $Feature=$null; if($Profile -eq 'Custom'){$policies|Where-Object {!$_.Review}|Select-Object Id,Profile,Name,Value|Format-Table -AutoSize|Out-Host; $Feature=(Read-Host 'Comma-separated policy IDs').Split(',')|ForEach-Object {$_.Trim()}}; Invoke-Action Disable};'3'{Invoke-Action RemoveApps};'4'{Invoke-Action RemoveRecall};'5'{$Backup=Read-Host 'backup.json path';Invoke-Action Restore};'6'{$Backup=Read-Host 'audit.json path';Invoke-Action Verify};'7'{Invoke-Action Backup};'8'{Invoke-Action ListPolicies};'9'{$Profile=Read-Host 'Recommended, Maximum or Privacy';$Feature=$null;Invoke-Action Check};'10'{$Profile=Read-Host 'Recommended, Maximum or Privacy';$Feature=$null;$ProfileFile=Read-Host 'New profile JSON path';Invoke-Action ExportProfile};'11'{$ProfileFile=Read-Host 'Profile JSON path';Invoke-Action ImportProfile};'12'{$Profile=Read-Host 'Recommended, Maximum or Privacy';Invoke-Action EnableMonitoring};'13'{Invoke-Action DisableMonitoring};'14'{Invoke-Action ListRestorePoints};'15'{Invoke-Action NewRestorePoint};'16'{$RestorePointRecord=Read-Host 'restore-point.json path';Invoke-Action DeleteRestorePoint};'17'{Invoke-Action OpenSystemRestore}}}catch{Write-Warning "$_"}}while($choice -ne '0')}else{Invoke-Action $Action}

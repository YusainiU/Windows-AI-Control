$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/PolicyCatalog.psm1') -Force
$p=@(Get-ControlPolicy (Join-Path $root 'config/ai-policies.json'))
if($p.Count -lt 28){throw 'Catalogue unexpectedly truncated'}
if(@($p|Where-Object { !$_.Id -or !$_.Path }).Count){throw 'Missing policy ID or path'}
$r=@(Select-ControlPolicy $p Recommended)
if(!$r.Count -or @($r|Where-Object {$_.Review -or $_.Profile -ne 'Recommended'}).Count){throw 'Recommended profile unsafe'}
$m=@(Select-ControlPolicy $p Maximum)
if('Recall' -notin $m.Id -or 'Recall' -in $r.Id){throw 'Recall isolation failed'}
$failed=$false
try{Select-ControlPolicy $p Custom @('unknown')}catch{$failed=$true}
if(!$failed){throw 'Unknown ID accepted'}
Get-ChildItem $root -Recurse -File | Where-Object Extension -in @('.ps1','.psm1') | ForEach-Object {
 $tokens=$null;$errors=$null
 [System.Management.Automation.Language.Parser]::ParseFile($_.FullName,[ref]$tokens,[ref]$errors)|Out-Null
 if($errors.Count){throw ($errors|Out-String)}
}


$n=@($p|Where-Object Id -eq 'NotepadAI')
if($n.Count -ne 1 -or $n[0].Path -ne 'HKLM:\SOFTWARE\Policies\WindowsNotepad' -or $n[0].Review){throw 'Notepad mapping incorrect'}
$v=@(Select-ControlPolicy $p Privacy)
if('VoiceActivation' -notin $v.Id -or ($v|Where-Object Id -eq 'VoiceActivation').Value -ne 2){throw 'Voice privacy mapping incorrect'}
if('EdgeCopilot' -in @(Select-ControlPolicy $p Maximum).Id){throw 'Mobile-only policy selected'}

$main=Get-Content -LiteralPath (Join-Path $root 'windows-ai-control.ps1') -Raw
$readme=Get-Content -LiteralPath (Join-Path $root 'docs/technical-reference.md') -Raw
$match=[regex]::Match($main,"\[ValidateSet\(([^)]+)\)\]\[string\]\x24Action")
if(!$match.Success){throw 'Cannot locate action declarations'}
foreach($action in ($match.Groups[1].Value -split ',')){
 $name=$action.Trim("'"," ")
 if(!$readme.Contains("-Action $name")){throw "README missing action $name"}
}
foreach($script in @('Install','Update','Uninstall')){
 if(!$readme.Contains("$script.ps1")){throw "README missing $script.ps1"}
}
Import-Module (Join-Path $root 'modules/RegistryValues.psm1') -Force
foreach($fixture in @(@{Exists=$true;Kind='DWord';Value=-1},@{Exists=$true;Kind='QWord';Value=[long]9223372036854775807},@{Exists=$true;Kind='String';Value=''},@{Exists=$true;Kind='Binary';Value=@(0,255)},@{Exists=$true;Kind='MultiString';Value=@('a','b')})){
 $result=Convert-SavedRegistryValue $fixture
 if(($result|ConvertTo-Json -Compress) -ne ($fixture.Value|ConvertTo-Json -Compress)){throw "Registry conversion failed: $($fixture.Kind)"}
}
foreach($bad in @(@{Exists=$true;Kind='DWord';Value='1'},@{Exists=$true;Kind='Binary';Value=@(256)},@{Exists=$true;Kind='Unknown';Value=1})){
 $rejected=$false
 try{$null=Convert-SavedRegistryValue $bad}catch{$rejected=$true}
 if(!$rejected){throw 'Invalid registry value accepted'}
}
Write-Host 'Catalogue, parser, registry conversion and documentation checks passed'

Import-Module (Join-Path $root 'modules/Monitoring.psm1') -Force
$sid='S-1-5-18'
$exe='C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe'
$xml=[xml]@'
<Task xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task"><RegistrationInfo><Description>Read-only Windows AI policy report; no automatic changes</Description></RegistrationInfo><Principals><Principal><UserId>S-1-5-18</UserId></Principal></Principals><Actions><Exec><Command>C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe</Command><Arguments>-NoProfile -NonInteractive -File "C:\App\windows-ai-control.ps1" -Action Check -Profile Recommended -OutputDirectory "C:\Reports"</Arguments></Exec></Actions></Task>
'@
if(!(Test-MonitorDefinition $xml $sid $exe)){throw 'Valid monitoring definition rejected'}
foreach($bad in @($xml.OuterXml.Replace('-Action Check','-Action Apply'),$xml.OuterXml.Replace('S-1-5-18','S-1-5-19'),$xml.OuterXml.Replace('powershell.exe','cmd.exe'))){
 $rejected=$false
 try{$null=Test-MonitorDefinition ([xml]$bad) $sid $exe}catch{$rejected=$true}
 if(!$rejected){throw 'Unexpected monitoring definition accepted'}
}
Write-Host 'Monitoring ownership checks passed'

foreach($id in @('ConsumerFeatures','TailoredExperiences','CloudSearch','StartWebSuggestions')){if(!($p|Where-Object Id -eq $id).Review){throw "Unverified policy eligible: $id"}}

Import-Module (Join-Path $root 'modules/InstallSafety.psm1') -Force
Assert-ControlTree (Join-Path $root 'modules')
$tmp=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
try {
 New-Item -ItemType Directory -Path $tmp | Out-Null
 New-Item -ItemType Directory -Path (Join-Path $tmp 'target') | Out-Null
 New-Item -ItemType Junction -Path (Join-Path $tmp 'link') -Target (Join-Path $tmp 'target') | Out-Null
 $rejected=$false
 try {Assert-ControlTree $tmp}catch{$rejected=$true}
 $ancestorRejected=$false
 try {Assert-ControlAncestors (Join-Path $tmp 'link')}catch{$ancestorRejected=$true}
 if(!$ancestorRejected){throw 'Redirected ancestor accepted'}
 if(!$rejected){throw 'Junction accepted by installation guard'}
} finally {
 if(Test-Path -LiteralPath (Join-Path $tmp 'link')){[IO.Directory]::Delete((Join-Path $tmp 'link'))}
 if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp -Recurse -Force}
}
Write-Host 'Installation tree safety checks passed'

Import-Module (Join-Path $root 'modules/SystemRestore.psm1') -Force
$point=[pscustomobject]@{SequenceNumber=42;Description='Windows AI Control 12345678-1234-1234-1234-123456789abc';CreationTime='test'}
$record=[pscustomobject]@{Computer=$env:COMPUTERNAME;SequenceNumber=42;Description=$point.Description;CreationTime='test'}
if(!(Test-ControlRestorePointRecord $record $point)){throw 'Valid restore point record rejected'}
$record.SequenceNumber=43
if(Test-ControlRestorePointRecord $record $point){throw 'Mismatched restore point accepted'}
Write-Host 'Restore point identity checks passed'

$record.SequenceNumber=42
$record.CreationTime='different'
if(Test-ControlRestorePointRecord $record $point){throw 'Mismatched restore point timestamp accepted'}
$record.CreationTime='test'
$record.Description='Unrelated restore point'
if(Test-ControlRestorePointRecord $record $point){throw 'Unrelated restore point accepted'}
$main=Get-Content -LiteralPath (Join-Path $root 'windows-ai-control.ps1') -Raw
if(!$main.Contains('-RequireRestorePoint -RollbackRecord')){throw 'Rollback protection missing'}
Write-Host 'Rollback protection source and identity checks passed'

$gui=Get-Content -LiteralPath (Join-Path $root 'Windows-AI-Control-GUI.ps1') -Raw
$match=[regex]::Match($gui,"(?s)\[xml\]\x24xaml=@'\r?\n(.*?)\r?\n'@")
if(!$match.Success){throw 'GUI XAML missing'}
[xml]$layout=$match.Groups[1].Value
if($layout.DocumentElement.LocalName -ne 'Window'){throw 'Invalid GUI layout'}
Write-Host 'Desktop interface XML checks passed'

if(!$gui.Contains('-NonInteractive') -or !$gui.Contains('RedirectStandardOutput')){throw 'Integrated engine output missing'}

if(!$gui.Contains('-ConfirmRollbackReuse') -or !$gui.Contains('SystemPropertiesProtection.exe')){throw 'GUI recovery controls missing'}

$version=(Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+-beta\.\d+$'){throw 'Invalid beta version'}
foreach($name in @('Setup.cmd','Setup-GUI.ps1','scripts/Shortcuts.ps1')){if(!(Test-Path -LiteralPath (Join-Path $root $name) -PathType Leaf)){throw "Missing setup component $name"}}

foreach($control in @('Apply','ExecuteRestore','CreatePoint','DeletePoint')){if(!$gui.Contains("FindName('$control').IsEnabled="+'$false')){throw "Missing desktop safety gate: $control"}}

if(!$gui.Contains('Name="HeaderVersion"') -or !$gui.Contains('Name="AboutVersion"') -or !$gui.Contains('StrokeStartLineCap')){throw 'Desktop version display or branding missing'}

foreach($control in @('ResultPolicies','ResultSummary','OpenResult')){if(!$gui.Contains('Name="'+$control+'"')){throw "Missing result control $control"}}

foreach($control in @('PolicyDetails','Components','ComponentSummary')){if(!$gui.Contains('Name="'+$control+'"')){throw "Missing structured result control $control"}}

if(!$main.Contains('restore-points.json') -or !$main.Contains('@media print')){throw 'Structured recovery or print report missing'}

foreach($token in @('ExitFile','WaitForExit()','TryParse','OutputFormat','SilentlyContinue')){if(!$gui.Contains($token)){throw "Missing worker completion safeguard: $token"}}

foreach($token in @('SelectionSummary','ClearSelection','customIds','AI and privacy scan','CanChoose')){if(!$gui.Contains($token)){throw "Missing custom selection feature: $token"}}

if(!$main.Contains('AllowExperimentalChanges') -or !$main.Contains('Restoration of manual-review policy')){throw 'Protected CLI mutation gate missing'}

$launcher=Get-Content -LiteralPath (Join-Path $root 'Launch-GUI.cmd') -Raw
if($launcher -match '(?i)-Verb\s+RunAs' -or $gui.Contains('#Requires -RunAsAdministrator')){throw 'Default desktop launch must not request elevation'}
if(!$gui.Contains('Standard-user beta (limited audit)')){throw 'Limited audit mode label missing'}

foreach($policy in $p){if(!$gui.Contains("  "+$policy.Id+"='")){throw "Missing friendly name: $($policy.Id)"}}
foreach($name in @('HomeScan','AdvancedMode','AdvancedPolicies','AdvancedRecovery','AdvancedReports','AdvancedHealth')){if(!$gui.Contains('Name="'+$name+'"')){throw "Missing beginner navigation: $name"}}
Write-Host 'Beginner navigation and friendly policy name checks passed'

if(!$gui.Contains('Name="NativePreview"') -or !$gui.Contains('scripts/Preview-NativeTransaction.ps1')){throw 'Native preview integration missing'}

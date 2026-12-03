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
$readme=Get-Content -LiteralPath (Join-Path $root 'README.md') -Raw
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

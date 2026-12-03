$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/PolicyCatalog.psm1') -Force
$p=@(Get-ControlPolicy (Join-Path $root 'config/ai-policies.json'))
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
Write-Host 'Catalogue and parser checks passed'

$n=@($p|Where-Object Id -eq 'NotepadAI')
if($n.Count -ne 1 -or $n[0].Path -ne 'HKLM:\SOFTWARE\Policies\WindowsNotepad' -or $n[0].Review){throw 'Notepad mapping incorrect'}
$v=@(Select-ControlPolicy $p Privacy)
if('VoiceActivation' -notin $v.Id -or ($v|Where-Object Id -eq 'VoiceActivation').Value -ne 2){throw 'Voice privacy mapping incorrect'}
if('EdgeCopilot' -in @(Select-ControlPolicy $p Maximum).Id){throw 'Mobile-only policy selected'}

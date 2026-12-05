#Requires -Version 5.1
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/ControlApplicationPlan.psm1') -Force
$catalogue=Join-Path $root 'config/ai-policies.json'
$p=New-ControlApplicationPlan '{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"]}' $catalogue
if($p.WriteAllowed -or $p.Policies.Count -ne 1 -or $p.Policies[0].WriteAllowed){throw 'Unsafe preview'}
foreach($bad in @('{"Schema":1,"Action":"Apply","PolicyIds":["NotepadAI"]}','{"Schema":1,"Action":"Preview","PolicyIds":["Recall"]}','{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI","NotepadAI"]}','{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI"],"Path":"HKLM:"}')){
 $rejected=$false
 try {New-ControlApplicationPlan $bad $catalogue|Out-Null}catch{$rejected=$true}
 if(!$rejected){throw 'Unsafe request accepted'}
}
Write-Host 'Protected application preview checks passed'

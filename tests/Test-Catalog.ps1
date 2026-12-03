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

#Requires -Version 5.1
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$old=$env:LOCALAPPDATA
$tmp=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
try{
 $env:LOCALAPPDATA=$tmp
 $reports=Join-Path $tmp 'Windows-AI-Control'
 $a=Join-Path $reports ([guid]::NewGuid().ToString())
 $b=Join-Path $reports ([guid]::NewGuid().ToString())
 foreach($d in @($a,$b)){
 New-Item -ItemType Directory -Path $d -Force|Out-Null
 Set-Content -LiteralPath (Join-Path $d 'audit.json') -Value '{}'
 if($d -eq $b){Set-Content -LiteralPath (Join-Path $d 'backup.json') -Value '{}'}
 Get-ChildItem -LiteralPath $d|ForEach-Object {$_.LastWriteTime=(Get-Date).AddDays(-40)}
 (Get-Item -LiteralPath $d).LastWriteTime=(Get-Date).AddDays(-40)
 }
 $cleaner=Join-Path $root 'scripts/Clean-Reports.ps1'
 $rows=@(& $cleaner -Preview)
 if($rows.Count -ne 1 -or $rows[0].Path -ne $a){throw 'Cleanup eligibility mismatch'}
 & $cleaner -WhatIf
 if(!(Test-Path -LiteralPath $a)){throw 'WhatIf deleted report'}
 & $cleaner -ApprovedPath @($b) -Confirm:$false
 if(!(Test-Path -LiteralPath $a)){throw 'Unapproved report deleted'}
 & $cleaner -ApprovedPath @($a) -Confirm:$false
 if((Test-Path -LiteralPath $a) -or !(Test-Path -LiteralPath (Join-Path $b 'backup.json'))){throw 'Cleanup or recovery protection failed'}
}finally{
 $env:LOCALAPPDATA=$old
 if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp -Recurse -Force}
}
Write-Host 'Report cleanup fixture checks passed'

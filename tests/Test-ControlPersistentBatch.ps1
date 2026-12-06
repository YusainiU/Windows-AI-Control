#Requires -Version 5.1
$ErrorActionPreference='Stop'
$module=Join-Path $PSScriptRoot '../modules/ControlPersistentBatch.psm1'
Import-Module $module -Force
$dir=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$null=New-Item -ItemType Directory -Path $dir
$id=[guid]::NewGuid()
$a=[pscustomobject]@{Exists=$false;Kind=$null;Value=$null}
$b=[pscustomobject]@{Exists=$true;Kind='DWord';Value=1}
$c=[pscustomobject]@{Exists=$true;Kind='DWord';Value=3}
try{
 $null=Invoke-ControlPersistentBatch $dir Prepare $id -States ([ordered]@{NotepadAI=$a;PaintCreator=$a})
 $null=Invoke-ControlPersistentBatch $dir Begin $id -PolicyId NotepadAI -Observed $a
 $null=Invoke-ControlPersistentBatch $dir Verify $id -PolicyId NotepadAI -Observed $b
 $null=Invoke-ControlPersistentBatch $dir Begin $id -PolicyId PaintCreator -Observed $a
 Remove-Module ControlPersistentBatch
 Import-Module $module -Force
 $r=Invoke-ControlPersistentBatch $dir Recover $id -States @{NotepadAI=$b;PaintCreator=$c}
 if($r.WriteAllowed -or ($r.Plans.PolicyId -join ',') -ne 'PaintCreator,NotepadAI' -or $r.Plans[0].Phase -ne 'Conflict' -or $r.Plans[1].Phase -ne 'RollbackProposed'){throw 'Reload recovery failed'}
 $rejected=$false
 try{$null=Invoke-ControlPersistentBatch $dir Inspect ([guid]::NewGuid())}catch{$rejected=$true}
 if(!$rejected){throw 'Foreign identity accepted'}
 $path=Join-Path $dir 'batch.json'
 $e=Get-Content $path -Raw|ConvertFrom-Json
 $e.Digest='invalid'
 $e|ConvertTo-Json|Set-Content $path
 $rejected=$false
 try{$null=Invoke-ControlPersistentBatch $dir Inspect $id}catch{$rejected=$true}
 if(!$rejected){throw 'Corruption accepted'}
 Write-Host 'Persistent batch recovery simulation checks passed'
}finally{Remove-Item -LiteralPath $dir -Recurse -Force}

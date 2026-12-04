#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param([ValidateRange(1,3650)][int]$OlderThanDays=30,[switch]$Preview,[string[]]$ApprovedPath)
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/InstallSafety.psm1') -Force
$root=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control'
if(!(Test-Path -LiteralPath $root)){return}
Assert-ControlAncestors $root
$guidPattern='^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$'
$cutoff=(Get-Date).AddDays(-$OlderThanDays)
$allowed=@('audit.json','audit.html','audit.txt')
$parents=@(Get-Item -LiteralPath $root)
$parents+=@(Get-ChildItem -LiteralPath $root -Directory -Force | Where-Object {$_.Name -match ('^desktop-'+$guidPattern.Substring(1)) -and !($_.Attributes -band [IO.FileAttributes]::ReparsePoint)})
foreach($parent in $parents){
 Assert-ControlAncestors $parent.FullName
 foreach($dir in Get-ChildItem -LiteralPath $parent.FullName -Directory -Force){
 if($dir.Name -notmatch $guidPattern -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){continue}
 $items=@(Get-ChildItem -LiteralPath $dir.FullName -Force)
 if(!$items.Count -or !($items.Name -contains 'audit.json')){continue}
 if(@($items|Where-Object {$_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $_.Name -notin $allowed -or $_.LastWriteTime -ge $cutoff}).Count){continue}
 if($dir.LastWriteTime -ge $cutoff){continue}
 $candidate=[pscustomobject]@{Path=$dir.FullName;Files=$items.Count;Bytes=($items|Measure-Object Length -Sum).Sum;Modified=$dir.LastWriteTime}
 if($Preview){$candidate;continue}
 if($PSBoundParameters.ContainsKey('ApprovedPath') -and $dir.FullName -notin $ApprovedPath){continue}
 if($PSCmdlet.ShouldProcess($dir.FullName,'Delete ordinary audit report files')){
 Assert-ControlAncestors $dir.FullName
 $fresh=@(Get-ChildItem -LiteralPath $dir.FullName -Force)
 if(!$fresh.Count -or !($fresh.Name -contains 'audit.json') -or @($fresh|Where-Object {$_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $_.Name -notin $allowed -or $_.LastWriteTime -ge $cutoff}).Count){continue}
 foreach($file in $fresh){Remove-Item -LiteralPath $file.FullName -ErrorAction Stop}
 # Nonrecursive deletion: never remove unexpected contents.
 [IO.Directory]::Delete($dir.FullName,$false)
 $candidate
 }
 }
}

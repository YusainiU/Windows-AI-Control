#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param([switch]$Remove)
$ErrorActionPreference='Stop'
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
$target=Join-Path $dest 'Launch-GUI.cmd'
if(!$Remove -and (!(Test-Path -LiteralPath $target -PathType Leaf) -or !(Test-Path -LiteralPath (Join-Path $dest '.windows-ai-control-install') -PathType Leaf))){throw 'Install Windows AI Control first'}
$shell=New-Object -ComObject WScript.Shell
foreach($folder in @([Environment]::GetFolderPath('DesktopDirectory'),[Environment]::GetFolderPath('Programs'))){
 if(!$folder -or !(Test-Path -LiteralPath $folder -PathType Container)){continue}
 $path=Join-Path $folder 'Windows AI Control.lnk'
 if(Test-Path -LiteralPath $path){
 if((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Refusing shortcut reparse point'}
 $existing=$shell.CreateShortcut($path)
 if($existing.TargetPath -ne $target -or $existing.Arguments){throw "Unrelated shortcut exists: $path"}
 if($Remove -and $PSCmdlet.ShouldProcess($path,'Remove matching shortcut')){Remove-Item -LiteralPath $path}
 continue
 }
 if(!$Remove -and $PSCmdlet.ShouldProcess($path,'Create shortcut')){
 $link=$shell.CreateShortcut($path)
 $link.TargetPath=$target
 $link.WorkingDirectory=$dest
 $link.Description='Windows AI Control'
 $link.IconLocation="$env:SystemRoot\System32\imageres.dll, 77"
 $link.Save()
 }
}

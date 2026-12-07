#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param()
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/InstallSafety.psm1') -Force
$root=Split-Path $PSScriptRoot -Parent
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
Assert-ControlAncestors $env:LOCALAPPDATA
Assert-ControlAncestors $PSScriptRoot
if(!(Test-Path -LiteralPath $dest -PathType Container)){throw 'No existing installation; use Install.ps1'}
if((Get-Item -LiteralPath $dest).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Refusing reparse point'}
Assert-ControlTree $dest
if(!(Test-Path -LiteralPath (Join-Path $dest '.windows-ai-control-install') -PathType Leaf) -or (Get-Content -LiteralPath (Join-Path $dest '.windows-ai-control-install') -Raw).Trim() -ne 'WindowsAIControl-v1'){throw 'Installation ownership marker missing or invalid; review directory manually'}
if([IO.Path]::GetFullPath($root).TrimEnd('\') -eq [IO.Path]::GetFullPath($dest).TrimEnd('\')){throw 'Run Update.ps1 from a separate reviewed checkout'}
$name="WindowsAIControl-$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)"
if(Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue){throw 'Disable monitoring before updating'}
if(!$PSCmdlet.ShouldProcess($dest,'Stage reviewed checkout and retain previous application directory')){return}
$stage="$dest.stage-$([guid]::NewGuid())"
$previous="$dest.previous-$([guid]::NewGuid())"
try{
 New-Item -ItemType Directory -Path $stage|Out-Null
 foreach($item in @('windows-ai-control.ps1','Windows-AI-Control-GUI.ps1','Launch-GUI.cmd','Setup-GUI.ps1','Setup.cmd','VERSION','modules','config','docs','tests','README.md','LICENSE','CHANGELOG.md','scripts')){
 Assert-ControlTree (Join-Path $root $item)
 Copy-Item -LiteralPath (Join-Path $root $item) -Destination $stage -Recurse -ErrorAction Stop
 }
 $native=Join-Path $root 'native-preview'
 if(Test-Path -LiteralPath $native){
  Assert-ControlTree $native
  Copy-Item -LiteralPath $native -Destination $stage -Recurse -ErrorAction Stop
 }
 Assert-ControlTree $stage
 & (Join-Path $stage 'tests/Test-Catalog.ps1')
 Set-Content -LiteralPath (Join-Path $stage '.windows-ai-control-install') -Value 'WindowsAIControl-v1'
 Assert-ControlTree $dest
 Move-Item -LiteralPath $dest -Destination $previous
 try{if(Test-Path -LiteralPath $dest){throw 'Destination appeared during update'}; Move-Item -LiteralPath $stage -Destination $dest}catch{if(!(Test-Path -LiteralPath $dest)){Move-Item -LiteralPath $previous -Destination $dest}else{Write-Warning "Previous installation retained at $previous; destination requires manual review"};throw}
 Write-Host "Updated: $dest"
 Write-Host "Previous application retained: $previous"
}catch{
 if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force}
 throw
}

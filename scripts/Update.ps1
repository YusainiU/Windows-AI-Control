#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess=$true)]
param()
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
if(!(Test-Path -LiteralPath $dest -PathType Container)){throw 'No existing installation; use Install.ps1'}
if((Get-Item -LiteralPath $dest).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Refusing reparse point'}
if(!(Test-Path -LiteralPath (Join-Path $dest '.windows-ai-control-install') -PathType Leaf) -or (Get-Content -LiteralPath (Join-Path $dest '.windows-ai-control-install') -Raw).Trim() -ne 'WindowsAIControl-v1'){throw 'Installation ownership marker missing or invalid; review directory manually'}
if([IO.Path]::GetFullPath($root).TrimEnd('\') -eq [IO.Path]::GetFullPath($dest).TrimEnd('\')){throw 'Run Update.ps1 from a separate reviewed checkout'}
$name="WindowsAIControl-$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)"
if(Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue){throw 'Disable monitoring before updating'}
if(!$PSCmdlet.ShouldProcess($dest,'Stage reviewed checkout and retain previous application directory')){return}
$stage="$dest.stage-$([guid]::NewGuid())"
$previous="$dest.previous-$([guid]::NewGuid())"
try{
 New-Item -ItemType Directory -Path $stage|Out-Null
 foreach($item in @('windows-ai-control.ps1','modules','config','docs','tests','README.md','LICENSE','scripts')){
 Copy-Item -LiteralPath (Join-Path $root $item) -Destination $stage -Recurse -ErrorAction Stop
 }
 & (Join-Path $stage 'tests/Test-Catalog.ps1')
 Set-Content -LiteralPath (Join-Path $stage '.windows-ai-control-install') -Value 'WindowsAIControl-v1'
 Move-Item -LiteralPath $dest -Destination $previous
 try{Move-Item -LiteralPath $stage -Destination $dest}catch{Move-Item -LiteralPath $previous -Destination $dest;throw}
 Write-Host "Updated: $dest"
 Write-Host "Previous application retained: $previous"
}catch{
 if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force}
 throw
}

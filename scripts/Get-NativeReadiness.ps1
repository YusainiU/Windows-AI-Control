#Requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
try {
 if(([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Use a standard-user session.'}
} finally {$identity.Dispose()}
$root=Split-Path $PSScriptRoot -Parent
$helper=Join-Path $root 'native-preview\SecurityContract.exe'
if(!(Test-Path -LiteralPath $helper -PathType Leaf)){$helper=Join-Path $root 'security\SecurityContract\bin\Release\net10.0-windows\SecurityContract.exe'}
if(!(Test-Path -LiteralPath $helper -PathType Leaf)){throw 'Native helper unavailable.'}
$info=New-Object Diagnostics.ProcessStartInfo
$info.FileName=$helper
$info.Arguments='--installation-readiness'
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$p=New-Object Diagnostics.Process
$p.StartInfo=$info
try {
 if(!$p.Start()){throw 'Helper start failed'}
 $out=$p.StandardOutput.ReadToEndAsync()
 $err=$p.StandardError.ReadToEndAsync()
 if(!$p.WaitForExit(15000) -or !$out.Wait(2000) -or !$err.Wait(2000)){throw 'Readiness timeout'}
 if($p.ExitCode -ne 0 -or $out.Result.Length -gt 32768){throw 'Readiness inspection failed'}
 $result=$out.Result|ConvertFrom-Json
 if($result.Schema -ne 1 -or $result.Status -cne 'Blocked' -or $result.WriteAllowed -isnot [bool] -or $result.WriteAllowed){throw 'Unexpected readiness response'}
 $result
} finally {
 try {if(!$p.HasExited){$p.Kill();$null=$p.WaitForExit(2000)}}catch{}
 $p.Dispose()
}

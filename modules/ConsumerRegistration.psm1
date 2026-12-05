function Get-ConsumerRegistration {
 $dest=Join-Path $env:LOCALAPPDATA 'Windows-AI-Control-App'
 $exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
 $script=Join-Path $dest 'scripts\Remove-Consumer.ps1'
 [pscustomobject]@{Key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowsAIControlConsumer';Command=('"'+$exe+'" -NoProfile -STA -File "'+$script+'"');Location=$dest}
}
function Assert-ConsumerRegistration {
 $r=Get-ConsumerRegistration
 if(Test-Path -LiteralPath $r.Key){
  $v=Get-ItemProperty -LiteralPath $r.Key
  if($v.UninstallString -cne $r.Command -or $v.InstallLocation -cne $r.Location -or $v.WindowsAIControlOwner -cne 'WindowsAIControl-v1'){throw 'Unrelated uninstall registration; refusing modification.'}
 }
}
function Register-ConsumerUninstall {
 Assert-ConsumerRegistration
 $r=Get-ConsumerRegistration
 if(!(Test-Path -LiteralPath $r.Key)){New-Item -Path $r.Key -Force|Out-Null}
 $values=@{DisplayName='Windows AI Control';DisplayVersion=(Get-Content -LiteralPath (Join-Path $r.Location 'VERSION') -Raw).Trim();InstallLocation=$r.Location;UninstallString=$r.Command;WindowsAIControlOwner='WindowsAIControl-v1';Publisher='Windows AI Control project'}
 foreach($name in $values.Keys){New-ItemProperty -LiteralPath $r.Key -Name $name -Value $values[$name] -PropertyType String -Force|Out-Null}
 foreach($name in @('NoModify','NoRepair')){New-ItemProperty -LiteralPath $r.Key -Name $name -Value 1 -PropertyType DWord -Force|Out-Null}
}
function Unregister-ConsumerUninstall {
 Assert-ConsumerRegistration
 $r=Get-ConsumerRegistration
 if(Test-Path -LiteralPath $r.Key){Remove-Item -LiteralPath $r.Key -ErrorAction Stop}
}
Export-ModuleMember -Function Get-ConsumerRegistration,Assert-ConsumerRegistration,Register-ConsumerUninstall,Unregister-ConsumerUninstall

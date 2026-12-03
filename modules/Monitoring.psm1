function Register-ControlMonitor {
 param([string]$ScriptPath,[string]$Profile,[string]$OutputDirectory)
 if($ScriptPath -notmatch '^[A-Za-z]:\\' -or $OutputDirectory -notmatch '^[A-Za-z]:\\'){throw 'Monitoring requires a local Windows drive, not a WSL or network path.'}
 if($Profile -notin @('Recommended','Maximum','Privacy')){throw 'Monitoring requires a named profile.'}
 if($ScriptPath.Contains('"') -or $OutputDirectory.Contains('"')){throw 'Invalid path'}
 $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
 $name="WindowsAIControl-$sid"
 $exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
 $args='-NoProfile -NonInteractive -File "{0}" -Action Check -Profile {1} -OutputDirectory "{2}"' -f $ScriptPath,$Profile,$OutputDirectory
 $action=New-ScheduledTaskAction -Execute $exe -Argument $args
 $trigger=New-ScheduledTaskTrigger -Daily -At 9am
 $principal=New-ScheduledTaskPrincipal -UserId $sid -LogonType Interactive -RunLevel Limited
 Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Principal $principal -Description 'Read-only Windows AI policy report; no automatic changes' -Force | Out-Null
 Write-Host "Registered $name (daily 09:00, while signed in). Reports only."
}
function Unregister-ControlMonitor {
 $name="WindowsAIControl-$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)"
 if(Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue){Unregister-ScheduledTask -TaskName $name -Confirm:$false}
}
Export-ModuleMember -Function Register-ControlMonitor,Unregister-ControlMonitor

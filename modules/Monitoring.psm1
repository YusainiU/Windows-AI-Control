function Register-ControlMonitor {
 param([string]$ScriptPath,[string]$Profile,[string]$OutputDirectory)
 if($ScriptPath -notmatch '^[A-Za-z]:\\' -or $OutputDirectory -notmatch '^[A-Za-z]:\\'){throw 'Monitoring requires a local Windows drive, not a WSL or network path.'}
 if($Profile -notin @('Recommended','Maximum','Privacy')){throw 'Monitoring requires a named profile.'}
 if($ScriptPath.Contains('"') -or $OutputDirectory.Contains('"')){throw 'Invalid path'}
 $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
 $name="WindowsAIControl-$sid"
 if(Get-ScheduledTask -TaskName $name -TaskPath '\' -ErrorAction SilentlyContinue){throw 'Monitoring task already exists; disable it before registering again'}
 $exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
 $args='-NoProfile -NonInteractive -File "{0}" -Action Check -Profile {1} -OutputDirectory "{2}"' -f $ScriptPath,$Profile,$OutputDirectory
 $action=New-ScheduledTaskAction -Execute $exe -Argument $args
 $trigger=New-ScheduledTaskTrigger -Daily -At 9am
 $principal=New-ScheduledTaskPrincipal -UserId $sid -LogonType Interactive -RunLevel Limited
 Register-ScheduledTask -TaskName $name -TaskPath '\' -Action $action -Trigger $trigger -Principal $principal -Description 'Read-only Windows AI policy report; no automatic changes' | Out-Null
 Write-Host "Registered $name (daily 09:00, while signed in). Reports only."
}
function Unregister-ControlMonitor {
 $name="WindowsAIControl-$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)"
 $task=Get-ScheduledTask -TaskName $name -TaskPath '\' -ErrorAction SilentlyContinue
 if($task){
 if($task.Description -ne 'Read-only Windows AI policy report; no automatic changes' -or $task.Principal.UserId -ne [Security.Principal.WindowsIdentity]::GetCurrent().User.Value -or @($task.Actions).Count -ne 1 -or $task.Actions.Argument -notmatch ' -Action Check -Profile '){throw 'Task ownership could not be established; review Task Scheduler manually'}
 Unregister-ScheduledTask -TaskName $name -TaskPath '\' -Confirm:$false
 }
}
Export-ModuleMember -Function Register-ControlMonitor,Unregister-ControlMonitor

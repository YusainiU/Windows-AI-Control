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
function Resolve-MonitorSid {
 param([string]$Identity)
 try {
  if($Identity -match '^S-1-'){return ([Security.Principal.SecurityIdentifier]::new($Identity)).Value}
  return ([Security.Principal.NTAccount]::new($Identity)).Translate([Security.Principal.SecurityIdentifier]).Value
 } catch {throw 'Cannot resolve scheduled task principal to a SID'}
}
function Test-MonitorDefinition {
 param($Definition,[string]$ExpectedSid,[string]$ExpectedExe)
 $ns=New-Object System.Xml.XmlNamespaceManager($Definition.NameTable)
 $ns.AddNamespace('t','http://schemas.microsoft.com/windows/2004/02/mit/task')
 $description=$Definition.SelectSingleNode('/t:Task/t:RegistrationInfo/t:Description',$ns)
 $principals=$Definition.SelectNodes('/t:Task/t:Principals/t:Principal',$ns)
 $actions=$Definition.SelectNodes('/t:Task/t:Actions/*',$ns)
 if(!$description -or $description.InnerText -ne 'Read-only Windows AI policy report; no automatic changes'){throw 'Monitoring ownership: description mismatch'}
 if($principals.Count -ne 1 -or $actions.Count -ne 1 -or $actions[0].LocalName -ne 'Exec'){throw 'Monitoring ownership: unexpected principal or action count/type'}
 $user=$principals[0].SelectSingleNode('t:UserId',$ns)
 if(!$user -or (Resolve-MonitorSid $user.InnerText) -ne $ExpectedSid){throw 'Monitoring ownership: principal mismatch'}
 $command=$actions[0].SelectSingleNode('t:Command',$ns)
 $arguments=$actions[0].SelectSingleNode('t:Arguments',$ns)
 if(!$command -or $command.InnerText -ne $ExpectedExe){throw 'Monitoring ownership: executable mismatch'}
 if(!$arguments -or $arguments.InnerText -notmatch '^-NoProfile -NonInteractive -File "[A-Za-z]:\\[^"]+\\windows-ai-control\.ps1" -Action Check -Profile (Recommended|Maximum|Privacy) -OutputDirectory "[A-Za-z]:\\[^"]+"
 $name="WindowsAIControl-$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)"
 $task=Get-ScheduledTask -TaskName $name -TaskPath '\' -ErrorAction SilentlyContinue
 if($task){
 $definition=[xml](Export-ScheduledTask -TaskName $name -TaskPath '\' -ErrorAction Stop)
 $exe=Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
 $null=Test-MonitorDefinition $definition ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value) $exe
 Unregister-ScheduledTask -TaskName $name -TaskPath '\' -Confirm:$false
 }
}
Export-ModuleMember -Function Register-ControlMonitor,Unregister-ControlMonitor,Test-MonitorDefinition
){throw 'Monitoring ownership: unexpected command arguments'}
 return $true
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

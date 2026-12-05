#Requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
function New-Observation($area,$name,$state,$detail){
 [pscustomobject]@{Area=$area;Name=$name;State=$state;Detail=$detail}
}
foreach($entry in @(
 @{Area='Authentication';Name='Web Account Manager';Service='TokenBroker'},
 @{Area='Authentication';Name='Microsoft account sign-in assistant';Service='wlidsvc'},
 @{Area='Authentication';Name='Credential Manager';Service='VaultSvc'},
 @{Area='Licensing';Name='Software Protection';Service='sppsvc'},
 @{Area='Licensing';Name='Office Software Protection';Service='osppsvc'},
 @{Area='Licensing';Name='Client License Service';Service='ClipSVC'},
 @{Area='Updates';Name='Windows Update';Service='wuauserv'},
 @{Area='Updates';Name='Background Intelligent Transfer';Service='BITS'},
 @{Area='Security';Name='Microsoft Defender Antivirus';Service='WinDefend'},
 @{Area='Security';Name='Windows Firewall';Service='MpsSvc'},
 @{Area='Applications';Name='Microsoft Store Install Service';Service='InstallService'},
 @{Area='Applications';Name='WSL service';Service='WslService'},
 @{Area='Applications';Name='Legacy WSL service';Service='LxssManager'}
)){
 try{
 $svc=Get-Service -Name $entry.Service -ErrorAction Stop
 $state=if($svc.StartType -eq 'Disabled'){'Disabled - review'}else{'Observed'}
 New-Observation $entry.Area $entry.Name $state ("Service: {0}; status: {1}; startup: {2}" -f $entry.Service,$svc.Status,$svc.StartType)
 }catch{New-Observation $entry.Area $entry.Name 'Unavailable / not installed' 'Service could not be queried; may be optional or absent.'}
}
foreach($row in & (Join-Path $PSScriptRoot 'Check-OfficeSignIn.ps1')){
 New-Observation 'Office' ("Sign-in "+$row.Version) $row.Status ("{0}; value: {1}" -f $row.Path,$row.Value)
}
foreach($hive in @('HKLM','HKCU')){
 $path=('{0}:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' -f $hive)
 try{
 $key=Get-Item -LiteralPath $path -ErrorAction Stop
 if($key.GetValueNames() -contains 'NoConnectedUser'){
 $v=$key.GetValue('NoConnectedUser')
 New-Observation 'Authentication' 'Microsoft account policy' $(if($v -eq 0){'Observed'}else{'Configured - review'}) "$path\NoConnectedUser = $v"
 }else{New-Observation 'Authentication' 'Microsoft account policy' 'Not configured here' $path}
 }catch [System.Management.Automation.ItemNotFoundException]{New-Observation 'Authentication' 'Microsoft account policy' 'Not configured here' $path}catch{New-Observation 'Authentication' 'Microsoft account policy' 'Unavailable - review' $path}
}
try{
 $profiles=@(Get-NetFirewallProfile -ErrorAction Stop)
 foreach($profile in $profiles){New-Observation 'Security' ("Firewall "+$profile.Name) $(if($profile.Enabled -eq 'True'){'Enabled'}else{'Review'}) ("Reported enabled: "+$profile.Enabled)}
}catch{New-Observation 'Security' 'Firewall profiles' 'Unavailable - review' 'Profile query failed or requires additional access.'}
try{
 $mp=Get-MpComputerStatus -ErrorAction Stop
 New-Observation 'Security' 'Defender real-time protection' $(if($mp.RealTimeProtectionEnabled){'Enabled'}else{'Review'}) 'Third-party antivirus or managed configuration may explain disabled protection.'
}catch{New-Observation 'Security' 'Defender status' 'Unavailable - review' 'Defender query failed or requires additional access.'}

#Requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
foreach($hive in @('HKCU','HKLM')){
 foreach($version in @('16.0','15.0')){
 foreach($branch in @('SOFTWARE\Policies\Microsoft\Office','SOFTWARE\Microsoft\Office')){
 $path=('{0}:\{1}\{2}\Common\SignIn' -f $hive,$branch,$version)
 $value=$null
 $status='Not configured at this location'
 try{
 $key=Get-Item -LiteralPath $path -ErrorAction Stop
 if($key.GetValueNames() -contains 'SignInOptions'){
 $value=$key.GetValue('SignInOptions')
 $status=if($key.GetValueKind('SignInOptions') -ne 'DWord'){'Unexpected registry type - review'}else{switch($value){0{'Both account types permitted by this setting'} 1{'Microsoft account only - review'} 2{'Organization account only - review'} 3{'Sign-in blocked - review'} default{'Unknown value - review'}}}
 }
 }catch [System.Management.Automation.ItemNotFoundException]{}catch{$status='Unable to inspect - review'}
 [pscustomobject]@{Scope="$hive $branch";Version=$version;Path=$path;Value=$value;Status=$status}
 }
 }
}

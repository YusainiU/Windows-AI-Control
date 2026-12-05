#Requires -Version 5.1
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/PolicyCatalog.psm1') -Force
$source=Join-Path $root 'config/ai-policies.json'
$catalog=@(Get-ControlPolicy $source)
$tmp=[IO.Path]::GetTempFileName()
try{
 foreach($target in @(
 @{Path='HKCU:\SOFTWARE\Policies\Microsoft\Office\16.0\Common\SignIn';Name='SignInOptions';Value=3},
 @{Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate';Name='DisableWindowsUpdateAccess';Value=1},
 @{Path='HKLM:\SOFTWARE\Policies\Microsoft\Windows\System';Name='BlockDomainPicturePassword';Value=1}
 )){
 $bad=[pscustomobject]@{Id='ForbiddenFixture';Path=$target.Path;Name=$target.Name;Value=$target.Value;Profile='Custom';Review=$false}
 ConvertTo-Json -InputObject @($catalog+@($bad)) -Depth 8|Set-Content -LiteralPath $tmp
 $rejected=$false
 try{Get-ControlPolicy $tmp|Out-Null}catch{$rejected=$true}
 if(!$rejected){throw "Forbidden target accepted: $($target.Name)"}
 }
}finally{Remove-Item -LiteralPath $tmp -Force}
Write-Host 'Essential service target protection checks passed'

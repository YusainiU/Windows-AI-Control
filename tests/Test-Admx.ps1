#Requires -Version 5.1
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$tmp=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
try{
 New-Item -ItemType Directory -Path $tmp|Out-Null
 @'
<policyDefinitions xmlns="http://schemas.microsoft.com/GroupPolicy/2006/07/PolicyDefinitions">
 <policies>
  <policy name="Fixture" class="Machine" key="SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo" valueName="DisabledByGroupPolicy">
   <enabledValue><decimal value="1"/></enabledValue>
  </policy>
  <policy name="WrongScope" class="User" key="SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo" valueName="DisabledByGroupPolicy">
   <enabledValue><decimal value="1"/></enabledValue>
  </policy>
 </policies>
</policyDefinitions>
'@ | Set-Content -LiteralPath (Join-Path $tmp 'fixture.admx')
 '<!DOCTYPE x [<!ENTITY x SYSTEM "file:///nonexistent">]><x>&x;</x>' | Set-Content -LiteralPath (Join-Path $tmp 'unsafe.admx')
 $result=& (Join-Path $root 'scripts/Inspect-Admx.ps1') -TemplateDirectory $tmp
 $row=@($result.Policies|Where-Object Id -eq 'AdvertisingId')[0]
 if($row.Status -ne 'Explicit decimal target found - review semantics' -or $row.Definitions.Count -ne 1){throw 'ADMX scope or target mismatch'}
 if(!@($result.Warnings|Where-Object {$_ -like '*unsafe.admx*'}).Count){throw 'DTD rejection not reported'}
 if(@($result.Policies|Where-Object Id -eq 'Recall')[0].Status -ne 'Not found'){throw 'Missing template incorrectly matched'}
}finally{Remove-Item -LiteralPath $tmp -Recurse -Force}
Write-Host 'ADMX fixture checks passed'

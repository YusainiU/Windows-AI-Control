#Requires -Version 5.1
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/CompatibilityBaseline.psm1') -Force
$a=[pscustomobject]@{Area='Office';Name='Sign-in 16.0';State='Not configured';Detail='HKCU:\fixture; value: '}
$b=[pscustomobject]@{Area='Office';Name='Sign-in 16.0';State='Sign-in blocked - review';Detail='HKCU:\fixture; value: 3'}
$c=[pscustomobject]@{Area='Security';Name='Firewall';State='Enabled';Detail='True'}
$d=[pscustomobject]@{Area='Updates';Name='Update';State='Observed';Detail='Manual'}
$baseline=New-CompatibilityBaseline -Rows @($a,$c)
$diff=@(Compare-CompatibilityBaseline -Baseline $baseline -Rows @($b,$d))
foreach($state in @('Changed','Missing','Added')){if(@($diff|Where-Object State -eq $state).Count -ne 1){throw "Expected $state"}}
if(@(Compare-CompatibilityBaseline -Baseline $baseline -Rows @($a,$c)|Where-Object State -ne 'Unchanged').Count){throw 'Identical baseline differs'}
$baseline.Computer='invalid-fixture'
$rejected=$false
try{Compare-CompatibilityBaseline -Baseline $baseline -Rows @($a)|Out-Null}catch{$rejected=$true}
if(!$rejected){throw 'Foreign baseline accepted'}
Write-Host 'Compatibility baseline fixture checks passed'

#Requires -Version 5.1
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$exe=(Get-Process -Id $PID).Path
foreach($name in @('Test-Parser.ps1','Test-Catalog.ps1','Test-ReportCleanup.ps1','Test-Admx.ps1','Test-EssentialServices.ps1','Test-CompatibilityBaseline.ps1','Test-ConsumerInstaller.ps1','Test-ControlApplicationPlan.ps1','Test-ControlApplicationReadiness.ps1','Test-ControlTransactionSimulation.ps1','Test-ControlJournalSimulation.ps1','Test-ControlBatchSimulation.ps1','Test-ControlPersistentBatch.ps1')){
 & $exe -NoProfile -File (Join-Path $PSScriptRoot $name)
 if($LASTEXITCODE -ne 0){throw "$name failed: $LASTEXITCODE"}
}
Write-Host 'All automated regression checks passed'

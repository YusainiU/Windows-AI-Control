function Get-ControlRestorePoints {
 if($PSVersionTable.PSEdition -ne 'Desktop' -or !(Get-Command Get-ComputerRestorePoint -ErrorAction SilentlyContinue)){throw 'System Restore operations require native Windows PowerShell 5.1.'}
 Get-ComputerRestorePoint -ErrorAction Stop
}
function New-ControlRestorePoint {
 param([Parameter(Mandatory)][string]$Directory)
 $description="Windows AI Control $([guid]::NewGuid())"
 $before=@(Get-ControlRestorePoints)
 Checkpoint-Computer -Description $description -RestorePointType MODIFY_SETTINGS -ErrorAction Stop
 $found=@(Get-ControlRestorePoints | Where-Object {$_.Description -ceq $description -and $_.SequenceNumber -notin $before.SequenceNumber})
 if($found.Count -ne 1){throw 'No unique new restore point verified. Operation aborted; Windows may limit creation frequency.'}
 $point=$found[0]
 $record=[pscustomobject]@{Computer=$env:COMPUTERNAME;SequenceNumber=$point.SequenceNumber;Description=$point.Description;CreationTime=[string]$point.CreationTime}
 $record | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Directory 'restore-point.json') -Encoding UTF8 -ErrorAction Stop
 Write-Host "Verified restore point: $($point.SequenceNumber)"
}
function Test-ControlRestorePointRecord {
 param($Record,$Point)
 return ($null -ne $Point -and $Record.Computer -eq $env:COMPUTERNAME -and $Record.Description -cmatch '^Windows AI Control [0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$' -and $Record.Description -ceq $Point.Description -and $Record.SequenceNumber -eq $Point.SequenceNumber -and $Record.CreationTime -ceq [string]$Point.CreationTime)
}
function Get-VerifiedControlRestorePoint {
 param([Parameter(Mandatory)][string]$RecordPath)
 $record=Get-Content -LiteralPath $RecordPath -Raw -ErrorAction Stop | ConvertFrom-Json
 $points=@(Get-ControlRestorePoints | Where-Object {$_.SequenceNumber -eq $record.SequenceNumber})
 if($points.Count -ne 1 -or !(Test-ControlRestorePointRecord $record $points[0])){throw 'Original restore point missing or identity mismatch; rollback aborted'}
 return $record
}
function Remove-ControlRestorePoint {
 param([Parameter(Mandatory)][string]$RecordPath)
 $record=Get-Content -LiteralPath $RecordPath -Raw -ErrorAction Stop | ConvertFrom-Json
 $points=@(Get-ControlRestorePoints | Where-Object {$_.SequenceNumber -eq $record.SequenceNumber})
 if($points.Count -ne 1 -or !(Test-ControlRestorePointRecord $record $points[0])){throw 'Restore point ownership or identity could not be established'}
 if(-not ('WindowsAIControl.RestoreNative' -as [type])){
 Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
namespace WindowsAIControl {
 public static class RestoreNative {
  [DllImport("srclient.dll", ExactSpelling=true)]
  public static extern uint SRRemoveRestorePoint(uint sequence);
 }
}
'@
 }
 $result=[WindowsAIControl.RestoreNative]::SRRemoveRestorePoint([uint32]$points[0].SequenceNumber)
 if($result -ne 0){throw "Restore point deletion failed: Windows error $result"}
 if(@(Get-ControlRestorePoints | Where-Object {$_.SequenceNumber -eq $record.SequenceNumber}).Count){throw 'Deletion could not be verified'}
 Write-Host 'Restore point deleted; registry backup retained.'
}
Export-ModuleMember -Function Get-ControlRestorePoints,New-ControlRestorePoint,Test-ControlRestorePointRecord,Get-VerifiedControlRestorePoint,Remove-ControlRestorePoint

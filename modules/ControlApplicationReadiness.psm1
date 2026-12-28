# Read-only readiness diagnostics; never an authorization boundary.
function Get-ControlApplicationReadiness {
 [CmdletBinding()]
 param([Parameter(Mandatory)][string]$RequestJson)
 Import-Module (Join-Path $PSScriptRoot 'ControlApplicationPlan.psm1') -Force
 $plan=New-ControlApplicationPlan $RequestJson (Join-Path $PSScriptRoot '../config/ai-policies.json')
 $edition='Unknown';$build=0;$ubr=0
 try {
  $os=Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction Stop
  $edition=[string]$os.EditionID;$build=[int]$os.CurrentBuildNumber;$ubr=[int]$os.UBR
 } catch {}
 $restoreState='Unavailable'
 try {
  Import-Module (Join-Path $PSScriptRoot 'SystemRestore.psm1') -Force
  $points=@(Get-ControlRestorePoints)
  $restoreState=if($points.Count){'ExistingPointsRequireVerification'}else{'NoRestorePoints'}
 } catch {}
 $rows=@(foreach($policy in $plan.Policies){
  $reasons=@('Effective policy enforcement has not been certified','Trusted privileged helper unavailable',
   'A fresh or explicitly approved verified restore point is required')
  if($edition -notin @('Professional','ProfessionalEducation','ProfessionalWorkstation','Enterprise','Education','IoTEnterprise')){$reasons+='Windows edition not established as supported'}
  if($build -lt 22621){$reasons+='Windows build below initial screening floor'}
  $package=if($policy.Id -eq 'NotepadAI'){'Microsoft.WindowsNotepad'}else{'Microsoft.Paint'}
  $version=$null
  try {
   $apps=@(Get-AppxPackage -Name $package -ErrorAction Stop | Where-Object Name -eq $package)
   if($apps.Count -eq 1){$version=[string]$apps[0].Version}
  } catch {}
  if(!$version){$reasons+='Application version unavailable'}
  elseif($policy.Id -eq 'NotepadAI' -and [version]$version -lt [version]'11.2503.16.0'){$reasons+='Notepad below documented minimum'}
  if($policy.Id -ne 'NotepadAI'){
   if(($build -in @(22621,22631) -and $ubr -lt 4870) -or ($build -eq 26100 -and $ubr -lt 3360)){
    $reasons+='Windows update level is below the documented Paint policy floor'
   }
   $reasons+='Paint version applicability not established'
  }
  $observation='Unknown';$actual=$null
  try {
   $subkey=$policy.Target.Substring(6)
   $base=[Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine,[Microsoft.Win32.RegistryView]::Registry64)
   try {
    $key=$base.OpenSubKey($subkey,$false)
    if($null -eq $key){$observation='Absent'}else{
     try {
      if($policy.Name -notin $key.GetValueNames()){$observation='Absent'}
      elseif($key.GetValueKind($policy.Name) -ne [Microsoft.Win32.RegistryValueKind]::DWord){$observation='WrongType'}
      else{$actual=$key.GetValue($policy.Name);$observation=if($actual -eq $policy.Value){'Matches'}else{'Differs'}}
     }finally{$key.Dispose()}
    }
   }finally{$base.Dispose()}
  }catch{}
  [pscustomobject]@{Id=$policy.Id;AppVersion=$version;Expected=$policy.Value;Observed=$actual;RegistryStatus=$observation;WriteAllowed=$false;Blockers=$reasons}
 })
 [pscustomobject]@{Schema=1;Status='Blocked';WriteAllowed=$false;Edition=$edition;Build=$build;UBR=$ubr;
  RestorePointStatus=$restoreState;Policies=$rows}
}
Export-ModuleMember -Function Get-ControlApplicationReadiness

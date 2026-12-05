function New-ControlApplicationPlan {
 [CmdletBinding()]
 param([Parameter(Mandatory)][string]$RequestJson,[Parameter(Mandatory)][string]$CataloguePath)
 if($RequestJson.Length -gt 8192){throw 'Request too large'}
 $request=ConvertFrom-Json -InputObject $RequestJson -ErrorAction Stop
 if($request -isnot [pscustomobject]){throw 'Expected request object'}
 $names=@($request.PSObject.Properties.Name)
 if($names.Count -ne 3 -or @($names|Where-Object {$_ -cnotin @('Schema','Action','PolicyIds')}).Count){throw 'Unexpected request fields'}
 if(($request.Schema -isnot [int] -and $request.Schema -isnot [long]) -or $request.Schema -ne 1 -or $request.Action -cne 'Preview'){throw 'Only schema 1 Preview is supported'}
 if($request.PolicyIds -isnot [array] -or !$request.PolicyIds.Count -or $request.PolicyIds.Count -gt 4){throw 'Invalid selection'}
 $allowed=@('NotepadAI','PaintCreator','PaintCocreator','PaintGenerativeFill')
 foreach($id in $request.PolicyIds){if($id -isnot [string] -or $id -cnotin $allowed){throw 'Policy outside prototype scope'}}
 if(@($request.PolicyIds|Sort-Object -Unique).Count -ne $request.PolicyIds.Count){throw 'Duplicate policy selection'}
 Import-Module (Join-Path $PSScriptRoot 'PolicyCatalog.psm1') -Force
 $catalogue=@(Get-ControlPolicy $CataloguePath)
 $rows=@(foreach($id in $request.PolicyIds){
  $policy=@($catalogue|Where-Object Id -ceq $id)
  if($policy.Count -ne 1 -or $policy[0].Review -or $policy[0].Path -notlike 'HKLM:*'){throw 'Invalid candidate mapping'}
  [pscustomobject]@{Id=$id;Scope='Machine';Target=$policy[0].Path;Name=$policy[0].Name;Value=$policy[0].Value;Compatibility=$policy[0].Compatibility;WriteAllowed=$false}
 })
 [pscustomobject]@{Schema=1;Status='PreviewOnly';WriteAllowed=$false;Policies=$rows}
}
Export-ModuleMember -Function New-ControlApplicationPlan

#Requires -Version 5.1
[CmdletBinding()]
param([string]$TemplateDirectory=(Join-Path $env:SystemRoot 'PolicyDefinitions'))
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot '../modules/PolicyCatalog.psm1') -Force
$catalog=@(Get-ControlPolicy (Join-Path $PSScriptRoot '../config/ai-policies.json'))
$index=@{}
$warnings=@()
$settings=New-Object System.Xml.XmlReaderSettings
$settings.DtdProcessing=[System.Xml.DtdProcessing]::Prohibit
$settings.XmlResolver=$null
$settings.MaxCharactersInDocument=20000000
foreach($file in Get-ChildItem -LiteralPath $TemplateDirectory -Filter '*.admx' -File){
 if($file.Attributes -band [IO.FileAttributes]::ReparsePoint){$warnings+="Skipped link: $($file.Name)";continue}
 $reader=$null
 try{
 $reader=[System.Xml.XmlReader]::Create($file.FullName,$settings)
 $doc=New-Object System.Xml.XmlDocument
 $doc.XmlResolver=$null
 $doc.Load($reader)
 foreach($policy in $doc.SelectNodes("/*[local-name()='policyDefinitions']/*[local-name()='policies']/*[local-name()='policy']")){
 foreach($node in @($policy)+@($policy.SelectNodes("./*[local-name()='elements']/*"))){
 $name=$node.GetAttribute('valueName')
 if(!$name){continue}
 $key=$node.GetAttribute('key')
 if(!$key){$key=$policy.GetAttribute('key')}
 $id="$key|$name"
 $values=@($node.SelectNodes("./*[local-name()='enabledValue' or local-name()='disabledValue' or local-name()='trueValue' or local-name()='falseValue']/* | ./*[local-name()='item']/*[local-name()='value']/*")|ForEach-Object {
 [pscustomobject]@{Kind=$_.LocalName;Value=$_.GetAttribute('value');Context=$_.ParentNode.LocalName}
 })
 $record=[pscustomobject]@{File=$file.Name;Policy=$policy.GetAttribute('name');Scope=$policy.GetAttribute('class');Element=$node.LocalName;Values=$values}
 if(!$index.ContainsKey($id)){$index[$id]=@()}
 $index[$id]+=$record
 }
 }
 }catch{$warnings+="Could not inspect $($file.Name): $_"}finally{if($reader){$reader.Dispose()}}
}
$rows=foreach($p in $catalog){
 $scope=if($p.Path -like 'HKLM:*'){'Machine'}else{'User'}
 $key=$p.Path -replace '^HK(LM|CU):\\',''
 $matches=@($index["$key|$($p.Name)"]|Where-Object {$_ -and $_.Scope -in @($scope,'Both')})
 $status=if(!$matches.Count){'Not found'}elseif($matches.Count -gt 1){'Multiple definitions - review'}elseif(@($matches[0].Values|Where-Object {$_.Kind -eq 'decimal' -and $_.Value -eq [string]$p.Value}).Count){'Explicit decimal target found - review semantics'}else{'Key and name found - review target'}
 [pscustomobject]@{Id=$p.Id;Path=$p.Path;Name=$p.Name;Target=$p.Value;Status=$status;Definitions=$matches}
}
[pscustomobject]@{TemplateDirectory=$TemplateDirectory;Warnings=$warnings;Policies=@($rows);Limitation='Template evidence only; not enforcement or authorization to mutate.'}

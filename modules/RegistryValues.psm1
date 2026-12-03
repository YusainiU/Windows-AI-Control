function Convert-SavedRegistryValue($entry){
 if(!$entry.Exists){return}
 switch($entry.Kind){
 'DWord'{if($entry.Value -isnot [int] -and $entry.Value -isnot [long]){throw 'Invalid DWord value'}; [int]$entry.Value}
 'QWord'{if($entry.Value -isnot [int] -and $entry.Value -isnot [long]){throw 'Invalid QWord value'}; [long]$entry.Value}
 'Binary'{if($entry.Value -isnot [array] -or @($entry.Value|Where-Object {($_ -isnot [int] -and $_ -isnot [long]) -or $_ -lt 0 -or $_ -gt 255}).Count){throw 'Invalid Binary value'}; ,([byte[]]$entry.Value)}
 'MultiString'{if($entry.Value -isnot [array] -or @($entry.Value|Where-Object {$_ -isnot [string]}).Count){throw 'Invalid MultiString value'}; ,([string[]]$entry.Value)}
 {$_ -in @('String','ExpandString')}{if($entry.Value -isnot [string]){throw 'Invalid string value'}; [string]$entry.Value}
 default{throw 'Unsupported registry type'}
 }
}
Export-ModuleMember -Function Convert-SavedRegistryValue

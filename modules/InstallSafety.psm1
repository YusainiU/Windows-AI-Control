function Assert-ControlTree {
 param([Parameter(Mandatory)][string]$Path)
 $item=Get-Item -LiteralPath $Path -Force -ErrorAction Stop
 if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refusing reparse point: $Path"}
 if($item.PSIsContainer){
 foreach($child in (Get-ChildItem -LiteralPath $Path -Force -ErrorAction Stop)){
 Assert-ControlTree -Path $child.FullName
 }
 }
}
function Assert-ControlAncestors {
 param([Parameter(Mandatory)][string]$Path)
 $current=[IO.Path]::GetFullPath($Path)
 while($current){
 $item=Get-Item -LiteralPath $current -Force -ErrorAction Stop
 if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refusing redirected ancestor: $current"}
 $parent=[IO.Directory]::GetParent($current)
 if(!$parent){break}
 $current=$parent.FullName
 }
}
Export-ModuleMember -Function Assert-ControlTree,Assert-ControlAncestors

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
Export-ModuleMember -Function Assert-ControlTree

$path=Join-Path (Split-Path $PSScriptRoot -Parent) 'windows-ai-control.ps1'
$tokens=$null; $errors=$null
[System.Management.Automation.Language.Parser]::ParseFile($path,[ref]$tokens,[ref]$errors)|Out-Null
if($errors.Count){$errors|Format-List;exit 1}
Write-Host 'Parser passed';exit 0

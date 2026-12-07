#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('NotepadAI','PaintCreator','PaintCocreator','PaintGenerativeFill')]
    [string[]]$PolicyId
)
$ErrorActionPreference = 'Stop'
if ($PolicyId.Count -lt 1 -or $PolicyId.Count -gt 4 -or
    @($PolicyId | Select-Object -Unique).Count -ne $PolicyId.Count) {
    throw 'Select one to four distinct policies.'
}
$root = Split-Path $PSScriptRoot -Parent
$helper = Join-Path $root 'security\SecurityContract\bin\Release\net10.0-windows\SecurityContract.exe'
$packagedNative=Join-Path $root 'native-preview\SecurityContract.exe'
if(Test-Path -LiteralPath $packagedNative -PathType Leaf){$helper=$packagedNative}
if (-not (Test-Path -LiteralPath $helper -PathType Leaf)) {
    throw 'Build the native helper in Release configuration first.'
}
# This development bridge must never run elevated or be used as an authorization source.
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try {
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Run this development preview from a non-elevated terminal.'
    }
} finally { $identity.Dispose() }
$request = @{ Schema = 1; Action = 'Preview'; PolicyIds = @($PolicyId) } | ConvertTo-Json -Compress
$info = New-Object System.Diagnostics.ProcessStartInfo
$info.FileName = $helper
$info.Arguments = '--plan'
$info.WorkingDirectory = Split-Path $helper -Parent
$info.UseShellExecute = $false
$info.CreateNoWindow = $true
$info.RedirectStandardInput = $true
$info.RedirectStandardOutput = $true
$info.RedirectStandardError = $true
$process = New-Object System.Diagnostics.Process
$process.StartInfo = $info
try {
    if (-not $process.Start()) { throw 'Unable to start helper.' }
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    $process.StandardInput.Write($request)
    $process.StandardInput.Close()
    if (-not $process.WaitForExit(15000)) { throw 'Helper timed out.' }
    if (-not $stdout.Wait(2000) -or -not $stderr.Wait(2000)) { throw 'Helper output timed out.' }
    if ($process.ExitCode -ne 0 -or $stdout.Result.Length -gt 32768) { throw 'Helper rejected preview.' }
    $result = $stdout.Result | ConvertFrom-Json
    if ($result.Schema -ne 1 -or $result.Status -cne 'PreviewOnly' -or
        $result.WriteAllowed -isnot [bool] -or $result.WriteAllowed -or
        @($result.Rows).Count -ne $PolicyId.Count) { throw 'Invalid helper response.' }
    for ($i = 0; $i -lt $PolicyId.Count; $i++) {
        $row = $result.Rows[$i]
        if ($row.PolicyId -cne $PolicyId[$i] -or $row.Desired -ne 1 -or
            $row.Status -cnotin @('NoChange','WouldSet','WouldCreate','Blocked')) {
            throw 'Unexpected helper row.'
        }
    }
    $result
} finally {
    try { if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(2000) } } catch {}
    $process.Dispose()
}

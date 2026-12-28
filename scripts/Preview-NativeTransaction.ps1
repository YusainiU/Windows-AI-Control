#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('NotepadAI','PaintCreator','PaintCocreator','PaintGenerativeFill')]
    [string[]]$PolicyId
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/NativeOperationResults.psm1') -Force
$request = New-ControlNativeRequest -Action Preview -PolicyId $PolicyId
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
    $process.StandardInput.Write(($request | ConvertTo-Json -Compress))
    $process.StandardInput.Close()
    if (-not $process.WaitForExit(15000)) { throw 'Helper timed out.' }
    if (-not $stdout.Wait(2000) -or -not $stderr.Wait(2000)) { throw 'Helper output timed out.' }
    if ($process.ExitCode -ne 0 -or $stdout.Result.Length -gt 32768) { throw 'Helper rejected preview.' }
    $result = $stdout.Result | ConvertFrom-Json
    $null = ConvertTo-ControlNativeResult -Result $result -Request $request
    if (@($result.Rows | Where-Object { $_.Desired -ne 1 }).Count) { throw 'Unexpected helper target.' }
    $result
} finally {
    try { if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(2000) } } catch {}
    $process.Dispose()
}

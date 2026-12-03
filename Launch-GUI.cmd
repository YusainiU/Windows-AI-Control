@echo off
setlocal
set "WAC_GUI=%~dp0Windows-AI-Control-GUI.ps1"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -Command "Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe') -Verb RunAs -ArgumentList ('-NoProfile -STA -WindowStyle Hidden -File ' + [char]34 + $env:WAC_GUI + [char]34)"

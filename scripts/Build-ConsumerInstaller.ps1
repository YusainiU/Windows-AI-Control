#Requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Compiler,[Parameter(Mandatory=$true)][string]$OutputDirectory,[Parameter(Mandatory=$true)][ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$ExpectedCompilerSHA256,
 [Parameter(Mandatory=$true)][ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$ExpectedCommit)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Import-Module (Join-Path $root 'modules/InstallSafety.psm1') -Force
$compilerPath=(Resolve-Path -LiteralPath $Compiler).ProviderPath
if([IO.Path]::GetFileName($compilerPath) -ne 'ISCC.exe'){throw 'Select a reviewed Inno Setup compiler (ISCC.exe).'}
Assert-ControlAncestors $compilerPath
$signature=Get-AuthenticodeSignature -LiteralPath $compilerPath
if($signature.Status -ne 'Valid'){throw 'Compiler signature is not valid.'}
if($signature.SignerCertificate.GetNameInfo('SimpleName',$false) -cne 'Pyrsys B.V.'){throw 'Unexpected Inno Setup publisher.'}
if((Get-FileHash -LiteralPath $compilerPath -Algorithm SHA256).Hash -ne $ExpectedCompilerSHA256){throw 'Compiler hash does not match reviewed compiler.'}
Write-Host "Compiler signer: $($signature.SignerCertificate.Subject)"
$dirty=@(& git -C $root status --porcelain --untracked-files=normal)
if($LASTEXITCODE -ne 0 -or $dirty.Count){throw 'Use a clean reviewed checkout.'}
$commit=& git -C $root rev-parse HEAD
if($LASTEXITCODE -ne 0 -or $commit -ne $ExpectedCommit){throw 'Checkout does not match the expected commit.'}
$out=[IO.Path]::GetFullPath($OutputDirectory)
Assert-ControlAncestors ([IO.Path]::GetDirectoryName($out))
if(Test-Path -LiteralPath $out){throw 'Choose a new output directory.'}
& (Join-Path $root 'tests/Run-Tests.ps1')
$version=(Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+-beta\.\d+$'){throw 'Invalid beta version'}
$fileVersion=$version.Replace('-beta.','.')
$definition=Get-Content -LiteralPath (Join-Path $root 'installer/Windows-AI-Control.iss') -Raw
if($definition -notmatch ('(?m)^AppVersion='+[regex]::Escape($version)+'\r?$')){throw 'Installer version mismatch'}
if($definition -notmatch ('(?m)^VersionInfoVersion='+[regex]::Escape($fileVersion)+'\r?$')){throw 'Installer file version mismatch'}
New-Item -ItemType Directory -Path $out|Out-Null
$stage=Join-Path $out 'source'
$archive=Join-Path $out 'source.zip'
& git -C $root archive --format=zip "--output=$archive" $commit
if($LASTEXITCODE -ne 0){throw 'Source archive failed'}
Expand-Archive -LiteralPath $archive -DestinationPath $stage
$native=Join-Path $stage 'native-preview'
& dotnet publish (Join-Path $stage 'security/SecurityContract') -c Release -r win-x64 --self-contained true -p:ConsumerPreview=true "-p:Version=$version" "-p:FileVersion=$fileVersion" -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o $native
if($LASTEXITCODE -ne 0){throw 'Native preview publish failed'}
Assert-ControlTree $native
$helper=Join-Path $native 'SecurityContract.exe'
if(!(Test-Path -LiteralPath $helper -PathType Leaf)){throw 'Published helper missing'}
$request='{"Schema":1,"Action":"Preview","PolicyIds":["NotepadAI","PaintCreator","PaintCocreator","PaintGenerativeFill"]}'
$preview=$request | & $helper --plan | ConvertFrom-Json
if($LASTEXITCODE -ne 0 -or $preview.Status -cne 'PreviewOnly' -or
   $preview.WriteAllowed -isnot [bool] -or $preview.WriteAllowed -or @($preview.Rows).Count -ne 4){
 throw 'Packaged preview failed its read-only contract.'
}
foreach($mode in @('--self-test','--registry-fixture-test','--protected-storage-test','--installation-readiness','--apply','--rollback','--development-ready','--development-request','--development-verify-pipe')){
 & $helper $mode
 if($LASTEXITCODE -ne 2){throw "Unexpected packaged native command behavior for $mode"}
}
& $helper --preview-pipe-fixture 'a709c36a69a24d49b3b7c8fd9b20039c' "$PID"
if($LASTEXITCODE -ne 2){throw 'The packaged native preview exposed its development pipe.'}
$nativeHash=(Get-FileHash -LiteralPath $helper -Algorithm SHA256).Hash
Assert-ControlTree $stage
& $compilerPath "/O$out" (Join-Path $stage 'installer/Windows-AI-Control.iss') |
 Tee-Object -Variable compilerLog | Out-Host
if($LASTEXITCODE -ne 0){throw 'Installer compilation failed.'}
$compilerBanner=[regex]::Match(($compilerLog -join "`n"),'(?m)^Compiler engine version: Inno Setup (\S+)')
if(!$compilerBanner.Success){throw 'Compiler did not report its engine version.'}
$file=Join-Path $out 'Windows-AI-Control-Setup.exe'
foreach($binary in @($file,$helper)){
 $versionInfo=(Get-Item -LiteralPath $binary).VersionInfo
 if($versionInfo.FileVersion.Trim() -cne $fileVersion -or $versionInfo.ProductVersion.Trim() -cne $version){
  throw "Version mismatch in $binary"
 }
}
$installerSigning=(Get-AuthenticodeSignature -LiteralPath $file).Status.ToString()
$previewSigning=(Get-AuthenticodeSignature -LiteralPath $helper).Status.ToString()
if($installerSigning -ne 'NotSigned' -or $previewSigning -ne 'NotSigned'){throw 'Unexpected signing status for the unsigned review build.'}
$hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  Windows-AI-Control-Setup.exe"|Set-Content -LiteralPath (Join-Path $out 'Windows-AI-Control-Setup.sha256') -Encoding ASCII
$metadata=[pscustomobject]@{Version=$version;Commit=$commit;Installer='Windows-AI-Control-Setup.exe';SHA256=$hash;InstallerSignature=$installerSigning;NativePreviewSignature=$previewSigning;NativePreviewSHA256=$nativeHash;NativePreviewRuntime='win-x64';DotNetSdk=(& dotnet --version);CompilerVersion=$compilerBanner.Groups[1].Value;CompilerSHA256=$ExpectedCompilerSHA256}
$metadata|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $out 'build-metadata.json') -Encoding UTF8
$metadata

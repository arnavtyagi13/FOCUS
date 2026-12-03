param([string]$AppPath='Focus Desktop.exe',[string]$Label='current')
$ErrorActionPreference='Stop'
if($Label -notmatch '^[a-zA-Z0-9-]+$'){throw 'Use a simple benchmark label.'}
if(Get-Process -Name 'Focus Desktop' -ErrorAction SilentlyContinue){throw 'Close the normal Focus home before running the private home measurement.'}
$root=Split-Path -Parent $PSScriptRoot
$output=Join-Path $root '.test-output\home-fixture'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:exe /reference:System.Web.Extensions.dll "/out:$output\HomeDesktopTest.exe" "$root\tests\fixtures\GuardDesktopTest.cs" "$root\tests\fixtures\AllowlistDesktopTest.cs"
if($LASTEXITCODE -ne 0){throw 'Home test fixture failed to compile.'}
$app=(Resolve-Path -LiteralPath $AppPath).Path
& "$output\HomeDesktopTest.exe" $app $app (Join-Path $output $Label) home
if($LASTEXITCODE -ne 0){throw 'Private home measurement failed.'}

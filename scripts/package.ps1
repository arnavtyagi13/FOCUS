param([string]$AppRoot)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$binaryRoot = if($AppRoot){[IO.Path]::GetFullPath($AppRoot)}else{$root}
$stage = Join-Path $root ('.test-output\release-' + [Guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Path (Join-Path $stage 'dist'),(Join-Path $stage 'scripts'),(Join-Path $stage 'docs') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $binaryRoot 'Focus Desktop.exe') -Destination $stage -Force
    foreach ($name in @('README.md','GETTING_STARTED.md','CONTRIBUTING.md','AGENTS.md','agent.md','Setup.cmd','Recover.cmd','Uninstall.cmd')) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage -Force }
    foreach ($name in @('setup.ps1','uninstall.ps1','backup-data.ps1')) { Copy-Item -LiteralPath (Join-Path $root "scripts\$name") -Destination (Join-Path $stage 'scripts') -Force }
    foreach ($name in @('architecture.md','validation.md','ui-review.md','performance.md','data-storage.md')) { Copy-Item -LiteralPath (Join-Path $root "docs\$name") -Destination (Join-Path $stage 'docs') -Force }
    Copy-Item -LiteralPath (Join-Path $binaryRoot 'dist\FocusHost.exe') -Destination (Join-Path $stage 'dist') -Force
    Copy-Item -LiteralPath (Join-Path $binaryRoot 'dist\extension') -Destination (Join-Path $stage 'dist') -Recurse -Force
    $version = (Get-Content -LiteralPath (Join-Path $stage 'dist\extension\manifest.json') -Raw | ConvertFrom-Json).version
    if ($version -notmatch '^\d+(\.\d+){1,3}$') { throw 'Invalid extension release version.' }
    $archive = Join-Path $root "dist\Focus-Windows-$version-preview.zip"
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive -Force
    $size = (Get-ChildItem -LiteralPath $stage -File -Recurse | Measure-Object -Property Length -Sum).Sum
    Write-Host "Distributed files: $size bytes (excluding existing .NET Framework/browser)."
    Get-Item -LiteralPath $archive | Select-Object FullName,Length
} finally {
    $temporaryRoot = [IO.Path]::GetFullPath((Join-Path $root '.test-output'))
    if ([IO.Path]::GetDirectoryName($stage) -ne $temporaryRoot -or [IO.Path]::GetFileName($stage) -notmatch '^release-[a-f0-9]{32}$') { throw 'Refusing to clean an unexpected release directory.' }
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}

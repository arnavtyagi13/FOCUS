param([string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'FocusStudy'), [string]$Destination)
$ErrorActionPreference = 'Stop'
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
if (-not (Test-Path -LiteralPath $dataRoot -PathType Container)) { throw 'No Focus data directory was found.' }
if (-not $Destination) { $Destination = Join-Path (Split-Path -Parent $PSScriptRoot) ('.test-output\data-backup-' + [Guid]::NewGuid().ToString('N')) }
$destinationRoot = [IO.Path]::GetFullPath($Destination)
if (Test-Path -LiteralPath $destinationRoot) { throw 'Choose a new backup directory; existing backups are never overwritten.' }
$sha = [Security.Cryptography.SHA256]::Create()
try { $tag = ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($dataRoot)))).Replace('-','').Substring(0,24) } finally { $sha.Dispose() }
$mutex = New-Object Threading.Mutex($false, ('Local\FocusBrowser-' + $tag + '-v7-state'))
$held = $false
try {
    try { $held = $mutex.WaitOne(5000) } catch [Threading.AbandonedMutexException] { $held = $true }
    if (-not $held) { throw 'Focus data is busy. No backup was taken.' }
    New-Item -ItemType Directory -Path $destinationRoot | Out-Null
    $manifest = @()
    foreach ($file in Get-ChildItem -LiteralPath $dataRoot -Filter '*.json' -File) {
        $copy = Join-Path $destinationRoot $file.Name
        Copy-Item -LiteralPath $file.FullName -Destination $copy
        $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        if ($hash -ne (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash) { throw 'Backup checksum mismatch. Do not use this incomplete backup.' }
        $manifest += @{ file=$file.Name; bytes=$file.Length; sha256=$hash }
    }
    ConvertTo-Json -InputObject $manifest | Set-Content -LiteralPath (Join-Path $destinationRoot 'backup-manifest.json') -Encoding UTF8
    Write-Host "Verified data backup: $destinationRoot"
} finally {
    if ($held) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}

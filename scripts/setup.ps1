param([string]$ExtensionId)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$executable = Join-Path $root 'dist\FocusHost.exe'
if (-not (Test-Path -LiteralPath $executable)) { throw 'Run Build.cmd first.' }
if (-not $ExtensionId) {
    $publicKey = (Get-Content -LiteralPath (Join-Path $root 'dist\extension\manifest.json') -Raw | ConvertFrom-Json).key
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { $hashBytes = $sha.ComputeHash([Convert]::FromBase64String($publicKey)) } finally { $sha.Dispose() }
    $ExtensionId = -join ($hashBytes[0..15] | ForEach-Object { [char](97 + ($_ -shr 4)); [char](97 + ($_ -band 15)) })
}
if ($ExtensionId -cnotmatch '^[a-p]{32}$') { throw 'Invalid extension ID. Copy it from your browser Extensions page.' }
$manifestPath = Join-Path $root 'dist\com.focus.study.json'
$origins = @()
if (Test-Path -LiteralPath $manifestPath) { $origins = @((Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json).allowed_origins) }
$origins = @($origins + "chrome-extension://$ExtensionId/" | Select-Object -Unique)
$manifestJson = @{name='com.focus.study';description='Focus Windows study companion';path=$executable;type='stdio';allowed_origins=$origins} | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText($manifestPath, $manifestJson, (New-Object System.Text.UTF8Encoding($false)))
foreach ($browser in @('Google\Chrome','Microsoft\Edge')) {
    $key = "HKCU:\Software\$browser\NativeMessagingHosts\com.focus.study"
    New-Item -Path $key -Force | Out-Null
    Set-Item -LiteralPath $key -Value $manifestPath
}
Write-Host 'Registered for this Windows user in Chrome and Edge. Open Focus Desktop.exe and choose Connect browser.'

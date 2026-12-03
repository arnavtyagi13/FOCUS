$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\FocusHost.exe'
if (Test-Path -LiteralPath $exe) { Start-Process -FilePath $exe -ArgumentList '--recover' -WindowStyle Hidden -Wait }
$expected = Join-Path $root 'dist\com.focus.study.json'
foreach ($browser in @('Google\Chrome','Microsoft\Edge')) {
    $key = "HKCU:\Software\$browser\NativeMessagingHosts\com.focus.study"
    if (Test-Path -LiteralPath $key) {
        $registered = (Get-Item -LiteralPath $key).GetValue('')
        if ($registered -eq $expected) { Remove-Item -LiteralPath $key }
    }
}
$shortcutPath = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Focus.lnk'
if (Test-Path -LiteralPath $shortcutPath) {
    $shellObject = New-Object -ComObject WScript.Shell
    $shortcutObject = $shellObject.CreateShortcut($shortcutPath)
    if ($shortcutObject.TargetPath -in @((Join-Path $root 'Focus.exe'),(Join-Path $root 'Focus Desktop.exe'))) { Remove-Item -LiteralPath $shortcutPath }
    [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($shortcutObject)
    [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($shellObject)
}
$launcherConfig = Join-Path $root '.focus-launch.json'
if (Test-Path -LiteralPath $launcherConfig) { Remove-Item -LiteralPath $launcherConfig }
Write-Host 'Helper unregistered. Remove the extension separately in each browser. Your session records have not been deleted.'

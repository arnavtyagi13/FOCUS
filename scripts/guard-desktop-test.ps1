param([string]$HelperPath = '.\dist\FocusHost.exe', [switch]$Allowlist, [switch]$Shortcuts)
$ErrorActionPreference = 'Stop'
$env:FOCUS_STUDY_WORKSPACE='1' # This script launches only disposable private-desktop targets.
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root '.test-output\private-desktop'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll "/out:$output\chrome.exe" "$root\tests\fixtures\BrowserWindow.cs"
if ($LASTEXITCODE -ne 0) { throw 'Disposable browser fixture failed to compile.' }
& $compiler /nologo /target:exe /reference:System.Web.Extensions.dll "/out:$output\GuardDesktopTest.exe" "$root\tests\fixtures\GuardDesktopTest.cs" "$root\tests\fixtures\AllowlistDesktopTest.cs"
if ($LASTEXITCODE -ne 0) { throw 'Private desktop test failed to compile.' }
if($Shortcuts){
    & "$output\GuardDesktopTest.exe" (Resolve-Path -LiteralPath $HelperPath).Path "$output\chrome.exe" "$output\shortcut-state" shortcuts
}elseif($Allowlist){
    Copy-Item -LiteralPath "$output\chrome.exe" -Destination "$output\StudyEditor.exe" -Force
    & "$output\GuardDesktopTest.exe" (Resolve-Path -LiteralPath $HelperPath).Path "$output\StudyEditor.exe" "$output\allowlist-state" allowlist
}else{
    & "$output\GuardDesktopTest.exe" (Resolve-Path -LiteralPath $HelperPath).Path "$output\chrome.exe" "$output\state"
}
if ($LASTEXITCODE -ne 0) { throw 'Private desktop guard checks failed.' }

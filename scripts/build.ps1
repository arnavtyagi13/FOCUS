param([string]$OutputRoot)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$appRoot = if ($OutputRoot) { [IO.Path]::GetFullPath($OutputRoot) } else { $root }
New-Item -ItemType Directory -Path $appRoot -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $compiler)) { throw 'The .NET Framework compiler is missing. Install .NET Framework 4.8 or build on another Windows PC.' }
$output = Join-Path $appRoot 'dist'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$lectureSources = @("$root\native\LocalJsonStore.cs","$root\native\StudyData.cs","$root\native\StudySchema.cs","$root\native\FocusStyle.cs","$root\native\LecturePolicy.cs","$root\native\LectureTarget.cs","$root\native\LectureShortcutFilter.cs","$root\native\LectureGuard.cs","$root\native\EmergencyBudget.cs","$root\native\LectureBridge.cs","$root\native\DesktopResources.cs","$root\native\AllowlistSession.cs","$root\native\AllowlistGuard.cs","$root\native\StudyWorkspace.cs")
& $compiler /nologo /optimize+ /target:winexe /main:FocusHost /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$output\FocusHost.exe" "$root\native\FocusHost.cs" @lectureSources
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& $compiler /nologo /optimize+ /target:winexe /main:FocusLauncher /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/resource:$root\assets\sanctuary-study.png,Focus.Sanctuary.png" "/out:$appRoot\Focus Desktop.exe" "$root\native\StudyArtwork.cs" "$root\native\StudyPages.cs" "$root\native\FocusLauncher.cs" "$root\native\BrowserSetup.cs" "$root\native\AllowlistHome.cs" "$root\native\FocusHost.cs" @lectureSources
if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed.' }
Copy-Item -LiteralPath "$root\extension" -Destination $output -Recurse -Force
Get-Item -LiteralPath "$output\FocusHost.exe" | Select-Object Name,Length
Write-Host 'Built. Open Focus Desktop.exe, choose the apps/pages to allow, minutes and an exit level. Browser pages need the one-time helper connection.'

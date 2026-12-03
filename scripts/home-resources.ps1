param([string]$AppPath='.\Focus Desktop.exe',[string]$OutputPath='.test-output\home-resources.json')
$ErrorActionPreference='Stop'
$taskAppPath=[IO.Path]::GetFullPath($AppPath)
$taskProcess=Get-Process -Name 'Focus Desktop' | Where-Object {$_.Path -eq $taskAppPath} | Select-Object -First 1
if(!$taskProcess){throw 'Open the app first, without starting a session.'}
$taskProcess.Refresh();$taskCpu=$taskProcess.TotalProcessorTime.TotalSeconds
$taskClock=[Diagnostics.Stopwatch]::StartNew();$taskSamples=@()
while($taskClock.Elapsed.TotalSeconds -lt 15){
    Start-Sleep -Seconds 3;$taskProcess.Refresh()
    $taskSamples+=@{workingSet=$taskProcess.WorkingSet64;privateBytes=$taskProcess.PrivateMemorySize64}
}
$taskResult=@{wallSeconds=$taskClock.Elapsed.TotalSeconds;cpuPercentOfOneCore=100*($taskProcess.TotalProcessorTime.TotalSeconds-$taskCpu)/$taskClock.Elapsed.TotalSeconds;averageWorkingSetBytes=($taskSamples.workingSet | Measure-Object -Average).Average;averagePrivateBytes=($taskSamples.privateBytes | Measure-Object -Average).Average;scope='One visible native home window, idle, no session. Excludes browser, native bridge and active guard; short sample, not a full study-session benchmark.'}
$taskResult | ConvertTo-Json | Set-Content -LiteralPath $OutputPath -Encoding utf8
$taskResult | ConvertTo-Json -Compress

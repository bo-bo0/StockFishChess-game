param(
    [Parameter(Mandatory=$true)][string]$UnityEditor,
    [ValidateSet('EditMode','PlayMode','Windows','Android','VerifyPlugins','ConfigurePlugins')][string]$Action = 'EditMode'
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$validation = Join-Path $project 'Build/Stockfish/UnityValidation'
New-Item -ItemType Directory -Force $validation | Out-Null
foreach ($directory in @('Assets','Packages','ProjectSettings')) {
    Copy-Item -LiteralPath (Join-Path $project $directory) -Destination $validation -Recurse -Force
}
$results = Join-Path $project 'Build/Stockfish/test-results'
New-Item -ItemType Directory -Force $results | Out-Null
$arguments = @('-batchmode','-nographics','-projectPath',$validation,'-logFile',"$results/unity-$Action.log")
if ($Action -in @('EditMode','PlayMode')) {
    $arguments += @('-runTests','-testPlatform',$Action,'-testResults',"$results/unity-$Action.xml")
}
else {
    $method = if ($Action -eq 'VerifyPlugins') { 'VerifyPlugins' } else { $Action }
    $arguments += @('-executeMethod',"StockFishChess.Stockfish.Editor.StockfishBuild.$method",'-quit')
    if ($Action -eq 'Android') { $arguments += @('-buildTarget','Android') }
    elseif ($Action -eq 'Windows') { $arguments += @('-buildTarget','Win64') }
}
$quotedArguments = @($arguments | ForEach-Object { '"' + $_.Replace('"','\"') + '"' })
$process = Start-Process -FilePath $UnityEditor -ArgumentList $quotedArguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Unity $Action failed ($($process.ExitCode)). See $results/unity-$Action.log" }
if ($Action -in @('EditMode','PlayMode')) {
    if (!(Test-Path "$results/unity-$Action.xml")) { throw 'Unity did not produce test results.' }
    [xml]$report = Get-Content "$results/unity-$Action.xml"
    if ($report.'test-run'.result -ne 'Passed') { throw "Unity tests did not pass: $($report.'test-run'.result)" }
}
Write-Host "Unity $Action completed. Evidence: $results"

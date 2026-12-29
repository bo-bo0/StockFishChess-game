param([string]$Player, [switch]$NoScreenshots)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (!$Player) { $Player = Join-Path $project 'Build/Chess/UnityValidation/Build/Chess/WindowsPlayer/StockfishChess.exe' }
$executable = (Resolve-Path -LiteralPath $Player).Path
foreach ($view in @(@('portrait',1000,1600), @('landscape',1440,900))) {
    $capture = Join-Path $project ('Build/Chess/test-results/' + $view[0])
    New-Item -ItemType Directory -Force $capture | Out-Null
    $arguments = @('-batchmode','-screen-fullscreen','0','-screen-width',$view[1],'-screen-height',$view[2],'-chessSelfTest','-logFile',('"' + $capture + '/player.log"'))
    if ($NoScreenshots) { $arguments += '-nographics' }
    else { $arguments += @('-chessScreenshot','-chessCaptureDir',('"' + $capture + '"')) }
    $process = Start-Process -FilePath $executable -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    $log = Get-Content -LiteralPath (Join-Path $capture 'player.log') -Raw
    if ($process.ExitCode -ne 0 -or !$log.Contains('CHESS_PLAYER_TEST_PASSED') -or $log -match '(?m)^.*Exception:|CHESS_PLAYER_TEST_FAILED') {
        throw "Chess $($view[0]) player verification failed. See $capture/player.log"
    }
    if (!$NoScreenshots) {
        foreach ($name in @('menu','gameplay','promotion','result')) {
            if (!(Test-Path -LiteralPath (Join-Path $capture "$name.png"))) { throw "Missing $name capture." }
        }
    }
    Write-Host "PASS $($view[0]) standalone runtime. Evidence: $capture"
}

<#
play-test.ps1 - build the Windows player and let it play itself (-gametest): movement, stop accuracy, walls, dodge
i-frames, hits, hit-stop, knockback, combos, enemy AI, stagger, leap, elite, boss phases, loot, breakables, 40-enemy fps.
Prints the [test] lines + RESULT. Date: 2026-12-02 · Background: owner wants physics/mechanics proven in the real game.
  .\tools\play-test.ps1            -> arena + player build + run (screenshots in docs\images\play)
  .\tools\play-test.ps1 -NoBuild   -> run the last build
  .\tools\play-test.ps1 -Play      -> start the game normally (windowed) for a person to play
#>
param([switch]$NoBuild, [switch]$Play, [int]$Timeout = 300)
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$J = Join-Path $env:USERPROFILE 'gtO'
if (-not (Test-Path $J)) { New-Item -ItemType Junction -Path $J -Target (Join-Path $Root 'src\game') | Out-Null }
$Exe = Join-Path $J 'Build\Windows\typeO.exe'   # run via the short junction path (long paths broke level0 loading)
$env:GAME_ROOT = $Root
if (-not $NoBuild -and -not $Play) {
    & (Join-Path $PSScriptRoot 'unity.ps1') -Method TypeO.EditorTools.ArenaBuilder.BuildBatch | Select-Object -Last 3
    if ($LASTEXITCODE -ne 0) { "RESULT fail (arena build)"; exit 1 }
    & (Join-Path $PSScriptRoot 'unity.ps1') -Method TypeO.EditorTools.ArenaBuilder.BuildPlayerBatch | Select-Object -Last 3
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $Exe)) { "RESULT fail (player build)"; exit 1 }
}
if ($Play) { Start-Process $Exe -ArgumentList '-screen-fullscreen 0 -screen-width 1600 -screen-height 900'; "started $Exe"; return }
$log = Join-Path $env:LOCALAPPDATA 'typeO\logs\play-test.log'
$p = Start-Process $Exe -ArgumentList "-gametest -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile `"$log`"" -PassThru
$null = $p.Handle
if (-not $p.WaitForExit($Timeout * 1000)) { $p.Kill(); "TIMEOUT after $Timeout s" }
$lines = Get-Content $log
$lines | Where-Object { $_ -match '^\[test\]' }
$lines | Select-String -Pattern '(Exception).*' | Where-Object { $_.Line -notmatch 'Licens|d3d12' } | Select-Object -First 6 | ForEach-Object { "EXC " + $_.Line }
if (-not ($lines -match '\[test\] RESULT pass')) { exit 1 }

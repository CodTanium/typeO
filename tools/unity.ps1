<#
unity.ps1 - run the Unity editor in batch mode on src\game and print only a short summary.
Date: 2026-12-02 · Background: copied from Games/3d (proven); the project path is too long for Windows (260 chars inside
Library\PackageCache), so Unity always opens it through the junction %USERPROFILE%\gtO.

  .\tools\unity.ps1                                                    -> import + compile only (RESULT ok|fail)
  .\tools\unity.ps1 -Method TypeO.EditorTools.ArenaBuilder.BuildBatch  -> build the arena scene + navmesh
  .\tools\unity.ps1 -Method TypeO.EditorTools.ArenaBuilder.BuildPlayerBatch -> Windows player (src\game\Build\Windows)
Log: %LOCALAPPDATA%\typeO\logs\unity-last.log
#>
param([string]$Method = '', [string]$Extra = '', [string]$Tag = '[game]', [int]$Timeout = 3600)
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$Proj = Join-Path $env:USERPROFILE 'gtO'
if (-not (Test-Path $Proj)) { New-Item -ItemType Junction -Path $Proj -Target (Join-Path $Root 'src\game') | Out-Null }
$env:GAME_ROOT = $Root
$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe'
$Log = Join-Path $env:LOCALAPPDATA 'typeO\logs\unity-last.log'
New-Item -ItemType Directory -Force (Split-Path $Log) | Out-Null
$a = "-batchmode -projectPath `"$Proj`" -logFile `"$Log`" -stackTraceLogType None"
if ($Method) { $a += " -executeMethod $Method" } else { $a += ' -quit' }
if ($Extra) { $a += " $Extra" }
$t = Get-Date
$p = Start-Process $Unity -ArgumentList $a -PassThru -NoNewWindow
$null = $p.Handle
if (-not $p.WaitForExit($Timeout * 1000)) { $p.Kill(); "RESULT fail (timeout ${Timeout}s)"; exit 1 }
if ($Method) { Copy-Item $Log (Join-Path (Split-Path $Log) ("unity-" + ($Method -split '\.')[-1] + ".log")) -Force }   # keep each step's log (the player build used to overwrite the world build's)
$lines = Get-Content $Log
if ($lines -match 'No valid Unity Editor license') { "RESULT fail (no Unity license: Unity Hub > Preferences > Licenses > Add > Personal)"; exit 1 }
$errs = $lines | Select-String -Pattern 'error CS\d+' | ForEach-Object { ($_.Line -replace '^.*?(Assets[\\/])', '$1').Trim() } | Sort-Object -Unique
$tagged = $lines | Where-Object { $_.Contains($Tag) } | Select-Object -Unique
$exc = $lines | Select-String -Pattern '^(\w+Exception|.*Exception:)' | Select-Object -First 5 | ForEach-Object { $_.Line }
$tagged | ForEach-Object { $_ }
$errs | Select-Object -First 20 | ForEach-Object { "ERR $_" }
$exc | ForEach-Object { "EXC $_" }
$sec = [int]((Get-Date) - $t).TotalSeconds
if ($errs -or $p.ExitCode -ne 0) { "RESULT fail (exit $($p.ExitCode), $($errs.Count) compile errors, ${sec}s) log: $Log"; exit 1 }
"RESULT ok (${sec}s)"
exit 0   # explicit: callers check $LASTEXITCODE, which otherwise keeps a stale value

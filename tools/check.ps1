<#
check.ps1 - the fast local check, no Unity editor or license needed (seconds):
  1. core rule tests (tests/CoreTests, pure C#)   2. compile of ALL game C# against the Unity 6.3 DLLs (tests/UnityCompile)
Date: 2026-12-02 · Background: the Unity license was not active on day 1; this proves rules + compile offline.
  .\tools\check.ps1   -> prints failures only + one RESULT line
#>
$ErrorActionPreference = 'Continue'
$Root = Split-Path $PSScriptRoot -Parent
$core = dotnet run --project (Join-Path $Root 'tests\CoreTests') -v q 2>&1 | Out-String
$coreLine = ($core -split "`n" | Where-Object { $_ -match '^RESULT' }) -join ''
$core -split "`n" | Where-Object { $_ -match 'FAIL|error' } | ForEach-Object { $_.Trim() }
$build = dotnet build (Join-Path $Root 'tests\UnityCompile') -v q -nologo 2>&1 | Out-String
$errs = $build -split "`n" | Where-Object { $_ -match 'error CS|warning CS' } | ForEach-Object { ($_ -replace '^.*?Assets[\\/]Game[\\/]', '' -replace '\[C:.*$', '').Trim() } | Sort-Object -Unique
$errs | ForEach-Object { "COMPILE $_" }
$ok = $coreLine -match 'pass' -and $build -match 'Build succeeded' -and -not ($errs -match 'error')
"core: $($coreLine.Trim())"
"unity compile: $(if ($build -match 'Build succeeded') { 'ok' } else { 'fail' }) ($(@($errs).Count) messages)"
"RESULT $(if ($ok) { 'pass' } else { 'fail' })"
if (-not $ok) { exit 1 }

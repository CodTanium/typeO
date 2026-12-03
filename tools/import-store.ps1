<#
import-store.ps1 - the owner's free Unity Asset Store packages into typeO (art only, no code).
Date: 2026-12-03 - Background: the owner added free packs in the Asset Store (monsters, trees, weapons, VFX, music);
Unity keeps them as .unitypackage in %APPDATA%\Unity\Asset Store-5.x. tools\UnpackStore (C#) unpacks the art into
%LOCALAPPDATA%\game3d\asset-cache\store\<pack>, then this copies it to src\game\Assets\ThirdParty\Store\<pack>.
Licence: Unity Asset Store EULA (free use in games, no redistribution) -> never in git; logged in work\ASSETS.md.
Skipped on purpose: 3D/2D Game Kit (sample projects, overwrite settings), LLM for Unity (a tool, not art).
  .\tools\import-store.ps1          -> unpack (once) + copy
  .\tools\import-store.ps1 -List    -> which packages are found
#>
param([switch]$List)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$storeDirs = "$env:APPDATA\Unity\Asset Store-5.x", "$env:LOCALAPPDATA\Unity\Asset Store-5.x"
$cache = Join-Path $env:LOCALAPPDATA 'game3d\asset-cache\store'
$dst = Join-Path $root 'src\game\Assets\ThirdParty\Store'
$skip = 'Game Kit|LLM for Unity'
$pkgs = foreach ($d in $storeDirs) { if (Test-Path $d) { Get-ChildItem $d -Recurse -Filter *.unitypackage | Where-Object { $_.BaseName -notmatch $skip } } }
if ($List) { $pkgs | ForEach-Object { "{0,8:N1} MB  {1}" -f ($_.Length / 1MB), $_.BaseName }; return }
function Slug($s) { (($s.ToLower() -replace '[^a-z0-9]', '-') -replace '-+', '-').Trim('-') }
$todo = @($pkgs | Where-Object { -not (Test-Path (Join-Path $cache (Slug $_.BaseName))) } | ForEach-Object FullName)
if ($todo.Count) { dotnet run --project (Join-Path $PSScriptRoot 'UnpackStore') -c Release -- @todo }
$n = 0; $mb = 0
foreach ($p in $pkgs) {
    $src = Join-Path $cache (Slug $p.BaseName); if (-not (Test-Path $src)) { continue }
    if ($p.BaseName -match 'Music') { continue }   # 950 MB: import-audio.ps1 takes only the tracks the game plays
    $to = Join-Path $dst (Slug $p.BaseName)
    if (Test-Path $to) { continue }
    New-Item -ItemType Directory -Force $to | Out-Null
    # packs that ship one copy per render pipeline: only the URP one (Book Head Monster = 3 x 320 MB)
    $skipRp = (Get-ChildItem $src -Recurse -Directory | Where-Object { $_.Name -eq 'URP' }).Count -gt 0
    Get-ChildItem $src -Recurse -File | Where-Object { -not ($skipRp -and $_.FullName -match '\\(HDRP|Built-in|BuiltIn|Standard)\\') } | ForEach-Object {
        $t = Join-Path $to $_.FullName.Substring($src.Length + 1)
        New-Item -ItemType Directory -Force (Split-Path $t) | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $t -Force
    }
    $n++; $mb += (Get-ChildItem $to -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
}
"RESULT ok: $(@($pkgs).Count) store packages, $n newly copied ($([int]$mb) MB) -> $dst"



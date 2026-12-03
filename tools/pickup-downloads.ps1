<#
pickup-downloads.ps1 - unpack the manual itch.io zips from Downloads into the asset cache (G5 real characters).
Date: 2026-12-03 · Background: itch.io free downloads can't be scripted (the file step needs a browser session), so the
owner clicks "Download" and this script finds the zips in %USERPROFILE%\Downloads and unzips them where get-assets expects.
  .\tools\pickup-downloads.ps1          # unpack what is there
  .\tools\pickup-downloads.ps1 -Wait    # keep checking every 10 s until both packs are found (max 30 min)
#>
param([switch]$Wait)
$ErrorActionPreference = 'Stop'
$dl = Join-Path $env:USERPROFILE 'Downloads'
$cache = Join-Path $env:LOCALAPPDATA 'game3d\asset-cache\models'
# zip name pattern -> cache folder
$packs = [ordered]@{
    'Universal*Base*Character*' = 'quaternius-universal-base-characters'
    '*Outfit*'                  = 'quaternius-outfits-fantasy'
    'Medieval Village MegaKit*' = 'quaternius-medieval-village-megakit'
    'Bestiary*Dungeon Monsters*' = 'quaternius-bestiary-dungeon-monsters'
}
$end = (Get-Date).AddMinutes(30)
do {
    $left = 0
    foreach ($p in $packs.Keys) {
        $dst = Join-Path $cache $packs[$p]
        if ((Test-Path $dst) -and (Get-ChildItem $dst -Recurse -File | Select-Object -First 1)) { "OK      $($packs[$p]) (already unpacked)"; continue }
        $zip = Get-ChildItem $dl -Filter "$p.zip" -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (-not $zip) { "WAITING $($packs[$p]) (no zip like '$p.zip' in Downloads)"; $left++; continue }
        try { Expand-Archive -LiteralPath $zip.FullName -DestinationPath $dst -Force; "UNPACKED $($zip.Name) -> $dst" }
        catch { "WAITING $($packs[$p]) ($($zip.Name) still downloading?)"; $left++ }
    }
    if ($Wait -and $left -gt 0) { Start-Sleep 10 }
} while ($Wait -and $left -gt 0 -and (Get-Date) -lt $end)
if ($left -eq 0) { "RESULT ok: all $($packs.Count) itch packs in $cache" } else { "RESULT waiting: $left pack(s) missing" }

<#
import-assets.ps1 - copy a curated dark-fantasy set from the shared asset cache into src\game\Assets\ThirdParty\<pack>\,
so the packs appear in the Unity editor for map building (drag into the scene). Unity imports them on the next open.
Date: 2026-12-02 · Background: owner wants to design maps in the editor; the full cache (10+ GB) would make Unity slow,
so only packs that fit typeO's dark look are copied. Per pack: FBX first (else glTF/GLB, else OBJ) + its textures; .blend never.

  .\tools\import-assets.ps1          -> copy (skips files already there)
  .\tools\import-assets.ps1 -List    -> show what would be copied
#>
param([switch]$List)
$ErrorActionPreference = 'Stop'
$Cache = Join-Path $env:LOCALAPPDATA 'game3d\asset-cache'
$Dst = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\game\Assets\ThirdParty'

$Packs = @(
    'models/kaykit-dungeon-1.0', 'models/kenney-modular-dungeon-kit', 'models/kenney-graveyard-kit', 'models/kenney-castle-kit',
    'models/quaternius-ultimate-modular-ruins', 'models/quaternius-fantasy-props', 'models/quaternius-modular-medieval',
    'models/quaternius-knight', 'models/quaternius-ultimate-monsters', 'models/quaternius-animated-zombie',
    'models/quaternius-animated-monster-pack', 'models/quaternius-animation-library-1', 'models/quaternius-animation-library-2',
    'models/quaternius-stylized-nature', 'models/quaternius-medieval-village', 'models/kenney-fantasy-town-kit', 'models/kenney-nature-kit',
    # owner's itch downloads 2026-12-03 (tools\pickup-downloads.ps1): real characters, outfits, village kit, bestiary
    'models/quaternius-universal-base-characters', 'models/quaternius-outfits-fantasy', 'models/quaternius-medieval-village-megakit', 'models/quaternius-bestiary-dungeon-monsters'
)
# realistic Poly Haven props that fit a ruined dark-fantasy world
$phWords = 'barrel|crate|box|rock|boulder|stone|tree|stump|log|root|branch|lantern|shrub|pine|fir_|cliff|fire_pit|ladder|bucket|axe|street_lamp|rooibos|iceplant|candle|chest|bench|table|chair|stool|shelf|statue|skull|bone|cart|wagon|pot|jug|bucket|vase|well|fence|bush|fern|grass|moss|plant|anvil|sword|axe|shield|book|chandelier|torch'
$Packs += Get-ChildItem (Join-Path $Cache 'models') -Directory -Filter 'polyhaven-*' | Where-Object { $_.Name -match $phWords } | ForEach-Object { "models/$($_.Name)" }
# PBR materials for ground/walls (stone, mud, snow, moss, bricks, planks)
$Packs += Get-ChildItem (Join-Path $Cache 'textures') -Directory -Filter 'ambientcg-*' | Where-Object { $_.Name -match 'Rock|Ground|Gravel|Bricks|Planks|Moss|PavingStones|Snow|Mud|Bark|Stone|Cobblestone|Marble|Plaster|Grass|Leaves|Sand|RoofingTiles006|RoofingTiles013A|Wood066' } | ForEach-Object { "textures/$($_.Name)" }

$img = '.png', '.jpg', '.jpeg', '.tga'
$n = 0; $skip = 0; $packCount = 0; $locked = 0; $miss = @(); $mb = 0
foreach ($p in $Packs) {
    $src = Join-Path $Cache $p
    if (-not (Test-Path -LiteralPath $src)) { $miss += $p; continue }
    $all = Get-ChildItem -LiteralPath $src -Recurse -File | Where-Object { $_.FullName -notmatch 'Unreal|Godot' }   # engine duplicates
    $models = $all | Where-Object { $_.Extension -eq '.fbx' }
    if (-not $models) { $models = $all | Where-Object { $_.Extension -in '.glb', '.gltf', '.bin' } }
    if (-not $models) { $models = $all | Where-Object { $_.Extension -in '.obj', '.mtl' } }
    $files = @($models) + @($all | Where-Object { $img -contains $_.Extension.ToLower() -and $_.Name -notmatch 'preview|thumb|screenshot|_PREVIEW' -and $_.Length -lt 40MB })
    $files = $files | Where-Object { $_ -ne $null }
    if ($List) { "LIST {0,-55} {1,5} files {2,7:N0} MB" -f $p, @($files).Count, (($files | Measure-Object Length -Sum).Sum / 1MB); continue }
    $packCount++
    $name = Split-Path $p -Leaf
    foreach ($f in $files) {
        $rel = $f.FullName.Substring($src.Length).TrimStart('\')
        $t = Join-Path (Join-Path $Dst $name) $rel
        if ($t.Length -gt 240) { $t = Join-Path (Join-Path $Dst $name) $f.Name }   # Windows path limit
        if (Test-Path -LiteralPath $t) { $skip++; continue }
        New-Item -ItemType Directory -Force (Split-Path $t) | Out-Null
        try { Copy-Item -LiteralPath $f.FullName -Destination $t -ErrorAction Stop; $n++; $mb += $f.Length / 1MB } catch { $locked++ }   # still being downloaded: next run
    }
}
if ($List) { return }
"locked (skipped) $locked`npacks $packCount   copied $n files ($([int]$mb) MB)   already there $skip   missing $($miss.Count)"
$miss | Select-Object -First 10 | ForEach-Object { "MISS $_" }


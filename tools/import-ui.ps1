<#
import-ui.ps1 - HUD icons + font into the game (graphics pass G6b).
Date: 2026-12-03 · Background: the skill bar showed only text; icons come from game-icons.net (CC BY 3.0: credit
"Lorc, Delapouite, Felbrigg - game-icons.net" is shown in the pause menu) and the Cinzel font (SIL Open Font Licence).
Downloads into %LOCALAPPDATA%\game3d\asset-cache\ui if missing, copies the few files the game uses into
src\game\Assets\Game\Resources\UI (Icons\<ability id>.png, Fonts\Cinzel.ttf). Change the table below to swap an icon.
  .\tools\import-ui.ps1
#>
$ErrorActionPreference = 'Stop'
$ua = @{ 'User-Agent' = 'Mozilla/5.0' }
$cache = Join-Path $env:LOCALAPPDATA 'game3d\asset-cache\ui'
$dst = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\game\Assets\Game\Resources\UI'
New-Item -ItemType Directory -Force $cache, "$dst\Icons", "$dst\Fonts" | Out-Null
$icons = Join-Path $cache 'game-icons'
if (-not (Test-Path $icons)) {
    Invoke-WebRequest 'https://game-icons.net/archives/png/zip/ffffff/transparent/game-icons.net.png.zip' -OutFile "$cache\game-icons.zip" -UseBasicParsing -Headers $ua
    Expand-Archive "$cache\game-icons.zip" $icons -Force
}
$font = Join-Path $cache 'Cinzel.ttf'
if (-not (Test-Path $font)) { Invoke-WebRequest 'https://github.com/google/fonts/raw/main/ofl/cinzel/Cinzel%5Bwght%5D.ttf' -OutFile $font -UseBasicParsing -Headers $ua }

# game id -> game-icons.net file name (author folder is found automatically)
$map = [ordered]@{ cleave = 'axe-swing'; sunder = 'earth-crack'; leap = 'jump-across'; shout = 'shouting'; potion = 'health-potion'; dodge = 'dodge';
                   inventory = 'knapsack'; skills = 'skills'; quest = 'scroll-unfurled';
                   # inventory paper doll (2026-12-03): one icon per equipment slot + gold + panel emblem (Lorc / Delapouite)
                   slot_weapon = 'broadsword'; slot_helm = 'closed-barbute'; slot_chest = 'breastplate'; slot_gloves = 'gauntlet'; slot_legs = 'leg-armor';
                   slot_boots = 'leather-boot'; slot_amulet = 'gem-pendant'; slot_ring = 'diamond-ring'; coins = 'two-coins'; emblem = 'crossed-swords' }
$n = 0
foreach ($k in $map.Keys) {
    $f = Get-ChildItem $icons -Recurse -Filter "$($map[$k]).png" | Select-Object -First 1
    if (-not $f) { "MISSING icon $($map[$k]) for $k"; continue }
    Copy-Item $f.FullName (Join-Path $dst "Icons\$k.png") -Force; $n++
}
Copy-Item $font (Join-Path $dst 'Fonts\Cinzel.ttf') -Force
"RESULT ok: $n icons + Cinzel font -> $dst"

<#
import-audio.ps1 - copy CC0 Kenney sounds from the asset cache into Assets/Game/Resources/Audio/<event>/ (one folder per game
sound event; the game picks a random clip per play). Date: 2026-12-02 · Background: combat feel needs sound (guide 8.8, 21.3).
  .\tools\import-audio.ps1        -> copy (skips existing)
Change the table to re-map events; Runtime/Sfx.cs plays them by folder name.
#>
$ErrorActionPreference = 'Stop'
$Cache = Join-Path $env:LOCALAPPDATA 'game3d\asset-cache\audio'
$Dst = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\game\Assets\Game\Resources\Audio'
# event        pack                       file pattern
$Map = @(
    @('swing',      'kenney-rpg-audio',        'knifeSlice*|drawKnife*'),
    @('hit_light',  'kenney-impact-sounds',    'impactPunch_medium_*'),
    @('hit_heavy',  'kenney-impact-sounds',    'impactPunch_heavy_*|impactPlate_heavy_*'),
    @('hit_player', 'kenney-impact-sounds',    'impactSoft_heavy_*'),
    @('break_wood', 'kenney-impact-sounds',    'impactWood_heavy_*|impactPlank_medium_*'),
    @('explode',    'kenney-impact-sounds',    'impactMining_*'),
    @('footstep',   'kenney-impact-sounds',    'footstep_concrete_*'),
    @('loot',       'kenney-rpg-audio',        'handleCoins*'),
    @('potion',     'kenney-interface-sounds', 'glass_00[1-3]*'),
    @('boss_phase', 'kenney-impact-sounds',    'impactBell_heavy_*'),
    @('key',        'kenney-interface-sounds', 'confirmation_*'),
    @('ui',         'kenney-interface-sounds', 'click_00[1-3]*'),
    @('amb_forest',    'oga-forest-ambience',      'Forest_Ambience.mp3'),
    @('amb_wind',      'oga-birds-and-wind-ambient-birds-wind-and-synth', 'Birds and Wind - Ambient_0.ogg'),
    @('amb_rain',      'oga-rain-loopable',        '3.ogg'),
    @('music_village', 'oga-medieval-the-old-tower-inn', 'The_Old_Tower_Inn.mp3'),
    @('music_battle',  'oga-heartfelt-battle-loopable-fantasy-stringspianohorn', 'heartfelt-battle_loop.ogg'),
    @('music_dungeon', 'oga-shakkar', 'Shakkar.ogg'),
    # owner's Asset Store RPG Music Pack Starter Pack II (2026-12-03, tools\import-store.ps1 unpacks it): more tracks per mood
    @('music_battle',  '..\store\rpg-music-pack-starter-pack-ii', 'War_of_Exploding_Mountains_V1_Loop.wav'),
    @('music_village', '..\store\rpg-music-pack-starter-pack-ii', 'Guitar_Folk_Music_V2_NoGuitar_Loop.wav|Sapphires_V2_Light_Loop.wav'),
    @('music_wild',    '..\store\rpg-music-pack-starter-pack-ii', 'Beyond_Hills_and_Dreams_V2_Ambience_Loop.wav|Venturing_V4_SlowTempo_Loop.wav')
)
$n = 0; $skip = 0
foreach ($m in $Map) {
    $src = Join-Path $Cache $m[1]
    $pats = $m[2] -split '\|'
    $files = Get-ChildItem $src -Recurse -File -Include *.ogg,*.mp3,*.wav | Where-Object { $f = $_.Name; ($pats | Where-Object { $f -like "$_" }).Count -gt 0 }
    $to = Join-Path $Dst $m[0]; New-Item -ItemType Directory -Force $to | Out-Null
    foreach ($f in $files) { $t = Join-Path $to $f.Name; if (Test-Path $t) { $skip++; continue }; Copy-Item $f.FullName $t; $n++ }
}
"audio: copied $n, already there $skip -> $Dst"
Get-ChildItem $Dst -Directory | ForEach-Object { "  {0,-11} {1} clips" -f $_.Name, (Get-ChildItem $_.FullName -File).Count }

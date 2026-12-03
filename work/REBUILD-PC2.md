# Rebuild typeO on PC2
**What:** how to get the full game back on PC2 from the small skeleton in git (code, docs, tools, lists; ~1.4 MB). **Where:** work/REBUILD-PC2.md.
**Why small:** the assets (~2 GB used, ~9 GB cache), Unity's Library and builds are re-downloaded or rebuilt, never uploaded.

## Needs
- Unity 6.3 LTS **6000.3.29f1** (Unity Hub) with a free Personal license, .NET 10 SDK, Windows PowerShell 5.1.

## Steps (about 30-60 min, mostly downloads and the first Unity import)
| # | Do | Result |
|---|---|---|
| 1 | `.\tools\get-assets.ps1 -Manifest` | downloads the 18 direct packs (CC0) into `%LOCALAPPDATA%\game3d\asset-cache`, lists 8 manual ones |
| 2 | For each `MANUAL` line: open the link, download the zip, unzip into the folder it names | all 26 packs present (run step 1 again: "manual 0") |
| 3 | `.\tools\get-assets.ps1 -Max 120` | the Poly Haven / ambientCG library (big, ~35 GB): needed for the realistic look (rocks, plants, grounds, roof tiles). Without it the world falls back to low-poly and still works |
| 3b | Owner packs (2026-12-03). **itch.io** (free, click Download): Universal Base Characters, Modular Character Outfits – Fantasy, Medieval Village MegaKit, Bestiary – Dungeon Monsters Kit → leave the zips in Downloads, run `.\tools\pickup-downloads.ps1`. **Unity Asset Store** (sign in, "Add to My Assets", then download them once in Unity's Package Manager > My Assets): the monster, tree, sword, music and terrain packs listed in [ASSETS.md](ASSETS.md) under "store" | real bodies for hero/villagers/enemies, MegaKit village houses, 13+ store monsters, regional trees, swords, music |
| 4 | `.\tools\import-assets.ps1`, `.\tools\import-store.ps1`, `.\tools\import-audio.ps1`, `.\tools\import-ui.ps1` | packs (store art via tools\UnpackStore, scripts skipped, textures capped at 1024), sounds, HUD icons + font copied into the Unity project |
| 5 | `.\tools\check.ps1` | core tests + compile: `RESULT pass` |
| 6 | `.\tools\unity.ps1` | first Unity import (several minutes) |
| 7 | `$env:TYPEO_RESET_WORLD='1'; .\tools\play-test.ps1` | builds rigs, arena, dungeon, the open world and the game; plays itself: `RESULT pass` |
| 8 | `.\tools\play-test.ps1 -Play` | play |

## What is in git and what is not
| In git (skeleton) | Not in git (rebuilt) |
|---|---|
| `src/game/Assets/Game/**` (code, data, materials, Map01), `Packages/manifest.json`, `ProjectSettings/` | `src/game/Library`, `Temp`, `Logs`, `Build`, `UserSettings`, `*.csproj` (Unity makes them) |
| `tools/` (all scripts, `assets-manifest.csv`), `tests/` sources, `docs/`, `work/`, `CLAUDE.md`, `README.md` | `Assets/ThirdParty` (step 4), `Assets/Game/Generated`, `Resources/Characters`, `Resources/Audio` (step 7/4), `Maps/World*` (step 7), `tests/*/bin`, `obj` |

Note: if you edited `Maps/World.unity` by hand on PC1, commit it too (then skip `TYPEO_RESET_WORLD` in step 7).

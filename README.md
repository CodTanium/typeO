<div align="center">

<img src="docs/images/banner.svg" width="100%" alt="typeO">

**A dark isometric action RPG: weighty melee, a big open world, monster packs and dungeons.**

![version](https://img.shields.io/badge/version-0.1.0-22d3ee?style=for-the-badge)
![status](https://img.shields.io/badge/status-pre--alpha%20demo-f43f5e?style=for-the-badge)
![engine](https://img.shields.io/badge/Unity-6.3%20LTS%20URP-0b1020?style=for-the-badge&logo=unity)

### [⬇ Download the demo (Windows setup.exe)](../../releases/latest)

</div>

---

## Play the demo
1. Open **[Releases](../../releases/latest)** and download `typeO-setup-0.1.0.exe`.
2. Run it. It installs for your user only (no admin needed) and adds a desktop shortcut.
   Windows SmartScreen may warn because the file is not signed: **More info > Run anyway**.
3. Uninstall any time from *Windows Settings > Apps* or the Start menu entry "Uninstall typeO".

**Needs:** Windows 10/11, 64-bit, a DirectX 11/12 graphics card, about 1.5 GB free disk.

| Key | Action |
|---|---|
| Left mouse | move / attack (hold = combo) |
| Right mouse | Sunder (costs Fury) |
| 1 / 2 | Leap Strike / Iron Shout |
| Space | dodge |
| Q | potion |
| I / K | inventory / skills |
| Mouse wheel | zoom |
| Esc | menu (volume, UI size, zoom, weather) |

## What is in it
| | Feature | Status |
|---|---|---|
| ⚔️ | Melee combat: combos, hit-stop, knockback, stagger, dodge with i-frames, Fury skills | playable |
| 🗺️ | Open world (2 x 2 km): village, 4 regions with their own weather, 14 camps, 46 landmarks, 70 roaming monster packs | playable |
| 👹 | 25 enemy kinds, elites with affixes, a boss | playable |
| 🏰 | Generated dungeon with key, ambush and treasure rooms | playable |
| 🎒 | Loot, inventory with paper doll, skill tree, save / load | playable |
| 🎨 | Graphics | work in progress (look pass running) |

## Tech
Unity 6.3 LTS (URP), C#. Pure game rules live in `src/game/Assets/Game/Core` and are tested without Unity (`tests/CoreTests`); every mechanic is also checked by a game test that plays the real build (`tools/play-test.ps1`, ~100 checks).

```mermaid
flowchart LR
    Core[Core rules<br/>pure C#, tested] --> Runtime[Runtime<br/>Unity behaviour]
    Runtime --> Build[Windows build]
    Editor[Editor builders<br/>world, rigs, dungeon] --> Build
    Build --> Setup[setup.exe]
```

## Build it yourself
Third-party art is not in this repository (it is downloaded again; some store packs may not be redistributed raw).
See [work/REBUILD-PC2.md](work/REBUILD-PC2.md). Short version:
`tools\get-assets.ps1` → `tools\import-assets.ps1` + `import-store.ps1` + `import-audio.ps1` + `import-ui.ps1` → `tools\play-test.ps1` → `tools\make-setup.ps1`.

## Credits
Free assets by Quaternius, Poly Haven, ambientCG, Kenney, KayKit, OpenGameArt artists (CC0), icons by Lorc, Delapouite and Felbrigg ([game-icons.net](https://game-icons.net), CC BY 3.0), the Cinzel font (SIL OFL), and Unity Asset Store packs used under the Asset Store EULA. Full list: [work/CREDITS.md](work/CREDITS.md), [work/ASSETS.md](work/ASSETS.md).

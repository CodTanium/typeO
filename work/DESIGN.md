# Design: typeO (own IP)
**What:** guide.txt translated into our own world, so we keep every mechanic but copy no names, lore or art. **Where:** work/DESIGN.md. Working names; the owner can rename anything.
**Rule:** Diablo IV is the feel target only. Never use its names (Sanctuary, Lilith, Helltide, Spiritborn, Paragon, ...), story, UI art, maps or music.

## Mapping guide.txt -> typeO
| guide.txt | typeO (working name) | Notes |
|---|---|---|
| Sanctuary, between Heaven and Hell | **Vaelmor**, a world between the **Hollow Choir** (cold, cruel order) and the **Underpyre** (burning hunger) | same moral greyness |
| Fractured Peaks | **Frostreach** | snow, monasteries, mines |
| Scosglen | **Gloamwood** | old forest, stone circles (**first region**) |
| Dry Steppes / Kehjistan | **Ashen Reach** / **Sarhal Wastes** | arid war land / old desert cities |
| Hawezar | **Sunken Mire** | swamp, poison |
| Nahantu / Skovos | **Verdant Maw** / **Isles of Ostra** | later |
| Classes (8) | **Warden** (heavy melee, first), Grovecaller, Bonewright, Shade, Arcanist, Glaivedancer, Lightsworn, Pyrebound | each own resource |
| Paragon board | **Ascendancy Web** | endgame nodes |
| Helltide / Legion / Pit / Nightmare dungeons | **Pyrefall** / **Host Assault** / **The Well** / **Dread Vaults** | endgame, phase 10 |
| Rarity | Common, Magic, Rare, Legendary, Unique, Relic | colours: grey, blue, yellow, orange, gold, red |

## First class: Warden (heavy melee)
| Slot | Skill | Mechanic |
|---|---|---|
| Basic | Cleave | arc hit, generates 8 Fury |
| Core | Sunder | heavy overhead, 30 Fury, big stagger + knockback |
| Mobility | Leap Strike | jump to point, AoE land, 8 s cooldown |
| Defensive | Iron Shout | 40% damage reduction 4 s, 20 s cooldown |
| Always | Dodge roll | i-frames 0.25 s, 1.2 s cooldown |

## Combat feel rules (guide Part 8 + 29)
- Every attack = wind-up, active frames, recovery; input is buffered 0.2 s, so combos never drop.
- Impact = hit-stop (60–120 ms by weight), camera shake, knockback by force/mass, stagger when poise breaks.
- Movement: acceleration and turn rate (not instant), 8 directions or click-to-move, stops exactly.
- Enemies: Idle, Patrol, Detect, Chase, Attack, Retreat (ranged keep distance), Stagger, Dead; group token so max 3 attack at once.
- Elites: random affixes (Swift, Brutal, Warded, Molten trail, Summoner, Vampiric); boss: 3 phases, telegraphed ground decals.

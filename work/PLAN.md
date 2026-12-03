# Plan: typeO
**What:** the living plan for typeO, a dark isometric 3D action RPG (own IP; Diablo-style feel as the target only). **Where:** work/PLAN.md. Update on every status change.
**Source:** [../../guide.txt](../../guide.txt) (the owner's 32-part spec) · design in our own names: [DESIGN.md](DESIGN.md) · assets: [ASSETS.md](ASSETS.md) · store list: [store-wishlist.md](store-wishlist.md) · Claude tools: [CLAUDE-TOOLS.md](CLAUDE-TOOLS.md)

## Owner decisions (2026-12-02)
| Question | Answer |
|---|---|
| Engine | Unity 6.3 LTS (6000.3.29f1), URP |
| Folder | `isometric2dGame/typeO` (Unity project in `src/game`, opened via junction `%USERPROFILE%\gtO`) |
| Map editor | the Unity scene editor + ProBuilder + Polybrush + Terrain |
| Downloads | free CC0 / free-commercial assets, up to ~25 GB, each with source + licence |
| Packages | Cinemachine, AI Navigation, Input System, ProBuilder, Polybrush, Test Framework |
| Claude tools | list only ([CLAUDE-TOOLS.md](CLAUDE-TOOLS.md)), install nothing |
| Git | no commits until the owner asks |
| Priority | physics and mechanics first; graphics can change later |

## Blocker
- [x] ~~Unity license not active~~ solved 2026-12-02 by the owner. Old note: ("No valid Unity Editor license found"). Owner: run `unity license activate --personal --accept-eula` (accepts Unity's Personal terms, so the owner does it) or Unity Hub > Preferences > Licenses > Add > free Personal. Until then the code is checked with `dotnet` (pure C# core + compile against Unity DLLs).

## Phases (guide.txt Part 30, our order)
| # | Phase | Deliverable | Status |
|---|---|---|---|
| 0 | Setup: project, plan, research, assets | this folder, ASSETS.md, wish lists | done (assets download still filling) |
| 1 | Core foundation: camera, player controller (click-to-move + WASD), input, collision, NavMesh, test arena | a character that moves well in a 3D isometric space | done, verified in the real build (play test 49/49) |
| 2 | Combat prototype: attacks with wind-up/impact/recovery, hit-stop, knockback, stagger, enemy AI (states), one elite (affixes), one boss (phases + telegraphs) | one playable fight | done, verified in the real build (play test 49/49) |
| 3 | First class complete (Warden, heavy melee): 4 skills + resource (Fury) + dodge | one full character | done, verified in the real build (animated model, 4 skills, Fury, dodge, skill tree) |
| 4 | One region (Gloamwood edge + a village) built in the map editor | an open area | later |
| 5 | Dungeon system (rooms, objectives, boss) | one replayable dungeon | done, verified in the real build |
| 6 | Progression + loot (XP, levels, rarity, inventory) | RPG loop | inventory, equip, compare, salvage, skill tree, save/load, potions done, verified in the real build |
| 7–11 | more classes, world, co-op, endgame, polish | | later |

## Layer 2 + open world (owner 2026-12-02: "one more layer so each node makes the one below better"; big editable open world with NPCs, quests, many monsters)
Resume point: the first unchecked line. Every step ends with `tools\check.ps1` + `tools\play-test.ps1` green.
- [x] L2.1 Movement weight: sharp turns cost speed (momentum), the hero shoulders through crowds (pushes enemies by mass)
- [x] L2.2 Impact chain: knocked-back enemies bump others (impulse transfer), wall slam = extra stagger + damage
- [x] L2.3 Death physics: bodies fly in the hit direction (rigidbody impulse), then settle
- [x] L2.4 Camera kick in the attack direction, stronger on heavy hits; enemy separation so crowds never overlap
- [x] W1 Core world generator (pure C#, tested): heightmap, regions, roads between places, village, camps, dungeon entrance
- [x] W2 Editor WorldBuilder: Unity Terrain (editable with terrain brushes) + paint layers + trees/rocks + village buildings + spawns + NavMesh -> Maps/World.unity
- [x] W3 NPCs + dialog + quests (data-driven), quest tracker on the HUD
- [x] W4 Monster camps: many, respawning, harder further from the village, patrols
- [x] W5 All together: start in the village, quests lead to camps + dungeon portal; game tests for the world
- [x] P0 World density x2 (3900 props) + screenshot timing + camera snap after teleports
- [x] P1a Animations really play (fixed: clip names had an "Armature|" prefix, blend tree was empty), uncompressed keyframes, attack clips timed to the gameplay hit frame, dodge clip timed to the roll, enemy flinch, hero tint, sword gripped from hand bones (close-ups docs/images/play/00-hero-*.png)
- [x] P1b weapon trails, hit sparks + blood + dust (code particles), terrain detail grass, dark steel hero
- [x] P1b2a minimap + world map (M), quest target marker, no fog on the minimap camera
- [x] P1b2b village market (fountain, stalls, carts, lanterns + light, banners, windmill), textured houses (bricks/planks), bot plays smarter (11/11 kills in 20 s), fixed: packs painted with another kit's "colormap.png" (texture search now Local)
- [x] P1b2c enemy health bars + gold elite nameplates; music director (battle / village / dungeon / silence) + wind/forest ambience, streamed
- [x] P1b3a dusk sky (Poly Haven HDRI) lights the world (tuned: ambient 0.55, sun 1.0, exposure 0.7)
- [x] P1b3b armour: helmet + pauldrons (Quaternius knight) mounted on head/chest bones, sized by measurement
- [x] P1b3c real village houses (Kenney walls, windows, door + plank roof, measured), enemy weapons (brute club, archer short sword, boss sword + helmet), unarmed villagers
- [x] P1b4 camps with tents (Kenney Nature Kit), HUD text shadows (UiText), regional enemies (Rime Revenant: cold/chill, Bog Lurker: poison, Cinder Zealot: fire), weather per region (snow / rain / embers, fades at borders, pause-menu slider). Frostreach ground = real snow (ambientCG Snow010A). Play test 75/75.
- [x] P1b5 regional spawn points (ruins use frost/mire/ash monsters), weather sounds (CC0 rain loop "Rain (loopable)" by Ylmir; wind in snow/embers), flaky physics tests fixed (real-wall check `Actor.WallAhead` ignores bodies/debris/loot; push test spawns on level ground). Play test 76/76 in 5 runs in a row.
- [x] G1 post-processing (PostFx: ACES, grade per region, bloom, vignette, grain; SSAO 1.1, HDR grading) - test "post-processing on"
- [x] G2 one realistic style: Poly Haven rocks, dead trunks, stumps, shrubs, camp crates/barrels, stone fire pit (PolyHavenMaterials: real textures, cut-out two-sided leaves); budget rule: game models < ~8 MB (Poly Haven trees are 600 MB film scans -> trees stay low-poly until game-ready trees arrive, wish list C)
- [x] G3 ground per region (leaf litter + needles in Gloamwood, mud in the mire, ash gravel in the Ashen Reach, snow), 1 m texel, soft region edges; dense realistic ground cover drawn by GroundCover (GPU instancing; terrain details drew nothing in this URP setup)
- [x] G4 living fires (Flame: flicker + flames + sparks) in camps and the village
- [x] G6 HUD art (UiArt: round glass globes, bronze rims, framed slots/bars), help box hides after 15 s
- [x] Fixes: models faced backwards (measured, turned), monsters sized by measured height (giant skeletons), mouse-wheel zoom 0.6-1.7, smaller UI. Play test 85/85
- [ ] G5 real characters: blocked on 2 free itch downloads by the owner (wish list A, B) - script download was refused by the safety check
- [x] G7 village: half-timbered houses from textured blocks (plaster, timber frame, glowing windows, tiled roofs, chimneys), stone fountain, timber lantern posts with real lanterns, market tables + barrels/crates/buckets/ladders (Poly Haven); square kept clear of plants
- [x] G6b HUD: bronze bar plate, skill icons (game-icons.net, CC BY 3.0, credit in pause menu), potion + dodge slots, liquid surface line, Cinzel font (OFL) + bronze frames for every panel/button
- [x] G8 dungeon: real stone floor + brick walls (world-scaled UVs), torches in every room, warm light around the hero, warm grade. Play test 87/87
- [x] M1 map detail: 46 landmarks in 7 kinds per region (shrines with statue + candles, graveyards with stone graves + fence, burned farmsteads, standing-stone circles with witchlight, ambushed wagon wrecks, timber watch outposts with palisade, black pools / frozen ponds / glowing ember pits), 70 roaming monster packs (wake within 55 m, respawn, bigger + elite far out), guard packs at dangerous landmarks, road decor (milestones, lantern posts, fences, barrels), denser nature. Tests: core 90/90, play 90/90; screenshots 10-*.png
- [x] A1 owner's packs in use (2026-12-03): real bodies (Quaternius outfits: hero = Ranger, husks = dead peasants, archers, villagers), 13 store monsters (goblin, hobgoblin, troll, wolf, treant, watcher, mushroom, winged demon, bone crawler, ghoul, mutant, bookhead, cyclops) + 10 new enemy kinds with fallbacks, every region mixes 3+ kinds, crypt rooms mixed; MegaKit village (12 houses, measured scale + import rotation); regional trees (snowy/red/dark pines); store swords; store music (wild/village/battle). Tools: pickup-downloads, import-store + UnpackStore (C#), StoreImport (textures 1024), StoreMaterials (URP). Play 95/95, core 93/93, screenshots 08c + 11-lineup-1..4. Not usable: low-poly skeletons/minotaur/werewolf (rigs not humanoid), free Bestiary imp/puglin (no rig) -> fallback bodies.
- [ ] Trees: game-ready realistic trees (wish list C)
- [ ] P1b6 Next: VFX pack (wish list, needs owner login), rain splashes on the ground, regional fog colour, frost/mire/ash props (ice rocks, dead trees, lava cracks)
- [x] P1c bot fight (25 s, 1 vs 11) logs feel numbers; tuned Cleave 12->18 dmg, recovery 0.22->0.18, husk 8->10, archer 7->9: first kill 2.4->1.8 s, damage taken 2.0->3.3 /s. Next pass: smarter bot (stay in melee), then retune
- [ ] P1d Repeat: more animation variety (enemy attack sets per type), turn-in-place, weapon swap, armour

## Architecture (why it gives good mechanics)
- `Game.Core` = pure C# (no Unity): stats, damage types, resistances, status effects, abilities as data, loot rarity. It runs in the game **and** in a local test runner (`tests/CoreTests`, `dotnet run`), so rules are tested in seconds.
- `Game.Runtime` = Unity layer: `CharacterController` movement with acceleration/turn rate (weight, not floaty), NavMesh for player clicks and enemies, an attack state machine (wind-up > active frames > recovery, buffered input), hit-stop + camera shake + knockback on impact, Cinemachine isometric camera.
- Content is data: `Resources/Data/enemies.json` + `warden.json` (generated from the tested defaults; edit to tune feel). No hard-coded enemies.
- The test arena is built from code (`Tools > typeO > Build Arena`), then edited by hand in the scene editor. Only `Generated/` is rebuilt; your own scenes are never overwritten.

## Next steps
- [x] Owner: activate the Unity license, add the store wish-list packs.
- [x] First Unity run: packages resolve, compile, build arena, play-test (auto checks).
- [x] Import the first assets (Quaternius knight + monsters + KayKit dungeon) into the arena.
- [ ] END (owner 2026-12-02): commit a small skeleton (~1.4 MB, list in work/REBUILD-PC2.md) to the owner's backup repo. READY but 2 owner decisions needed first: (1) typeO has its own empty git repo (isometric2dGame/typeO/.git) and /isometric2dGame/typeO/ is in the the workspace repo .gitignore: git cannot add files of a nested repo -> move that .git aside or commit in the project repo instead? (2) the workspace repo is on branch HostingCloudFlare with many unrelated uncommitted changes: commit on pre-alpha means switching branches with a dirty tree. Ask, do not guess.

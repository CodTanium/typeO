# Continue here

**PAUSED by the owner (2026-12-03 evening), mid look pass L1.** Owner verdict on the look: 2/10 ("2005 OpenGL"). Style chosen: **dark realistic** (owner: "do whatever, don't ask").
- Done and verified (play 96/97, fps checks pass): cool neutral light + exponential haze + new grade (PostFx), weak hero torch, camera closer (13 m, pitch 50, FOV 32), Unity Terrain Sample grounds (WorldBuilder `TsLayer`), Poly Haven trees with generated mesh LODs (`TreeLods`), cartoon monsters out of the world mixes (World.cs `Mix`), toy windmill/watchtowers removed, inventory = Diablo-style paper doll (Hud.cs, HeroPortrait.cs).
- Written but **not yet built/verified** (the rebuild was stopped): tree material fix (PolyHavenMaterials fuzzy slot match: firs looked silver), `Occluders.cs` (trees/roofs between camera and hero go shadow-only), `MarketSquare` (4 stalls, wagons, goods), `Put` keeps import rotation + MegaKit retexture, darker footing stone, test shot `08i-market`.
- Open: shrine statue not visible (only the pedestal cube), arena test "L2 impact chain" failed once (check if flaky), village square still too large/empty.
- **Resume:** `$env:TYPEO_RESET_WORLD='1'; .\tools\play-test.ps1`, then look at 08i-market, 08f-gloamwood, 10-shrine, 08c-village-house before anything else.
- **Git:** this repo has no commit yet and `.gitignore` lacks the Unity entries (Library, Temp, Logs, Build, UserSettings, Assets/ThirdParty, Assets/Game/Generated, Resources/Characters, Maps/World*). Committing needs the owner's yes for those lines first (store packs must never go into git).
**Last session:** 2026-12-02 (license active; first real Unity runs).
**Now (2026-12-03, owner packs A1):** all downloaded packs in use (bodies, 13 store monsters, MegaKit village, trees, swords, music); play 95/95, core 93/93 (PLAN "A1"). New packs later: run tools\pickup-downloads.ps1 / import-store.ps1, add a line in Editor/MonsterRigs.cs Specs + an EnemyDef.
**Before (2026-12-03, map detail M1):** 46 landmarks, 70 roaming packs, road decor; play 90/90, core 90/90 (PLAN "M1").

**Graphics pass (2026-12-03):** G1-G8 done (post-processing, realistic Poly Haven props + ground cover, region grounds, fires, village houses, HUD icons/font, lit dungeon). Play test **87/87**, core **85/85**. Blocked: real characters (2 free itch zips by the owner, store-wishlist A/B), realistic trees (wish list C). New scripts: `tools\import-ui.ps1` (icons + font), `tools\get-itch.ps1` (not working, see header).

**Earlier (2026-12-03):** P1b4 done: tents in camps, HUD text shadows, 3 regional enemies (frost/mire/ash), regional weather (snow/rain/embers), real snow ground. P1b5 done: regional spawn points, rain/wind ambience, flaky physics tests fixed. Play test **76/76** (5 runs in a row), core **85/85**. Asset cap raised to 100 GB by the owner; a bigger download runs (`%LOCALAPPDATA%\game3d\get-assets-100gb.log`). Next: P1b6.

**Before (2026-12-02 ~23:40):** layer 2 physics, open world (Maps/World.unity, 4 NPCs, 7 quests, 14 camps, dungeon, village market), real timed animations, sword grip + trail, sparks/blood/dust, grass, minimap, tuning bot. `tools\play-test.ps1` = **70/70 pass** (+ enemy bars, elite nameplates, music + ambience, dusk sky light, armour, enemy weapons, real village houses), `tools\check.ps1` = **83/83 pass**. Resume at the first unchecked line of PLAN.md "Layer 2 + open world". The END commit waits for 2 owner answers (see PLAN). PC2: [REBUILD-PC2.md](REBUILD-PC2.md).
**Next:** owner plays it (`tools\play-test.ps1 -Play`) and says what feels wrong; then phase 4 (first region in the map editor). See [PLAN.md](PLAN.md).

| Verified 2026-12-02 (real Windows build) | Evidence |
|---|---|
| Movement: click-to-move exact stop, no overshoot, weighty acceleration, stops < 0.2 s, walls block, gravity | play test |
| Combat: hits, hit-stop, knockback, fury, combos, telegraphed enemy attacks, stagger, vulnerable, leap, dodge i-frames (4.5 m) | play test |
| Elite (affixes), boss phases 2 + 3, loot, breakable crates with physics debris, 40 enemies > 40 fps | play test |
| Inventory, equip changes stats, level up + skill tree, save + load restore stats | play test |
| Dungeon: build, character carried over, key path open, boss sealed until key, then reachable | play test |
| Animated models: hero (Mannequin + 89 UAL clips, sword in hand), husks, soldiers, skeleton thralls | play test + screenshots |

| Fixed after the first real run | Cause (confirmed) |
|---|---|
| Player crashed at start ("level0 corrupted") | MonoBehaviours in files with another name: Unity could not save them into scenes. Every component now has its own file. |
| Elite health x4 with 2 affixes | +150% health was added per affix; now once (core test added) |
| Dodge slid 5.7 m | roll speed kept after the roll; now drops to walk speed |
| Sword 5x too big, camera far, HUD overlap, dark dungeons | measured weapon scaling, camera 15 m, label moved, more dungeon light |

Notes: `Maps/Map01.unity` was refreshed once (it had the same broken references; the owner had not opened it). Asset download still running (~9.2 GB, cap 25 GB).

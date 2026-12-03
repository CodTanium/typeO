# Map editor: how to design a typeO map
**What:** how to open, edit and play your own map in the Unity editor. **Where:** docs/MAP-EDITOR.md.
**Before:** the Unity license is active and `tools\play-test.ps1` has built the arena once (that also creates your map).

## 1. Open
1. Unity Hub > Add > `%USERPROFILE%\gtO` (a short link to `isometric2dGame\typeO\src\game`).
2. Open `Assets/Game/Maps/Map01.unity`. This is **your** map: code never overwrites it. (`Generated/Arena.unity` is rebuilt by code, so don't edit that one.)

## 2. Build the world
| Want | Do |
|---|---|
| Walls, floors, ramps, stairs | ProBuilder: Tools > ProBuilder > ProBuilder Window > New Shape |
| Paint rocks, grass, props onto surfaces | Polybrush: Tools > Polybrush |
| Dungeon pieces, ruins, props, trees | drag from `Assets/ThirdParty/<pack>` (KayKit dungeon, Kenney castle/graveyard, Poly Haven props) |
| Enemies | GameObject > typeO > Spawn Point (husk / elite / boss), then set Enemy Id, Count, Affixes in the Inspector |
| Where the player starts | GameObject > typeO > Player Start (exactly one) |
| Breakable crate | GameObject > typeO > Breakable Crate (barrel = tick Explodes) |

Enemy ids: `husk` (melee), `thrall` (fast swarm), `archer` (ranged, keeps distance), `brute` (heavy, telegraphed), `warden_of_ash` (boss, 3 phases).

## 3. Make it walkable, then play
1. After moving walls or floors: **Tools > typeO > Bake NavMesh (open scene)**. The NavMeshSurface sits on the `Level` object; enemies and click-to-move use it.
2. Press Play. LMB moves/attacks, RMB Sunder, 1 Leap, 2 Shout, Space dodge, Q potion, I inventory, K skills, F6 save, F9 load, F8 new dungeon, Esc pause/settings, F1 help.

## 4. Dungeons
Dungeons are not hand-made: `Generated/Dungeon.unity` builds a new layout from a seed on Play (start, rooms, elite, key room, sealed boss room). Walk into the purple portal in the arena or press F8. Preview layouts: `dotnet run --project tests\CoreTests -- map docs\images\dungeons.svg 42 7 1234`.
To make a dungeon portal in your own map: GameObject > Create Empty, add the **Portal Spot** component.

Rule of thumb: every new floor needs a collider (ProBuilder and the primitives have one), and you re-bake after every change to the ground.

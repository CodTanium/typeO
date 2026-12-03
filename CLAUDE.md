# CLAUDE.md: typeO (project rules)

Project-only rules. When this folder sits inside the owner's workspace, `../../CLAUDE.md` applies too.
Direction (owner, 2026-12-02): dark isometric 3D action RPG built from `../guide.txt`; **physics and mechanics first, graphics later**. Diablo IV is a feel target only: own world, names, story and art ([work/DESIGN.md](work/DESIGN.md)).

## Build / test / run
- Engine: **Unity 6.3 LTS (6000.3.29f1), URP**, C#. Unity project = `src\game`, always opened through the junction `%USERPROFILE%\gtO` (the real path is too long for Windows). Open in Unity Hub: Add > `%USERPROFILE%\gtO`.
- **Fast check (no Unity, seconds):** `tools\check.ps1` = core rule tests (`tests\CoreTests`, pure C#) + compile of all game C# against the Unity DLLs (`tests\UnityCompile`). Must say `RESULT pass`.
- Unity compile: `tools\unity.ps1` · Build arena: `tools\unity.ps1 -Method TypeO.EditorTools.ArenaBuilder.BuildBatch` (menu Tools > typeO > Build Arena)
- **Game test (real build plays itself):** `tools\play-test.ps1` -> `[test]` lines + RESULT, screenshots in `docs\images\play`. Play: `tools\play-test.ps1 -Play` or press Play in `Assets/Game/Maps/Map01.unity`.
- Sounds: `tools\import-audio.ps1` (CC0 Kenney -> `Resources/Audio/<event>`, played by `Sfx.Play`). Tuning JSON: `dotnet run --project tests\CoreTests -- export src\game\Assets\Game\Resources\Data`.
- Assets: `tools\get-assets.ps1` (free CC0 -> `%LOCALAPPDATA%\game3d\asset-cache`, shared with Games/3d), list: `tools\catalog.ps1` -> `work\ASSETS.md`.

## Project rules
- Code layers: `Assets/Game/Core` = pure C# rules, no UnityEngine (tested by `tests\CoreTests`); `Runtime` = Unity behaviour; `Editor` = builders + map menus. New rules go in Core with a test.
- Every mechanic gets a check in `Runtime/GameTests.cs` (and Core rules in `tests/CoreTests`); a change is done only when `tools\check.ps1` and `tools\play-test.ps1` pass.
- Maps: `Assets/Game/Generated/` is rebuilt from code, never edit it. The owner's map is `Assets/Game/Maps/Map01.unity` (created once, never overwritten). A playable map = GameDirector + PlayerStart + SpawnPoints + a baked NavMeshSurface (Tools > typeO > Bake NavMesh).
- Content is data: enemies in `EnemyDef.Defaults`, Warden skills in `WardenKit` (Core/Content.cs). No hard-coded one-off enemies.
- Assets must be CC0 / CC-BY / free-commercial, logged in `work/ASSETS.md` (licence per pack).

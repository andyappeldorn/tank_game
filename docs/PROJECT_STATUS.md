# Isometric Tank Shooter: Project Status

Handoff for Claude Code in VS Code. Last updated 2026-12-24.

## 1. Where things stand

- The engine, language and editor are chosen: Godot 4.8 (.NET build), C#, VS Code, targeting PC.
- The game concept is defined (section 2).
- **First playable version exists:** one basic map (`maps/basic.txt`) and a tank that steers with WASD relative to its own facing, aims its turret at the mouse and fires shells with left click (hold to keep firing). Tank and shells stop at walls. Three stationary practice targets sit behind cover, each green until damaged, then red, and destroyed by five hits. No enemies yet.
- The Windows toolchain works: .NET SDK 10.0.405 and Godot 4.8 build, test and run the project. F5 and breakpoints in VS Code still need a check by hand.
- Next: playtest M1 for driving and shooting feel, then start M2.

## 2. Game requirements (from Andy)

- Isometric shooter. The player is a tank that seeks out and fights other tanks.
- Multiple, varied maps.
- Power-ups placed randomly around the map: speed, shield, power, fire rate, and others to be decided.
- A drone hovers within a short range of the player. It discovers map features and locates enemies.
- The drone's discoveries populate an overhead map that the player can toggle during a session.

## 3. Proposed design

Andy has confirmed the 3D rendering with a fixed isometric camera, and hand-made maps. The rest are suggestions. Change them freely.

| Area | Proposal | Reason |
|---|---|---|
| Rendering | 3D world, orthographic camera at a fixed isometric angle (45° yaw, about 35° down) | Turret rotation, walls and line of sight are simpler than with 2D isometric sprites |
| Controls | W/S drive forward and back along the hull's facing, A/D turn the hull, mouse aims the turret, left click fires, M toggles the map | Hull and turret move independently |
| Maps | Grid of cells loaded from text files, e.g. `#` building, `^` rock, `~` water, `.` ground, `P` player, `T` practice target, `E` enemy | Easy for a person or Claude to write, edit and compare |
| Water | Blocks tanks but not shells | Makes maps play differently |
| Drone | Drifts toward the aim point, limited to a leash distance around the tank; reveals everything in its scan radius | Scouting becomes a choice without extra controls |
| Undiscovered areas | Dark in the world and blank on the map until scanned | Gives the drone a purpose |
| Enemies on the map | Live marker while scanned, faded last-known marker afterward | Encourages hunting |
| Overhead map | Drawn from discovery data, rotated 45° to match the camera, game keeps running | Directions match the main view |
| Enemy AI | Patrol, chase, attack, then search the last-known position; `AStarGrid2D` for paths | Simple states that are easy to test |
| Extra power-up | Repair | Covers the "etc." in the requirements |
| Round | Destroy all enemies to win and move to the next map | Clear goal for a first version |

Starting values to tune: 2 m cells, 32x32 maps, player speed 8 m/s, enemy speed 5 m/s, shell speed 22 m/s, drone leash 8 m, scan radius 10 m, timed power-ups 10 s.

## 4. Open questions for Andy

Use the proposals above until these are answered.

1. ~~Is 3D with a fixed isometric camera acceptable?~~ Yes (2026-12-24).
2. Is the drone automatic, or directly steered? Can enemies shoot it down?
3. Does the game pause while the overhead map is open?
4. Are enemies hidden in the main view until spotted, or only missing from the map?
5. ~~Are maps hand-made, randomly generated, or both?~~ Hand-made, starting with one basic map (2026-12-24).
6. Are there different enemy tank types?
7. What is the art style: realistic, low-poly or stylized?

## 5. Setup on Windows

1. Install the .NET 10 SDK. Godot 4.8 C# projects require it.
2. Download the **.NET** build of Godot 4.8 and unzip it. Keep the `GodotSharp` folder beside the executable.
3. Set a `GODOT4` environment variable to the full path of the Godot `_console.exe`, and `GODOT4_GUI` to the main `.exe` beside it (used by F5), then restart VS Code.
4. Install the VS Code extensions C# Dev Kit, godot-tools and Claude Code.
5. In Godot, set VS Code as the external .NET editor in Editor Settings.

The working `.csproj` from the toolchain test, with the name changed:

```xml
<Project Sdk="Godot.NET.Sdk/4.8.0">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <Nullable>enable</Nullable>
    <RootNamespace>TankGame</RootNamespace>
  </PropertyGroup>
</Project>
```

`project/assembly_name` in `project.godot` must match the `.csproj` file name.

Commands, in PowerShell from the project folder:

```powershell
dotnet build
& $env:GODOT4 --headless --path . --import             # after adding scenes or assets
& $env:GODOT4 --headless --path . --quit-after 120     # smoke test, check for errors
& $env:GODOT4 --path .                                 # play
```

## 6. Proposed structure

```
project.godot, TankGame.csproj, TankGame.sln, CLAUDE.md
maps/            text map files
scenes/          Main, PlayerTank, EnemyTank, Shell, PowerUp, Drone
scripts/core/    plain C# rules with no scene nodes: map parsing, tank stats, power-up timers, discovery grid
scripts/         Godot node classes
```

## 7. Conventions

- Godot 4 C# APIs only. No GDScript and no Godot 3 names.
- Node classes are `partial` and match their file name. Tunable values are `[Export]` properties.
- Game rules go in `scripts/core/`; nodes handle input, physics and visuals.
- Movement and physics run in `_PhysicsProcess`.
- Children report upward with signals; parents call methods on children.
- Read input through named actions in `project.godot`.
- Defer adding or removing physics nodes inside collision callbacks.
- Suggested physics layers: 1 walls, 2 water, 3 tanks, 4 pickups.
- Commit `.uid` files. Ignore `.godot/`, `bin/` and `obj/`.
- Use simple placeholder shapes until the game is fun.

## 8. Milestones

Finish and playtest each one before starting the next.

- [ ] **M0 Project:** scaffold, git, `CLAUDE.md`, VS Code build and debug. *Done when F5 in VS Code runs an empty scene and hits a breakpoint.* Only the F5 and breakpoint check is left.
- [ ] **M1 Drive and shoot:** one map from a text file, camera, tank movement, turret aim, shells. *Done when shells stop at walls and driving feels good.* All features are in; only the playtest for feel is left.
- [ ] **M2 Enemies:** health, damage, patrol/chase/attack, win and lose, restart. *Done when a full round can be won and lost.*
- [ ] **M3 Drone and discovery:** leash, scan radius, discovery grid, enemy spotting. *Done when unscanned areas stay hidden and spotted enemies are tracked.*
- [ ] **M4 Overhead map:** toggle, terrain, player, drone, enemy and power-up markers. *Done when markers match world positions.*
- [ ] **M5 Power-ups:** random placement on reachable ground, effects, timers, HUD. *Done when every effect applies and expires correctly.*
- [ ] **M6 More maps:** at least three with different layouts, and progression between them. *Done when every enemy and open area is reachable on each map.*
- [ ] **M7 Polish:** art, sound, menus, difficulty, Windows export.

## 9. Testing

- **Unit tests** for `scripts/core/`: map parsing, stacking and expiry of power-ups, shield before health, discovery radius. Keep the test project outside the Godot project folder, or exclude it from the main `.csproj`, so Godot does not compile it.
- **Smoke test** after every change: build with no warnings, run the headless command, check for errors.
- **Human playtest** at each milestone for feel, difficulty and readability. Claude should list what needs checking.

## 10. First prompt for Claude Code

> Read PROJECT_STATUS.md. Ask me the open questions in section 4 that affect M0 and M1. Then create CLAUDE.md from sections 5 to 7 and complete M0 only. Build it, run the smoke test, and tell me what to check by hand before we start M1.

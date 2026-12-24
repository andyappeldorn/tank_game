# Tank Game: Project Status

Requirements, design decisions, plan and progress. Commands, code structure and conventions are in `CLAUDE.md`. The ordered feature list with current status is in `docs/features.json`, shown in the web dashboard. Last updated 2026-12-24.

## 1. Where things stand

M0 and M1 are done. The next step is M2, whose plan is approved (section 6).

**What works now**

- **Driving:** W/S drive along the hull's facing and A/D turn the hull. The tank slides along walls and does not pass through them.
- **View:** a chase camera behind and above the tank turns with the turret. Near walls it moves in and tilts down to keep the tank visible.
- **Aiming:** moving the mouse left and right turns the turret. Turning the hull does not move the aim. The turret and barrel show the aim; there is no crosshair.
- **Shooting:** left click fires, and holding it keeps firing. Shells stop at walls.
- **Mouse:** captured while playing. `Esc` or switching to another window releases it, and a click takes it back without firing.
- **Practice targets:** three, behind cover. Green until damaged, then red, destroyed by five hits.
- **Map:** one, `maps/basic.txt`, 16x16 cells.

**Next**

M2 on its own branch, starting with tasks 1, 3 and 5.

**Known issue:** the hull's corners can overlap a wall by up to 0.2 m, and a shell can visibly graze a corner without hitting it, because the collision shapes are simpler than the visible ones. Decide after the playtest whether it matters.

## 2. Requirements (from Andy)

- The player is a tank that seeks out and fights other tanks.
- The view is a chase camera behind the tank. It replaced the fixed isometric view.
- The mouse moves the aim left and right for now, and up and down later.
- All driving is relative to the tank, not the map or screen.
- The tank is a 3D model based on Andy's pixel-art reference image: steel gray with a pixel camouflage pattern.
- Enemy tanks use the same model for now, in green, with a small health bar above each one. Other tank looks come later.
- Multiple, varied, hand-made maps.
- Power-ups placed randomly around the map: speed, shield, power, fire rate, and others to be decided.
- A drone hovers within a short range of the player. It discovers map features and locates enemies.
- The drone's discoveries populate an overhead map that the player can toggle during a session.

## 3. Design

Confirmed by Andy:

| Area | Decision |
|---|---|
| Rendering | 3D world, perspective chase camera. The tank is `TankHull.tscn` and `TankTurret.tscn`, painted by `art/tank_paint.tres`, or `tank_paint_enemy.tres` for enemies. Everything else is placeholder shapes |
| Enemies (M2) | One type, three on `basic.txt`, always visible |
| Hits to destroy | Player 5, enemies 3, no healing in M2 |
| Friendly fire | Enemy shells stop at other enemies but do no damage |
| Round end | The game freezes and shows the result; R replays the same map |
| Practice targets | Move to their own map, `range.txt`, when enemies arrive |

Proposals, free to change:

| Area | Proposal | Reason |
|---|---|---|
| Water | Blocks tanks but not shells | Makes maps play differently |
| Drone | Drifts toward the aim point within a leash distance of the tank; reveals everything in its scan radius | Scouting becomes a choice without extra controls |
| Undiscovered areas | Dark in the world and blank on the map until scanned | Gives the drone a purpose |
| Enemies on the map | Live marker while scanned, faded last-known marker afterward | Encourages hunting |
| Overhead map | Drawn from discovery data, toggled with M, game keeps running | Decide in M4 whether it turns with the view |
| Enemy AI | Patrol, chase, attack, then search the last-known position | Simple states that are easy to test |
| Extra power-up | Repair | One of the power-ups still to be decided |
| Aiming power-up | A longer barrel, or an aiming line projected a short distance (Andy's idea) | Makes aiming help something to find. Discuss before M5 |
| Progression | Destroying all enemies leads to the next map (M6) | Clear goal |

**Values in use, all exported on the scenes:** speed 8 m/s, hull turn 150°/s, mouse 0.1° per pixel, reload 0.5 s, shell 22 m/s. The camera is 7 m back, 4 m up and tilted down 18°. Andy playtested the mouse sensitivity and camera and is happy with them for now (2026-12-24).

**Values to try later:** drone leash 8 m, scan radius 10 m, timed power-ups 10 s, larger maps up to 32x32 cells.

## 4. Open questions for Andy

Use the proposals above until these are answered.

1. Is the drone automatic, or directly steered? Can enemies shoot it down? (M3)
2. Does the game pause while the overhead map is open? (M4)
3. What style should the maps and effects have, now that the tank is low-poly with a pixel pattern? (M7)
4. Which power-ups should there be, including an aiming one, and how should each work? (M5)

To revisit later: other options for aiming. For now there is no crosshair and the turret shows the aim (2026-12-24).

## 5. Milestones

Finish and playtest each one before starting the next.

- [x] **M0 Project:** scaffold, git, `CLAUDE.md`, VS Code build and debug. *Done when F5 in VS Code runs the game and hits a breakpoint.* Confirmed by Andy (2026-12-24).
- [x] **M1 Drive and shoot:** one map from a text file, chase camera, tank movement, turret aim, shells. *Done when shells stop at walls and driving feels good.* Playtest and `game-tester` check passed (2026-12-24).
- [ ] **M2 Enemies:** health, damage, patrol/chase/attack, health bars, win and lose, restart. *Done when a full round can be won and lost.* Plan approved.
- [ ] **M2b Vertical aim:** mouse up and down raises and lowers the gun, and shells can hit the ground. *Done when shots land where the barrel points at any height.*
- [ ] **M3 Drone and discovery:** leash, scan radius, discovery grid, enemy spotting. *Done when unscanned areas stay hidden and spotted enemies are tracked.*
- [ ] **M4 Overhead map:** toggle, terrain, player, drone, enemy and power-up markers. *Done when markers match world positions.*
- [ ] **M5 Power-ups:** random placement on reachable ground, effects, timers, HUD. *Done when every effect applies and expires correctly.*
- [ ] **M6 More maps:** at least three with different layouts, and progression between them. *Done when every enemy and open area is reachable on each map.*
- [ ] **M7 Polish:** art, sound, menus, difficulty, Windows export.

## 6. M2 plan

Starts after the M1 playtest. The game stays playable after every task.

| # | Task | Owner | Needs | Done when |
|---|---|---|---|---|
| 1 | Move driving, turret and firing into a shared `Tank` base class and scene | movement | M1 | The player feels no difference and measures the same as M1 |
| 2 | Add the damage contract and tank hit points | cpu-char | 1 | Targets still take five hits; a tank at zero stops moving, firing and blocking |
| 3 | Add `E`, passability and `CellAt`; create `range.txt`; place three enemies | map | M1 | Every map is tested as enclosed and reachable; no `E` has a clear line to `P` |
| 4 | Spawn stationary green enemies with health bars | cpu-char | 2, 3 | One per `E`; the bar faces the camera, stays level and shrinks with each of 3 hits |
| 5 | Write the win and lose rule | cpu-char | M1 | Tests cover win, loss, the first result being final, and zero enemies |
| 6 | Show player hit points, enemies left and the result; R restarts | main session | 4, 5 | Win and forced loss both show, the world freezes, and repeated restarts are clean |
| 7 | Patrol with `AStarGrid2D` | cpu-char | 6 | Enemies do not cut corners and recover when blocked |
| 8 | See, chase and search | cpu-char | 7 | Every state change is unit tested; walls block sight; being hit triggers a search |
| 9 | Aim and attack | cpu-char | 8 | Enemies fire only with a clear line, after a delay and with aim error; a round can be lost |

- **Parallel work:** tasks 3 and 5 can run alongside 1 and 2, in separate git worktrees. Tasks 1, 4, 6 and 7 all edit `Main.cs`, so they run in order.
- **`game-tester` checks** after tasks 1 to 3 together, then after 6, 7 and 9.

**Contracts**

```csharp
// Tank.cs (task 1). PlayerTank supplies input, EnemyTank supplies decisions.
[Signal] delegate void FiredEventHandler(Vector3 pivot, Vector3 muzzle);
protected void Drive(float throttle, float turn, float delta);  // -1..1, positive turn = left
float AimYaw { get; protected set; }  // world space; the player sets it directly, enemies turn it at a limited rate
protected bool TryFire();

// Damage (task 2)
public enum Team { Player, Enemy }
public readonly record struct Hit(int Damage, Team Team, Vector3 Origin);
public interface IDamageable { void TakeHit(Hit hit); }
// Shell.Launch takes the shooting Tank. Tank emits Damaged, and Destroyed once.

// Map (task 3)
IReadOnlyList<(int Column, int Row)> MapData.Enemies
bool MapData.IsPassable(int column, int row)  // false outside the map
(int Column, int Row) MapBuilder.CellAt(MapData map, Vector3 position)

// Round.cs (task 5)
enum RoundState { Playing, Won, Lost }  // the first result is final; a round with no enemies is never won
```

- Destroyed tanks are hidden and disabled, not freed, because the camera and enemies refer to the player.
- Restart reloads the scene. Unpause first, since the pause survives a reload.

**Enemy starting values:** 3 hits, 5 m/s, reload 1.5 s, turret 120°/s, sight 12 m, attack range 10 m, reaction 0.5 s, aim error up to 4°. The ranges were chosen for the old view from above. In the chase view the player can see across the whole map, so recheck them in tasks 8 and 9.

**Risks:** driving feel changing in task 1, tanks getting stuck on corners or each other, and difficulty being a guess until task 9.

## 7. Setup on Windows

1. Install the .NET 10 SDK. Godot 4.8 C# projects require it.
2. Download the **.NET** build of Godot 4.8 and unzip it. Keep the `GodotSharp` folder beside the executable.
3. Set a `GODOT4` environment variable to the full path of the Godot `_console.exe`, and `GODOT4_GUI` to the main `.exe` beside it (used by F5), then restart VS Code.
4. Install the VS Code extensions C#, C# Dev Kit, godot-tools and Claude Code **in the profile that opens this folder**. Extensions are separate for each profile. "Configured debug type 'coreclr' is not supported" means the C# extension is missing from the current one.
5. In Godot, set VS Code as the external .NET editor in Editor Settings.

`project/assembly_name` in `project.godot` must match the `.csproj` file name.

## 8. Testing

- **Unit tests** cover `scripts/core/`. They are in `tests/`, which Godot ignores and the game's `.csproj` excludes.
- **Smoke test** after every change.
- **Engine checks** by `game-tester` after behavior changes.
- **Human playtest** at each milestone for feel, difficulty and readability. Claude lists what needs checking.

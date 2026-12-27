# Tank Game: Project Status

Requirements, design decisions, plan and progress. Commands, code structure and conventions are in `CLAUDE.md`. The ordered feature list with current status is in `docs/features.json`, shown in the web dashboard. Last updated 2026-12-27.

## 1. Where things stand

M0, M1, M2 and M6 are done. All other finished work is merged into `main` too, and waits for Andy's playtest: vertical aim, shell types, pickups, the enemy sight cone, menus, changeable keys, three player tanks and siege mode, the main game since 2026-12-27.

**What works now**

- **Driving:** W/S drive along the hull's facing and A/D turn the hull. The tank slides along walls and does not pass through them.
- **View:** a chase camera behind and above the tank turns with the turret. Near walls it moves in and tilts down to keep the tank visible.
- **Menus:** the game starts in a main menu with the mode, the map, the tank and the controls. `Esc` pauses and opens a menu.
- **Tanks:** Scout (3 hits, 10 m/s), Standard (5 hits, 8 m/s) and Heavy (8 hits, 5 m/s).
- **Controls:** mouse and keyboard work at the same time, and the player can change the keys and aiming speeds. They are saved in `user://controls.cfg`.
- **Aiming:** moving the mouse left and right, or the left and right arrow keys, turns the turret. Moving the mouse up and down, or the up and down arrow keys, raises the gun to 12 degrees or lowers it to -10. Turning the hull does not move the aim. A dim line shows the path of the loaded shell, with a dot where it would strike. It is hidden while that shell type is empty.
- **Shooting:** left click or Space fires, and holding it keeps firing. Shells fall as they fly and stop at walls and the ground.
- **Shells:** heavy (4 damage), standard (2) and light (1), chosen with 1, 2 and 3. A round starts with 3, 10 and 20 of them. Three pickups on the map each add more of one type, and one that is taken comes back somewhere else after 15 s.
- **Mouse:** captured while playing. Switching to another window releases it, and a click takes it back without firing. The keys work at once after switching back. So does closing the pause menu.
- **Enemies:** three on `basic.txt`, four on `town.txt` and five on `lanes.txt`, at starts chosen at random from five on each map. Their types are chosen at random from five, and they have health bars. They patrol the map, chase and shoot at the player when they see it, and search when they lose it. They see 10 m all around, and up to 24 m along the turret in a 45° cone after standing still for 1.5 s. While chasing they see 30 m all around, and a chase goes on for 5 s without sight. All tanks and their values are in `docs/vehicles.md`.
- **Round:** the player's hit points are at the bottom left and the enemies left at the top right. About a second after a win or loss the game freezes and shows the result, and R starts a new round on the same map. After a win, T continues to the next map: basic, town, lanes, then basic again.
- **Modes:** the main menu offers Siege, the main game and first choice, Elimination, described above, and Survival. A survival run goes through basic, town and lanes, and starts over one level higher. Level 1 has 3 enemies at once and 10 kills finish a map. Each level adds 1 enemy, up to 8, and 5 kills. About 2 s after a kill a tank of a random type appears away from the player. Scouts are worth 20 points, half-tracks 30, crawlers 40, standard tanks 50 and heavy ones 70. Mines carry over to the next map, while health and shells are refilled. A test setting makes damage and shells carry over too. One repair is always on the map. The best five runs are saved in `user://scores.cfg`, but not those played with test settings.
- **Siege** (asked for and built by Jenny; in `main` and, by Andy's decision, the main game at startup since 2026-12-27; in testing): drive a fixed route of 640 m, `maps/siege/route.txt`, from the start to the goal. It has 5 sections with 4 checkpoints between them. Rocks, trees, fences and four hills stand along it beside buildings. Four enemies hide in each section, behind walls, rocks or hills, at places chosen at random and at least 36 m past a checkpoint. They wake when they see the player, when it comes within 24 m or when they are hit, and then fight from cover within 12 m of their place, or 25 m for about a third of them and for all behind a hill, so that they can come around it. Like all enemies, they can drive on hills and raise and lower their guns, so the top of a hill is not a safe place. The player has 3 lives and goes on at the last checkpoint with a full tank. Staying on the red strips at the sides costs hit points after 3 s. Power-ups and ammunition always lie ahead of the player, and one of the power-ups is always a repair. Points come from kills (twice their survival value), the goal, lives left and time, and the best five runs are saved in `user://siege_scores.cfg`. The values are in `scripts/core/SiegeValues.cs`, with sliders in the test settings.
- **Sound:** engines and tracks that follow speed, shots, separate tank and wall hits, and explosions. Andy is happy with them for now (2026-12-24).
- **Admin panel:** the page **Test settings** of the menu that `Esc` opens (Andy, 2026-12-27; before, a panel at the side with a handle and the P key). It has settings for testing, such as the map, 0 to 5 enemies, power-ups, mines and survival and their values, siege values, and a button that resets the enemies outside survival and siege. A map chosen there during a siege is played without the siege, and **Back to normal** returns to it. A note on the screen shows while a setting is not normal. Not in a released game.
- **Mines:** every 2 kills earn one, up to 3. M drops one behind the tank. An enemy that drives over it loses 1 hit point and cannot drive for 5 s, but still aims and fires. The player cannot set it off. The mines held and the kills toward the next one are above the shells.
- **Practice targets:** three, on `maps/range.txt`. Green until damaged, then red, destroyed by five hits.
- **Maps:** `maps/basic.txt` (16x16 cells), `maps/town.txt`, `maps/lanes.txt`, the siege route `maps/siege/route.txt`, and two that are only in the test settings: the practice range `maps/range.txt` and the large `maps/proving.txt`.

**Next**

In `main`, checked by `game-tester`, and waiting for Andy's playtest:

1. Vertical aim with limited shells and ammunition pickups.
2. The enemy sight cone with the lost-sight timer and the 0.2 s delay before an enemy fires when the player comes back into sight.
3. The main menu, the pause menu and the Controls page.
4. The three player tanks.
5. Siege mode, above all its difficulty, and the test settings in the Escape menu.

In `main`, confirmed by Andy to stay, and being checked by `game-tester` since 2026-12-25: mines, survival mode, and the farther enemy sight.

**Direction (Andy, 2026-12-24):** the current balance, including the enemy starts on `basic.txt`, is fine for now. Once the gameplay works, Andy will take the game in a new direction, not yet described. Until then: finish the approved work, fix bugs, do no difficulty tuning, and start neither M7 nor other large features. Andy confirmed on 2026-12-25 that three changes made by Jenny stay in the game: mines, survival mode, and enemies that see farther and chase longer. On 2026-12-27 Andy made siege the main game at startup.

**Proving map:** Andy's priority on 2026-12-25 was that the proving map and its terrain went into `main` before everything else, so that other developers could continue from there. Both are there now. It is a large test map, only in the test settings: press `Esc`, open **Test settings**, choose it in the map list and then **New round**.

1. **In `main` since 2026-12-25 (dbb4ef3):** the flat map (`proving-map`) with rocks, trees and fences (`proving-objects`). 23 of 25 checks passed. One failed and has been fixed since: in survival on this map, new enemies appeared in plain sight behind trees and fences (`fix-survival-spawn-cover`, in `main` since 2026-12-25). Loading time and frame rate are still to be measured. Andy played it on 2026-12-25 and was happy with it.
2. **In `main` since 2026-12-25 (3f11bcd):** two hills that the player can drive on (`hills-player`), and enemies too since 2026-12-26 (`hills-enemies`, 9c75b0e, all 10 checks passed). Enemies raise and lower their guns as the player does, so a hillside is not a safe place. Hills block sight and shots. Of the checks for the player's part, 24 of 25 passed and none failed; loading time and frame rate are still to be measured. Andy has not driven on them yet, so the questions about how they feel stay open. In `main` with them: an enemy in a blocked cell finds its way out (`fix-enemy-in-object-cell`), and the game no longer crashes now and then while it closes (`fix-crash-on-closing`). The ground height is calculated; there is no gravity. Only maps with a `hill:` line change. Ammunition, power-ups and new enemies stay off hills.

**Admin panel settings:** `admin-settings-shells` (2d5e475, 14 of 15 checks passed) and `admin-settings-sight` (b554398, 9 of 10) are in `main` since 2026-12-25, and none failed. With them, the order that Andy set on 2026-12-25 is worked off.

**New on 2026-12-26,** after Andy asked to go ahead with new features, all in `main`: enemies on hills (`hills-enemies`), shot accuracy (`idea-shot-accuracy`), off by default, with its switch in the admin panel, full keyboard control (`keyboard-full-control`), and enemies that no longer stand behind another one for minutes (`fix-enemy-queue-remains`, 8 of 10 checks passed; one of the two failures is fixed since, and where no free place exists a long stand can still happen).

**New on 2026-12-27,** in `main` as 118fe5b: siege mode (`siege-mode`) as the main game, and the admin panel as a page of the Escape menu (`test-settings-in-escape-menu`). 12 of 14 checks passed, without a crash, freeze or lost score, and elimination and survival play as before. Open: an enemy that is awake can stand for 67 to 75 s near a hill while the player waits about 21 m away on the other side, for Andy or Jenny to judge; and nobody has yet seen that the Test settings button is missing in a release build. A simple test driver lost all lives in sections 2 and 3, so the difficulty needs Andy's playtest. Nothing else is being built by the agents.

**Checks still open:** the ones that need a window, in one session while the computer is free: loading time and frame rate on the proving map, the power-ups on the screen, enemies tilted on a slope, siege mode with its frame rate, the test settings, mouse capture, the Controls page, and playing on after Alt+Tab.

**Power-ups:** Andy decided on 2026-12-25 that the found power-ups built by Jenny (speed, shield, power, fire rate and repair) are part of normal play, on by default. In `main` since that day (105026b): 14 of 15 checks passed and none failed; the display in a window is still to be checked. The switch in the admin panel stays. The practice range has them too, larger maps have more, 8 on the proving map (`power-ups-by-map-size`, in `main` since 2026-12-25), and Reset enemies removes only the enemies' effects. See `docs/powerups.md`.

**Known issue:** the hull's corners can overlap a wall by up to 0.22 m (Heavy 0.34 m, Scout 0.09 m), and a shell can visibly graze a corner without hitting it, because the collision shapes are simpler than the visible ones. Decide after the playtest whether it matters.

## 2. Requirements (from Andy)

- The player is a tank that seeks out and fights other tanks.
- The view is a chase camera behind the tank. It replaced the fixed isometric view.
- The mouse moves the aim left and right, and up and down. The keyboard can aim sideways and fire too (asked for by Jenny).
- All driving is relative to the tank, not the map or screen.
- The tank is a 3D model based on Andy's pixel-art reference image: steel gray with a pixel camouflage pattern.
- Enemies are green, with a small health bar above each one, and differ in how many hits they take. They use the player's model and four others: scout car, half-track, crawler and heavy tank, sized realistically against the player's tank.
- Multiple, varied, hand-made maps.
- Three shell types, a fixed amount of each per round, and ammunition pickups around the map.
- Mines, the first earned power-up (asked for by Jenny, confirmed by Andy, 2026-12-25).
- A second mode, survival, with points for each type of tank and a list of the best scores (asked for by Jenny, confirmed by Andy, 2026-12-25).
- A third mode, siege, which is the main game at startup (built by Jenny; decided by Andy, 2026-12-27).
- Power-ups found at random places around the map, in normal play: speed, shield, power, fire rate and repair (built by Jenny, confirmed by Andy, 2026-12-25).
- Later, not in development now: more power-ups, found or earned by destroying enemies, to be decided.
- Later, as one of the power-ups: a drone that hovers within a short range of the player, discovers map features and locates enemies.
- Later, with the drone: its discoveries populate an overhead map that the player can toggle during a session.

## 3. Design

Confirmed by Andy:

| Area | Decision |
|---|---|
| Rendering | 3D world, perspective chase camera. The tank is `TankHull.tscn` and `TankTurret.tscn`, painted by `art/tank_paint.tres`, or `tank_paint_enemy.tres` for enemies. Everything else is placeholder shapes |
| Enemies (M2) | Five types that differ in looks, speed and hit points, with the same behavior; three on `basic.txt`, chosen at random each round, always visible |
| Hits to destroy | Player 5 with the Standard tank, 3 with the Scout and 8 with the Heavy (Jenny's values); enemies 2 to 7 by type (section 6), no healing in M2 |
| Friendly fire | Enemy shells stop at other enemies but do no damage |
| Round end | The result is fixed when the last tank is destroyed. The game runs on for about 1 s so the explosion can be seen, then freezes and shows the result; R replays the same map. After a win T continues to the next map, and after the last map to the first |
| Admin panel | Anything that departs from the standard game flow, such as test switches, cheats, resets and skips, is in the admin panel and nowhere else. It is the page Test settings of the Escape menu (2026-12-27). Normal play never depends on it, because a released game leaves it out |
| Shell types (after M2b) | Heavy (short range, most damage), standard, and light (long range, least damage, 1), on keys 1, 2 and 3. A round starts with a fixed amount of each, and pickups around the map add more. Only the player has them at first; enemies keep one type without a limit. Shells drop with gravity; Andy judges how strongly. All three player tanks have the same shells |
| License | None (2026-12-24) |
| Practice targets | Move to their own map, `range.txt`, when enemies arrive |

Proposals, free to change:

| Area | Proposal | Reason |
|---|---|---|
| Water | Blocks tanks but not shells | Makes maps play differently |
| Drone | Drifts toward the aim point within a leash distance of the tank; reveals everything in its scan radius | Scouting becomes a choice without extra controls |
| Undiscovered areas | Dark in the world and blank on the map until scanned | Gives the drone a purpose |
| Enemies on the map | Live marker while scanned, faded last-known marker afterward | Encourages hunting |
| Overhead map | Drawn from discovery data, toggled with M, game keeps running | Decide later whether it turns with the view |
| Enemy AI | Patrol, chase, attack, then search the last-known position | Simple states that are easy to test |
| Extra power-up | Repair | Built by Jenny, part of normal play (Andy, 2026-12-25) |
| Aiming power-up | A longer barrel, or an aiming line projected a short distance (Andy's idea) | Makes aiming help something to find. Discuss before starting power-ups |

**Values in use, all exported on the scenes:** speed 8 m/s, hull turn 150°/s, mouse 0.1° per pixel, reload 0.5 s, shell 22 m/s. The camera is 7 m back, 4 m up and tilted down 18°. Andy playtested the mouse sensitivity and camera and is happy with them for now (2026-12-24).

**Values to try later:** drone leash 8 m, scan radius 10 m, timed power-ups 10 s, larger maps up to 32x32 cells.

## 4. Open questions for Andy

Use the proposals above until these are answered.

1. Is the drone automatic, or directly steered? Can enemies shoot it down? How long does the power-up last? (Later)
2. Does the game pause while the overhead map is open? (Later)
3. What style should the maps and effects have, now that the tank is low-poly with a pixel pattern? (M7)
4. Which power-ups should there be, including an aiming one, and how should each work? (Later) The full list is in `docs/powerups.md`.

To revisit later: other options for aiming. For now a dim line shows the exact path of the loaded shell (2026-12-24). Decided on 2026-12-24: the line is always on, and for now the accuracy cone changes shots only to the left and right, not up and down. `AimLine` can already draw this as a flat fan: the accuracy feature sets its `SpreadDegrees` to the largest error either way. While the feature is off, it is zero and only the line shows. The feature is in `main` since 2026-12-26, off by default, with its switch in the admin panel.

## 5. Milestones

**When a feature goes into `main`** (Andy, 2026-12-25; also in `CLAUDE.md`, section "Getting features into main"):

1. Combined with the latest `main`, it builds with no warnings.
2. All unit tests and both smoke tests pass.
3. A normal round still plays from start to finish, and nothing that worked before is broken.
4. At least 60% of the feature's `game-tester` checklist passes. Checks not run count as not passed.
5. No open failure is a crash, a freeze or lost saved data.
6. An unfinished feature that would change normal play is off by default, with its switch in the admin panel.

Once it is in `main`, the feature stays `testing`, with open failures and unfinished checks in its notes. Testing goes on in the feature branch, which regularly takes in `main`. Each fix goes into `main` as a small patch after rules 1 to 3 and its own retest. The feature is `done` when the whole checklist passes.

Andy playtests from `main`. A milestone is ticked only after Andy has confirmed its playtest, and work on a later milestone does not start before that unless Andy asks for it.


- [x] **M0 Project:** scaffold, git, `CLAUDE.md`, VS Code build and debug. *Done when F5 in VS Code runs the game and hits a breakpoint.* Confirmed by Andy (2026-12-24).
- [x] **M1 Drive and shoot:** one map from a text file, chase camera, tank movement, turret aim, shells. *Done when shells stop at walls and driving feels good.* Playtest and `game-tester` check passed (2026-12-24).
- [x] **M2 Enemies:** health, damage, patrol/chase/attack, health bars, win and lose, restart. *Done when a full round can be won and lost.* `game-tester` checks passed and Andy confirmed the playtest (2026-12-24).
- [ ] **M2b Vertical aim:** mouse up and down raises and lowers the gun, and shells can hit the ground. *Done when shots land where the barrel points at any height.* The three shell types with limited shells follow, then the ammunition pickups.
- [ ] **M2c Sight:** sight starts short and reaches farther the longer a tank stands still, only where the turret points, in a narrow cone. Enemies first, then the player; both by release. *Done when standing still and pointing the turret decide what a tank can see.*
- [x] **M6 More maps:** at least three with different layouts, and progression between them. *Done when every enemy and open area is reachable on each map.* A unit test checks this for every map, `game-tester` checks passed, and Andy confirmed the playtest (2026-12-24).
- [ ] **M7 Polish:** art, sound, menus, difficulty, Windows export. On hold until Andy explains the new direction (see section 1), except the Windows export: a first version is in `main` since 2026-12-26 (190228e) and in testing. It was made again with siege mode on 2026-12-27. It works without Godot or .NET in headless checks. Still open: a check in a window and on another computer, the program icon, signing, a license and the credits. It has not been published.

**Later, after M7.** Andy put power-ups on hold and made the drone one of them (2026-12-24), so M3 to M5 are no longer used. Ammunition pickups are the exception and come with M2b. So are the power-ups that Jenny built and merged into `main` on 2026-12-25. Andy decided the same day that they are part of normal play; the milestone below stays open until Andy has played them. In this order:

- [ ] **Power-ups:** random placement on reachable ground, effects, timers, HUD. *Done when every effect applies and expires correctly.*
- [ ] **Drone power-up and discovery:** leash, scan radius, discovery grid, enemy spotting. *Done when unscanned areas stay hidden and spotted enemies are tracked.*
- [ ] **Overhead map:** toggle, terrain, player, drone, enemy and power-up markers. *Done when markers match world positions.*

## 6. M2 plan

Starts after the M1 playtest. The game stays playable after every task.

| # | Task | Owner | Needs | Done when |
|---|---|---|---|---|
| 1 | Move driving, turret and firing into a shared `Tank` base class and scene | movement | M1 | The player feels no difference and measures the same as M1 |
| 2 | Add the damage contract and tank hit points | cpu-char | 1 | Targets still take five hits; a tank at zero stops moving, firing and blocking |
| 3 | Add `E`, passability and `CellAt`; create `range.txt`; place three enemies | map | M1 | Every map is tested as enclosed and reachable; no `E` has a clear line to `P` |
| 4 | Spawn stationary green enemies with health bars | cpu-char | 2, 3 | One per `E`; the bar faces the camera, stays level and has one segment per hit point |
| 5 | Write the win and lose rule | cpu-char | M1 | Tests cover win, loss, the first result being final, and zero enemies |
| 6 | Show player hit points, enemies left and the result; R restarts | main session | 4, 5 | Win and forced loss both show, the world freezes, and repeated restarts are clean |
| 7 | Patrol with `AStarGrid2D` | cpu-char | 6 | Enemies do not cut corners and recover when blocked |
| 8 | See, chase and search | cpu-char | 7 | Every state change is unit tested; walls block sight; being hit triggers a search |
| 9 | Aim and attack | sr-software-dev-manager | 8 | Enemies fire only with a clear line, after a delay and with aim error; a round can be lost |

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
// Tank also has HitPoints, CurrentHitPoints and IsDestroyed. Main.EnemySeed repeats a choice of enemies and their patrols for tests.
// Shell.Launch takes the shooting Tank. Tank emits Damaged, and Destroyed once.

// Map (task 3)
IReadOnlyList<(int Column, int Row)> MapData.Enemies
bool MapData.IsPassable(int column, int row)  // false outside the map
(int Column, int Row) MapBuilder.CellAt(MapData map, Vector3 position)

// Round.cs (task 5)
enum RoundState { Playing, Won, Lost }  // the first result is final; a round with no enemies is never won
```

- Destroyed tanks are hidden and disabled, not freed, because the camera and enemies refer to the player.
- Restart reloads the scene. The pause survives a reload, so `Main._Ready` unpauses.

**Patrol (task 7):** an enemy drives to a random cell it can reach, at least 5 cells away, pauses 0.5 to 1.5 s and picks another. It turns in place at corners, and the turret leads the turn. It stops 0.8 m short of another tank. After 0.4 to 1.2 s without progress it gives up and drives somewhere else, around tanks within 6 m. `EnemyTank.SetDestination` and `FollowRoute` drive to any cell, and `SetDestination` refuses a cell that a nearby tank is on. `Main.EnemySeed` also repeats the patrols.

**Chase and search (task 8):** (first version; the present sight is in section 1) an enemy sees the player within 12 m in any direction unless a wall is between their centers. After 0.5 s in sight it chases, and stops 5 m away. When it loses sight, or is hit by the player while not chasing, it drives to the last known position or to where the shot came from. It looks around within 3 cells for 6 s, then patrols again. A search never lasts longer than 20 s. The turret points at the player or the last known position. The rules are in `EnemyMind` and `SearchRules`. All values are exported on `EnemyTank`.

**Attack (task 9):** an enemy fires during a chase, when it sees the player within 10 m, its turret has reached its aim, and no wall or other enemy is in the line of fire. It chooses a new aim error after every shot. The rules are in `Gunner`.

**Enemy types**, against 5 hits, 8 m/s and 150°/s for the player:

| Type | Hits | Speed | Hull turn |
|---|---|---|---|
| Scout | 2 | 7 m/s | 150°/s |
| Half-track | 3 | 6 m/s | 110°/s |
| Tank (the player's model) | 5 | 5 m/s | 100°/s |
| Crawler | 4 | 4 m/s | 130°/s |
| Heavy | 7 | 3 m/s | 70°/s |

**Other enemy starting values:** (first planned values; the present ones are in `docs/vehicles.md`) reload 2.0 s, turret 120°/s, sight 12 m, attack range 10 m, reaction 0.5 s, aim error up to 4°. The ranges were chosen for the old view from above. In the chase view the player can see across the whole map, so Andy judges them in the playtest. Reload was planned at 1.5 s, but a slow player then lost too often.

**Risks:** driving feel changing in task 1, tanks getting stuck on corners or each other, and difficulty being a guess until task 9.

## 7. Setup

### Windows

1. Install the .NET 10 SDK. Godot 4.8 C# projects require it.
2. Download the **.NET** build of Godot 4.8 and unzip it. Keep the `GodotSharp` folder beside the executable.
3. Set a `GODOT4` environment variable to the full path of the Godot `_console.exe`, and `GODOT4_GUI` to the main `.exe` beside it (used by F5), then restart VS Code.
4. Install the VS Code extensions C#, C# Dev Kit, godot-tools and Claude Code **in the profile that opens this folder**. Extensions are separate for each profile. "Configured debug type 'coreclr' is not supported" means the C# extension is missing from the current one.
5. In Godot, set VS Code as the external .NET editor in Editor Settings.

### Mac

1. Install the .NET 10 SDK.
2. Download the **.NET** build of Godot 4.8 for macOS, the same version as on Windows. Unzip it and move `Godot_mono.app` to an Applications folder.
3. Set `GODOT4` and `GODOT4_GUI` in `~/.zshrc`, both to the full path of `Godot_mono.app/Contents/MacOS/Godot`, then restart VS Code.
4. Follow steps 4 and 5 of the Windows setup.

### Switching between computers

- Commit and push on one computer, then pull on the other.
- After pulling, run `dotnet build` and the Godot `--import` command. `.godot/`, `bin/` and `obj/` are not in git.
- `art_reference/` is not in git either. Copy it by hand if you need it.
- Playtest milestones on Windows, the system the game is released for.

### Both systems

`project/assembly_name` in `project.godot` must match the `.csproj` file name.

## 8. Testing

- **Unit tests** cover `scripts/core/`. They are in `tests/`, which Godot ignores and the game's `.csproj` excludes.
- **Smoke test** after every change.
- **Engine checks** by `game-tester` after behavior changes. Rounds with the same seed show whether normal play has changed. A few have two possible courses (lanes, seed 4), so repeat a round that differs, on both versions, before calling it a change.
- **Human playtest** at each milestone for feel, difficulty and readability. Claude lists what needs checking.

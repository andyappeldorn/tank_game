# Tank Game

Tank shooter with a chase camera for PC: Godot 4.8 (.NET build), C#, .NET 10. Requirements, design and milestones are in `docs/PROJECT_STATUS.md`. Finish and playtest each milestone before merging work from the next.

## Commands (project root)

On Windows, in PowerShell:

```powershell
dotnet build
dotnet test tests/TankGame.Tests
& $env:GODOT4 --headless --path . --import           # after adding scenes, scripts or assets
& $env:GODOT4 --headless --path . --quit-after 120   # smoke test of the main menu, check output for errors
& $env:GODOT4 --headless --path . res://scenes/Main.tscn --quit-after 120   # smoke test of the game itself
& $env:GODOT4 --path .                               # play
```

On a Mac, in zsh, the `dotnet` commands are the same. Write `"$GODOT4"` in place of `& $env:GODOT4`, here and everywhere else in this file:

```zsh
"$GODOT4" --headless --path . --import
```

On Windows, `GODOT4` is the full path of the Godot `_console.exe`. `GODOT4_GUI` is the main `.exe` beside it, used by F5 in VS Code. On a Mac, both are the path of `Godot_mono.app/Contents/MacOS/Godot`.

The game is developed on both systems and released for Windows. Keep code, paths and tools working on both, and match upper and lower case in file paths.

## Structure

- `maps/`: text maps, 2 m per cell. `#` wall, `.` ground, `P` player start (exactly one), `E` enemy start, `T` practice target, `O` rock (stops everything), `Y` tree (blocks tanks until a shell fells it), `=` fence (blocks tanks, shells fly over). An optional first line `enemies: N` sets the normal number of enemies; without it, every start is used
- `scenes/`: Godot scenes
- `scripts/core/`: plain C# game rules with no Godot types, covered by unit tests
- `scripts/`: Godot node classes
- `tests/`: xUnit project that links `scripts/core/`; hidden from Godot by `.gdignore`

## Conventions

- Godot 4 C# APIs only. No GDScript and no Godot 3 names.
- Node classes are `partial` and match their file name. Tunable values are `[Export]` properties.
- Game rules go in `scripts/core/`; nodes handle input, physics and visuals.
- Movement and physics run in `_PhysicsProcess`.
- Children report upward with signals; parents call methods on children.
- Read input through named actions in `project.godot`.
- Defer adding or removing physics nodes inside collision callbacks.
- Physics layers: 1 walls and rocks, 2 low obstacles (fences, trees), 3 tanks, 4 pickups, 5 trees (stop shells).
- Physics interpolation is on. After placing or teleporting a node, call `ResetPhysicsInterpolation()`. Anything that follows a moving node in `_Process` uses `GetGlobalTransformInterpolated()`.
- Commit `.uid` files. Ignore `.godot/`, `bin/` and `obj/`.
- Use simple placeholder shapes until the game is fun.
- Anything that departs from the standard game flow, such as test switches, cheats, resets and skips, goes in the admin panel and nowhere else. The panel is left out of the released game.
- After every change: build with no warnings, run the unit tests and the smoke test.

## Checking changes

- After the build finishes, run independent checks in parallel (unit tests, smoke test, engine checks), but never two builds of the same project at once.
- Check behavior in the engine with a temporary GDScript outside the repo: `& $env:GODOT4 --headless --path . --script <file>`. This is the only exception to the no-GDScript rule. Keep each run under a minute and always end it with `quit()`.
- Simulate input with `Input.parse_input_event`. Run aiming checks headless, because in a window the real mouse adds its own movement. Screenshots need a window.
- A windowed run locks Andy's mouse inside its window. Right after adding `Main` to the tree, and again after every restart, set `Input.mouse_mode = Input.MOUSE_MODE_VISIBLE`; `GunEnabled` stays on. Only a check of the mouse capture itself may hold the mouse, for a few seconds. Close every test window with `quit()`.
- Headless runs cannot capture the mouse. `PlayerTank.GunEnabled` shows whether the game is taking aim and fire input.
- Place test tanks on open ground. Contact with a wall changes the result.
- Python is not installed.

## Agents

Agents in `.claude/agents/` own separate areas; each file lists what it owns. `project-manager` is the only one that acts on the feature list and starts the other agents. The one exception is `sr-software-dev-manager`, which reports to it and starts `gameplay-developer` agents for gameplay features. After a developer agent changes behavior, it has one or more `game-tester` agents check the result. Keep edits to the shared files `Main.cs`, `Main.tscn` and `project.godot` small. Agents do not commit. The main session does that when Andy asks.

## Feature list

- `docs/features.json` is the ordered list of features and their status. Its order is Andy's priority. View and edit it with `dotnet run --project tools/dashboard`, then open http://127.0.0.1:5080.
- `project-manager` starts ready features in list order and keeps the agents busy. Andy can set a feature to `in_progress` to have it built first. The main session watches the file and passes status changes on. `project-manager` starts the owner, then sets `testing` while it is checked and `done` when the checks pass.
- Read the file again just before editing, because Andy may have changed it in the dashboard.
- Agents working in a separate git worktree do not edit the list. `project-manager` updates it in the main checkout, which is the one the dashboard shows.

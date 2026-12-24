# Tank Game

Isometric tank shooter for PC: Godot 4.8 (.NET build), C#, .NET 10. Requirements, design and milestones are in `docs/PROJECT_STATUS.md`. Finish and playtest each milestone before starting the next.

## Commands (PowerShell, project root)

```powershell
dotnet build
dotnet test tests/TankGame.Tests
& $env:GODOT4 --headless --path . --import           # after adding scenes, scripts or assets
& $env:GODOT4 --headless --path . --quit-after 120   # smoke test, check output for errors
& $env:GODOT4 --path .                               # play
```

`GODOT4` is the full path of the Godot `_console.exe`. `GODOT4_GUI` is the main `.exe` beside it, used by F5 in VS Code.

## Structure

- `maps/`: text maps, 2 m per cell. `#` wall, `.` ground, `P` player start (exactly one), `T` practice target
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
- Physics layers: 1 walls, 2 water, 3 tanks, 4 pickups.
- Commit `.uid` files. Ignore `.godot/`, `bin/` and `obj/`.
- Use simple placeholder shapes until the game is fun.
- After every change: build with no warnings, run the unit tests and the smoke test.

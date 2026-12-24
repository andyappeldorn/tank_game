# Tank Game

A 3D tank shooter for Windows PCs, seen from a camera behind your tank. Drive around a walled map, aim the turret with the mouse and destroy the enemy tanks.

**The game is in development.** You can drive, shoot and win a round, but enemies do not shoot yet, so you cannot lose. There is no ready-made download. You run the game from its source with the steps below.

## What works now

- One map to play, with three enemies per round, picked at random from five types.
- Enemies take 2 to 7 hits to destroy, depending on their type. A health bar above each one shows what is left.
- Enemies patrol the map. When one sees you it chases you, and when it loses you it searches where it last saw you.
- Your hit points and the number of enemies left are on screen.
- Sounds for engines, tracks, shots, hits and explosions.

## Install and run

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the **.NET** build of [Godot 4.8](https://godotengine.org/download/archive/4.8-stable/). On the Godot page, pick the Windows download marked **.NET**. The standard Godot build cannot run C# games.

1. Install the .NET 10 SDK.
2. Unzip Godot. Keep the `GodotSharp` folder beside the Godot program.
3. Clone this repository, or download it as a ZIP and unzip it.
4. Open PowerShell in the project folder, the one that contains `project.godot`.
5. Tell PowerShell where Godot is. Use the full path of the file ending in `_console.exe`:

   ```powershell
   $env:GODOT4 = "C:\path\to\Godot_console.exe"
   ```

   This lasts until you close the window. To keep it, add `GODOT4` to your Windows environment variables.

6. Build the game and import its files. Do this the first time, and again after you update the code:

   ```powershell
   dotnet build
   & $env:GODOT4 --headless --path . --import
   ```

7. Play:

   ```powershell
   & $env:GODOT4 --path .
   ```

## Controls

| Input | Action |
|---|---|
| W / S | Drive forward / backward |
| A / D | Turn the tank left / right |
| Mouse left / right | Turn the turret |
| Left mouse button | Fire. Hold to keep firing |
| R | Play again, once the result is shown |
| Esc | Release the mouse. Click in the game to take it back |

There is no crosshair. Shells go where the barrel points, and turning the tank does not move your aim.

## Winning and losing

- **Win:** destroy every enemy.
- **Lose:** run out of hit points. You have 5. This rule is built, but enemies do not shoot yet, so nothing can damage you.
- **Play again:** about one second after the round is decided, the game freezes and shows the result. Press R for a new round on the same map, with a new random pick of enemies.

## For developers

Run the unit tests from the project folder:

```powershell
dotnet test tests/TankGame.Tests
```

The feature dashboard is a local web page that shows and edits the feature list in [docs/features.json](docs/features.json). Start it, then open http://127.0.0.1:5080. Press Ctrl+C to stop it.

```powershell
dotnet run --project tools/dashboard
```

More information:

- [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md): design, milestones, known issues and VS Code setup
- [CLAUDE.md](CLAUDE.md): code structure and conventions

## Planned

None of this is in the game yet, and plans may change.

- **Next:** enemies that shoot
- **Then:** aiming up and down, followed by three shell types chosen with keys 1 to 3: light (long range, least damage), standard, and heavy (short range, most damage)
- **After that:** more maps, menus, better art and sound, and a Windows version you can run without these setup steps
- **Later:** power-ups, including a scouting drone, and an overhead map

## License

No license has been granted. You are welcome to look at the code, but please ask before reusing it.

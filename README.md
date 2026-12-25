# Tank Game

A 3D tank shooter for Windows PCs, seen from a camera behind your tank. Drive around a walled map, aim the turret with the mouse and destroy the enemy tanks.

**The game is in development.** You can play full rounds against enemies that shoot back. There is no ready-made download. You run the game from its source with the steps below.

## What works now

- A main menu where you choose a map and a tank.
- Three tanks: Scout (3 hits, fast), Standard (5 hits) and Heavy (8 hits, slow).
- Play with the mouse, the keyboard or both, and change the keys on the Controls page.
- Power-up icons on the map, for testing. Driving over one takes it, but it does nothing yet.
- Three maps, played in order: basic with 3 enemies, town with 4 and lanes with 5. Enemies are picked at random from five types. There is also a practice range without enemies.
- Enemies take 2 to 7 hits to destroy, depending on their type. A health bar above each one shows what is left.
- Enemies patrol the map. When one sees you it chases you, and when it loses you it searches where it last saw you.
- Enemies shoot when they can see you within about 10 m.
- Brick walls to hide behind.
- Your hit points and the number of enemies left are on screen.
- Sounds for engines, tracks, shots, hits and explosions.

## Install and run

You can run the game from source on Windows or a Mac. You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the **.NET** build of [Godot 4.8](https://godotengine.org/download/archive/4.8-stable/). On the Godot page, pick the download for your system marked **.NET**. The standard Godot build cannot run C# games.

### Windows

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

### Mac

1. Install the .NET 10 SDK.
2. Unzip Godot and move `Godot_mono.app` to your Applications folder.
3. Clone this repository, or download it as a ZIP and unzip it.
4. Open Terminal in the project folder, the one that contains `project.godot`.
5. Tell Terminal where Godot is:

   ```zsh
   export GODOT4="/Applications/Godot_mono.app/Contents/MacOS/Godot"
   ```

   This lasts until you close the window. To keep it, add the line to `~/.zshrc`.

6. Build the game and import its files. Do this the first time, and again after you update the code:

   ```zsh
   dotnet build
   "$GODOT4" --headless --path . --import
   ```

7. Play:

   ```zsh
   "$GODOT4" --path .
   ```

## Controls

| Input | Action |
|---|---|
| W / S | Drive forward / backward |
| A / D | Turn the tank left / right |
| Mouse left / right, or arrow keys left / right | Turn the turret |
| Left mouse button or Space | Fire. Hold to keep firing |
| R | Play the same map again, once the result is shown |
| T | Go to the next map, after a win |
| Esc | Pause and open the menu: resume, restart, controls, main menu or quit |
| P | Pause and open the test panel: hover over the tab at the left edge. P again plays on |

These are the normal controls. Change them under **Controls** in the main menu or the pause menu. Your changes are saved on your own computer, and **Reset to defaults** undoes them.

There is no crosshair. Shells go where the barrel points, and turning the tank does not move your aim.

## Winning and losing

- **Win:** destroy every enemy.
- **Lose:** run out of hit points. You have 3, 5 or 8, depending on your tank, and each enemy hit takes one.
- **Play again:** about one second after the round is decided, the game freezes and shows the result. Press R for a new round on the same map, with a new random pick of enemies.
- **Next map:** after a win, press T. After the last map, T starts over at the first. Progress is not saved when you close the game.

## For developers

Run the unit tests from the project folder:

```powershell
dotnet test tests/TankGame.Tests
```

The test panel (P) changes how the game behaves: how far enemies see, whether they fire, whether you can be destroyed, the map, and the number of enemies (up to 5). It can also bring back all enemies in the middle of a round. Settings are not saved, and exported release builds leave the panel out.

The feature dashboard is a local web page that shows and edits the feature list in [docs/features.json](docs/features.json). Start it, then open http://127.0.0.1:5080. Press Ctrl+C to stop it.

```powershell
dotnet run --project tools/dashboard
```

More information:

- [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md): design, milestones, known issues and VS Code setup
- [CLAUDE.md](CLAUDE.md): code structure and conventions

## Planned

None of this is in the game yet, and plans may change.

- **Next:** aiming up and down, with three shell types on keys 1 to 3: heavy (short range, most damage), standard, and light (long range, least damage). Each round starts with a limited number, and pickups on the map add more
- **After that:** enemies that see farther while standing still, better art and sound, and a Windows version you can run without these setup steps
- **Later:** power-ups that do something, including a scouting drone, and an overhead map

## Credits

Wall textures: [PSX Style Walls & Fences](https://valsekamerplant.itch.io/psx-style-walls-fences) by valsekamerplant (CC0).

## License

No license has been granted. You are welcome to look at the code, but please ask before reusing it.

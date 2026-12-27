# Tank Game

A 3D tank shooter for Windows PCs, seen from a camera behind your tank. Drive around a walled map, aim the turret with the mouse or the keyboard and destroy the enemy tanks.

**The game is in development.** You can play full rounds against enemies that shoot back. There is no ready-made download. You run the game from its source with the steps below.

## What works now

- Siege, the main game and the first choice in the menu: drive a long route to the goal, past enemies that hide behind buildings, rocks and hills. All tanks can drive over the hills. Trees block the way until you shoot them down, and shells fly over fences. You have 3 lives, and checkpoints along the way. Keep off the red strips at the sides.
- A main menu where you choose a mode, a map and a tank, and a pause menu.
- Three tanks: Scout (3 hit points, fast), Standard (5) and Heavy (8, slow). All three have the same shells.
- Play with the mouse, the keyboard or both, and change the keys on the Controls page.
- Three maps for the other modes, played in order: basic with 3 enemies, town with 4 and lanes with 5. Enemies are picked at random from five types.
- Three types of shell that fall as they fly: heavy (4 damage, slowest), standard (2) and light (1, fastest). You start each round with 3, 10 and 20 of them, and pickups on the map add more.
- Enemies have 2 to 7 hit points, depending on their type. A health bar above each one shows what is left.
- Enemies patrol the map. When one sees you it chases you, and when it loses you for 5 seconds it searches where it last saw you.
- Enemies see 10 m in every direction. One that stands still for 1.5 seconds sees up to 24 m ahead, along its turret. One that chases you sees 30 m in every direction. They shoot when they can see you within about 10 m.
- Brick walls to hide behind.
- Your hit points, your shells and the number of enemies left are on screen.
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

## Make a Windows version to share

This makes a copy of the game that runs without Godot or .NET. The settings are in `export_presets.cfg`.

1. Install the export templates once. In the Godot editor, choose **Editor > Manage Export Templates** and download the ones for your version.
2. In the project folder, in PowerShell:

   ```powershell
   New-Item -ItemType Directory -Force dist
   & $env:GODOT4 --headless --path . --export-release Windows dist/TankGame.exe
   ```

3. Share the whole `dist` folder, for example as a ZIP. `TankGame.exe` needs the files beside it. It is about 185 MB.

The test settings are not in this version. Windows may warn about an unknown publisher, because the game is not signed.

## Controls

| Input | Action |
|---|---|
| W / S | Drive forward / backward |
| A / D | Turn the tank left / right |
| Mouse left / right, or left / right arrow | Turn the turret |
| Mouse up / down, or up / down arrow | Raise / lower the gun |
| 1 / 2 / 3 | Load heavy / standard / light shells |
| Left mouse button or Space | Fire. Hold to keep firing |
| M | Drop a mine behind the tank. You earn one for every 2 enemies destroyed |
| R | Play the same map again, once the result is shown |
| T | Go to the next map, after a win |
| Esc | Pause menu: go on, restart, change controls, test settings, main menu or quit |

These are the normal keys. You can change them, except Esc, under **Controls** in the main menu or the pause menu. Your changes are saved on your own computer, and **Reset to defaults** undoes them.

A dim line shows the path of the loaded shell, and a dot shows where it would strike. Shells fall as they fly, so raise the gun for far targets. The line is gone while you have no shells of the loaded type. Turning the tank does not move your aim.

## Game modes

Choose one in the main menu.

- **Siege:** drive to the goal at the end of a long route, with enemies hiding along the way. You have 3 lives and go on at the last checkpoint. The best five scores are saved on your own computer.
- **Elimination:** destroy every enemy on the map.
- **Survival:** destroyed enemies are replaced, and you score points until you are destroyed. Finish a map with 10 kills, then press T for the next one. After the last map the first one comes back at the next level, with one more enemy at once and more kills to finish. The best five scores are saved on your own computer.

| Tank | Scout | Half-track | Crawler | Standard | Heavy |
|---|---|---|---|---|---|
| Points | 20 | 30 | 40 | 50 | 70 |

The green cross on a survival map repairs your tank. Enemies can take it too.

## Winning and losing in elimination

- **Win:** destroy every enemy.
- **Lose:** run out of hit points. You have 3, 5 or 8, depending on your tank, and each enemy hit takes one.
- **Play again:** about one second after the round is decided, the game freezes and shows the result. Press R for a new round on the same map, with a new random pick of enemies.
- **Next map:** after a win, press T. After the last map, T starts over at the first. Progress is not saved when you close the game.

## For developers

Run the unit tests from the project folder:

```powershell
dotnet test tests/TankGame.Tests
```

**Test settings** in the pause menu change how the game behaves: how far enemies see, whether they fire, whether you can be destroyed, the map (also a practice range without enemies), and the number of enemies (up to 5). In a siege, choosing a map and **New round** plays that map instead, and **Back to normal** returns to the siege. The page can also bring back all enemies in the middle of a round. Settings are not saved, and exported release builds leave them out.

The feature dashboard is a local web page that shows and edits the feature list in [docs/features.json](docs/features.json). Start it, then open http://127.0.0.1:5080. Press Ctrl+C to stop it.

```powershell
dotnet run --project tools/dashboard
```

More information:

- [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md): design, milestones, known issues and VS Code setup
- [docs/vehicles.md](docs/vehicles.md): pictures and values of every tank
- [docs/powerups.md](docs/powerups.md): pictures and descriptions of the power-ups, and ideas for more
- [CLAUDE.md](CLAUDE.md): code structure and conventions

## Planned

None of this is in the game yet, and plans may change.

- **Next:** raising the gun with the keyboard, sound and display settings, better art and sound, and a Windows version you can run without these setup steps
- **Later:** power-ups, including a scouting drone, and an overhead map

## Credits

Wall textures: [PSX Style Walls & Fences](https://valsekamerplant.itch.io/psx-style-walls-fences) by valsekamerplant (CC0).

## License

No license has been granted. You are welcome to look at the code, but please ask before reusing it.

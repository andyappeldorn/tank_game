# Merge notes: work done on the Mac, 2026-12-24

For whoever merges this into `main`. Delete this file and `docs/feature-entries.json` when done.

## What to merge

Merge only `power-ups`. The branches build on each other, so it contains all of them:

| Branch | Adds |
|---|---|
| `mac-support` | Mac setup in the documents, and `.gitattributes` for line endings |
| `keyboard-aim` | Arrow keys turn the turret, Space fires; `docs/feature-entries.json` |
| `keymap-menu` | Controls page: keys, mouse buttons and aiming speeds, saved on the player's computer |
| `main-menu` | Main menu with map selection, and a pause menu on Esc |
| `tank-selection` | Scout, Standard and Heavy |
| `power-ups` | Test power-up icons without effects, the README and these notes |

## Steps

1. Commit all unfinished work to its own branch and push it.
2. If you already cherry-picked some of these commits, you can still merge. The history then shows them twice, and lines changed since may conflict.
3. Merge:

   ```powershell
   git fetch
   git switch main
   git pull
   git merge origin/power-ups
   dotnet build
   dotnet test tests/TankGame.Tests
   & $env:GODOT4 --headless --path . --import
   ```

4. Run both smoke tests in `CLAUDE.md`, and play a round.
5. Merge `main` into each unfinished branch, one at a time: `work/shells-and-pickups`, then `work/sight-cone`. Both exist only on the Windows PC.

## Tested on the Mac

- Every branch builds without warnings and passes its unit tests.
- `power-ups` already contains `main` at `37e8687`, with the conflicts in `README.md` and `Main.cs` resolved. Together they build without warnings and pass all 180 unit tests and the engine checks of the menus, controls, tanks, icons, T key and Reset enemies. If `main` is still at that commit, the merge has no conflicts.
- Not tested: Windows, and the work that is not on GitHub.

## One change to how the maps work

`main` kept the reached map in `Main._reachedMap`, and the menu kept the chosen one in `BattleChoice.MapPath`. They are now one value, `BattleChoice.MapPath`, so a map chosen in the menu counts, T goes on from it, and the menu shows the map reached. `_reachedMap` is gone. T is on the Controls page.

## Where unfinished work may conflict

| File | What changed here | Keep |
|---|---|---|
| `project.godot` | Main scene is now `MainMenu.tscn`; `fire` also has Space; new `aim_left` and `aim_right` | Both sides |
| `scripts/PlayerTank.cs` | Two exports, and arrow key aim after `Drive(...)` | Both sides |
| `scripts/Main.cs` | `_Ready` uses the chosen tank, map and controls and places the icons; new `UseChosenTank` and `ConnectPauseMenu` | Both sides. `UseChosenTank()` must run before `_player` is set |
| `scenes/Main.tscn` | New `PowerUpPlacer`, and `PauseMenu` as the last node | Both sides. `PauseMenu` must stay last, so that it gets Esc first |
| `README.md`, `CLAUDE.md`, `docs/PROJECT_STATUS.md` | Controls, menus, Mac setup, a second smoke test | Both sides |

## Work to connect afterwards

- **Vertical aim:** add up and down actions on the arrow keys, and list them in `PlayerControls.Names`.
- **Shell types:** list keys 1 to 3 in `PlayerControls.Names`. Give each tank its own ammunition; the main menu says "Unlimited" for all.
- **Ammunition pickups:** on the first physics tick the player's body is still at the middle of the map, so a pickup there is taken from afar. `PowerUp.cs` waits until the second tick.
- **Result screen:** it always says "Press R" and "Press T", even if the player changed those keys.
- **For Andy to know:** the status document says no large features start before the new direction. The three tanks and the power-up icons were asked for by Jenny and go further than the key mapping and menus it expects.
- **`docs/PROJECT_STATUS.md`:** its "What works now" list does not cover this work yet. In `docs/powerups.md`, power-ups are no longer fully on hold.
- **Feature list:** copy the entries from `docs/feature-entries.json` into `docs/features.json`. Set `add-power-up-dots-to-test-hitting-a-power-up` to `testing`.

## Known

The smoke test of the game often ends with 10 leaked instances and 2 resources in use. They are the engine and track sounds, and `main` does the same.

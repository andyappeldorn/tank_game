# Power-ups

Every power-up considered so far, for Andy to edit. **Built:** speed, shield, power, fire rate and repair. They are part of normal play (Andy, 2026-12-25). Two are on the map at a time, more on larger maps, and in survival one more, which is always a repair. A switch in the admin panel turns them off. Mines are built too and are always on. Andy confirmed on 2026-12-25 that they stay. The rest waits.

## Two kinds

Andy's plan (2026-12-24):

- **Found:** appear at random places around the map. A tank drives over them to collect them.
- **Earned:** given for progress in destroying enemies.

The mine is earned. The other built ones are found. For the rest this is not decided yet.

## What they look like

These are the built ones as they appear in the game. The numbers are in the list below.

| On the map | Power-up | Description | While it works |
|---|---|---|---|
| <img src="images/powerups/map-speed.png" width="120" alt="Two yellow arrows pointing up"> | **Speed** | Two yellow arrows. The tank drives faster for a while. | <img src="images/powerups/enemy-speed.png" width="48" alt="Yellow arrows on a black square"> above an enemy |
| <img src="images/powerups/map-shield.png" width="120" alt="Blue shield"> | **Shield** | A blue shield. It blocks the next few hits completely, or runs out after a while. | <img src="images/powerups/shield-bubble.png" width="120" alt="Tank inside a see-through blue bubble"> around any tank |
| <img src="images/powerups/map-power.png" width="120" alt="Red star with eight points"> | **Power** | A red star. The tank's shells do more damage for a while. | <img src="images/powerups/enemy-power.png" width="48" alt="Red star on a black square"> above an enemy |
| <img src="images/powerups/map-fire-rate.png" width="120" alt="Three white shells side by side"> | **Fire rate** | Three white shells. The gun fires faster for a while. | <img src="images/powerups/enemy-fire-rate.png" width="48" alt="Three white shells on a black square"> above an enemy |
| <img src="images/powerups/map-repair.png" width="120" alt="Green cross"> | **Repair** | A green cross. It gives back lost hit points at once. | Nothing, because it works at once |
| <img src="images/powerups/map-mine.png" width="120" alt="Black disc with a red light on top"> | **Mine** | A black disc with a red light, dropped by the player. An enemy that drives over it is damaged and cannot drive for a while. | <img src="images/powerups/enemy-frozen.png" width="48" alt="Light blue snowflake on a black square"> above the frozen enemy |

## List

Status is one of: **Built** (works, see below), **Wanted** (Andy asked for it), **Idea** (Andy's idea, to be discussed), **Proposed** (suggested by Claude, not confirmed), **Dropped**.

| Power-up | Kind | What it does | Lasts | Status | Notes |
|---|---|---|---|---|---|
| Speed | Found | Tank drives 1.3 times as fast | 10 s | Built | |
| Shield | Found | Blocks 3 hits, however strong | 10 s or 3 hits | Built | Blue bubble around the tank |
| Power | Found | Shells do 1.5 times the damage, rounded up | 10 s | Built | Heavy 6, standard 3, light 2. Enemy shells 2 |
| Fire rate | Found | Gun fires 1.5 times as fast | 10 s | Built | Uses up shells as usual |
| Drone | ? | Hovers near the player, reveals the map and finds enemies | ? | Wanted | See below |
| Longer barrel | ? | Makes aiming easier | ? | Idea | |
| Aiming line | ? | Projects a line a short distance from the gun | ? | Idea | |
| Mines | Earned | An enemy that drives over one loses 1 hit point and cannot drive or turn for 5 s | Until used | Built | Always on. One for every 2 kills, 3 held at most. See below |
| Repair | Found | Gives back 2 hit points, up to the maximum | Instant | Built | An undamaged tank leaves it on the map |

A "?" means it is not decided.

## How the built ones work

Chosen by Jenny (2026-12-24) as starting values to try. All numbers have sliders in the admin panel. The normal values are in `scripts/core/PowerUpValues.cs`.

- Two lie on the map at a time on basic, town and lanes. Larger maps have more, in step with their size, up to 8 (Andy, 2026-12-25). The slider in the admin panel sets an exact number instead. The kinds are random. One repeats only when all five are on the map, and then as evenly as possible. A taken one is replaced somewhere else after 20 s, never where ammunition lies.
- The player and enemies can take them. Enemies do so when they happen to drive over one and do not look for them.
- Different kinds work together. Taking an active one again restarts its time and does not make it stronger.
- The player sees a bar with the time left for each. Enemies show small icons above their health bars.
- Nothing carries over to the next round.

## Mines

Chosen by Jenny and confirmed by Andy (2026-12-25). The numbers have sliders in the admin panel. The normal values are in `scripts/core/MineValues.cs`.

- Every 2 kills earn a mine, also kills by a mine. With 3 in hand, kills do not count toward the next one.
- M drops one behind the tank, nearer when a wall is there. The key can be changed.
- Only enemies set mines off. They do not see or avoid them. A frozen enemy still aims and fires, and shows a snowflake above its health bar.
- A shield blocks a mine completely and loses one hit. A second mine starts the 5 s again.
- Mines lie there until used or until the map ends. A round starts with none.

## Drone

- Hovers within a short range of the player. Starting value: 8 m.
- Reveals the map and enemies around it as it scans. Starting value: 10 m.
- What it finds fills in an overhead map that the player can open and close.

## To decide

1. Are the values of the built ones right? Andy decided on 2026-12-25 that they are part of normal play.
2. Drone: does it fly by itself or does the player steer it? Can enemies shoot it down? What happens to the revealed map when it runs out?
3. Which other power-ups are found, which are earned, and can any be both?
4. How are others earned (a mine takes 2 kills): a number of enemies destroyed, points by enemy type, or destroying several in a row?
5. Does an earned power-up start at once, or does the player keep it and choose when to use it?
6. Does progress toward an earned power-up carry over to the next round or map?

## New ideas

-

# Vehicles

Every tank in the game, with its normal values. The pictures are taken from the game at the same scale, so sizes can be compared. Blue tanks are the player's, green ones are enemies.

## Player tanks

Chosen in the main menu.

| | Tank | Hit points | Speed | Hull turn |
|---|---|---|---|---|
| <img src="images/vehicles/player-scout.png" width="260" alt="Blue scout: small, four wheels, one gun"> | **Scout** | 3 | 10 m/s | 150°/s |
| <img src="images/vehicles/player-standard.png" width="260" alt="Blue standard tank: tracks, one gun"> | **Standard** | 5 | 8 m/s | 150°/s |
| <img src="images/vehicles/player-heavy.png" width="260" alt="Blue heavy tank: large, tracks, two gun barrels"> | **Heavy** | 8 | 5 m/s | 150°/s |

All three carry the same shells and can fire every 0.5 s:

| Shell | At the start | Damage | Shell speed |
|---|---|---|---|
| Heavy | 3 | 4 | 16 m/s |
| Standard | 10 | 2 | 22 m/s |
| Light | 20 | 1 | 30 m/s |

## Enemy tanks

The game picks their types at random. Points count in survival mode.

| | Tank | Hit points | Speed | Hull turn | Points |
|---|---|---|---|---|---|
| <img src="images/vehicles/enemy-scout.png" width="260" alt="Green scout: small, four wheels, one gun"> | **Scout** | 2 | 7 m/s | 150°/s | 20 |
| <img src="images/vehicles/enemy-half-track.png" width="260" alt="Green half-track: wheels in front, tracks behind, open back"> | **Half-track** | 3 | 6 m/s | 110°/s | 30 |
| <img src="images/vehicles/enemy-crawler.png" width="260" alt="Green crawler: round body on four separate track units, gun with several barrels"> | **Crawler** | 4 | 4 m/s | 130°/s | 40 |
| <img src="images/vehicles/enemy-standard.png" width="260" alt="Green standard tank: tracks, one gun"> | **Standard** | 5 | 5 m/s | 100°/s | 50 |
| <img src="images/vehicles/enemy-heavy.png" width="260" alt="Green heavy tank: large, tracks, two gun barrels"> | **Heavy** | 7 | 3 m/s | 70°/s | 70 |

All enemies fight and see alike:

| | |
|---|---|
| Damage per shell | 1 |
| Time between shots | 2 s |
| Turret turn | 120°/s |
| Fires from | up to 10 m away |
| Aim error | up to 4° to either side |
| Sees in every direction | 10 m |
| Sees along its turret | up to 24 m, after standing still for 1.5 s |
| Sees while chasing | 30 m in every direction |
| Keeps chasing without seeing you | 5 s |

Walls block their sight.

## Where the values are

The scenes in `scenes/enemies/`, `scenes/player/` and `scenes/PlayerTank.tscn` hold what differs between tanks. Values shared by all are in `scripts/Tank.cs` and `scripts/EnemyTank.cs`, and those of shells in `scenes/shells/`. Update this page when they change.

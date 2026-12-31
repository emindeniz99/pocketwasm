# Scripts of a whole game, on a phone

2027-01-01, the engines and the core of main at 8192d22d: QuickJS-ng 0.18 with our changes, Lua 5.5.1. A Moto G Play 2024, Unity 6000.6.7f1, a release build with IL2CPP, 27 °C. The times of [the page before](2026-12-31-scripts-of-a-whole-game.md) were calculated from steps. Here [the same scripts](2027-01-01-a-whole-game-on-a-phone/Whole.cs.txt) ran with a clock, twice ([first](2027-01-01-a-whole-game-on-a-phone/moto-1.txt), [second](2027-01-01-a-whole-game-on-a-phone/moto-2.txt)). The tables have the first run where the two say the same. The steps are the same as there, but for less than two in a hundred in some lines.

**The calculated times hold.** A step takes 9 to 14 ns on this phone, as that page says, and most of what a script does lies between 11 and 13.

## Many scripts: the started file

Five files, 455 KB. ms, the first time in the app and then:

| | As text | Started ahead |
|---|---:|---:|
| Read and check the `.wasm` | 28 to 29, then 21 | 29 to 32, then 29 |
| Start the engine | 33 to 40, then 14 to 17 | 6 to 8 |
| Read the scripts | 794 to 810, then 768 to 814 | 0 |
| **All** | **856 to 879, then 805 to 854** | **36 to 39** |

The first script that calls into them takes 9 to 14 ms more. **So a game with this many scripts starts some 0.8 s earlier,** and downloads 311 KB more, by the sizes of the page before.

## Calls

| JavaScript | Calculated, µs | On the phone, µs |
|---|---:|---:|
| `game.add(2, 3)` | 8 | 6.7 |
| `game.hero.heal(1)` | 20 | 20.5 |
| `hero.heal(1)`, `hero` in a variable | 8 | 6.6 |
| set a text; visible; a place | 10; 8; 8 | 9.1; 6.6; 6.7 |
| fetch a part and set its text | 20 | 21.4 |
| 200 numbers as a list; as bytes | 250; 13 | 178; 9.8 |
| C# calls `tick(dt)`; `drag(x, y)` | 9; 10 | 10.4; 11.2 |
| C# calls a function by its number | 34 | 36.6 |
| C# asks for a row of three fields | 49 | 53 |
| one row of a table in C#, as JSON | 190 | 191 |

The four calls that C# makes are 8 to 15 % slower than calculated: each is so short that what stands around it counts.

A window with 100 parts: 4.6 ms with the parts kept, 9.0 to 10.5 with each fetched anew, 1.5 for 100 texts in one call. The first time it takes 0.2 to 1 ms more.

## Large tables

| Rows with eight fields | 1,000 | 5,000 | 25,000 |
|---|---:|---:|---:|
| `JSON.parse`, calculated | 0.2 s | 0.9 s | 4.6 s |
| `JSON.parse`, on the phone | 0.18 s | 0.87 s | 4.2 s |
| One `Collect()`, calculated | 9 ms | 41 ms | 201 ms |
| One `Collect()`, on the phone | 5.6 ms | 25 ms | 125 ms |
| Worst of 6,000 frames that make 40 circles | 19 ms | 113 ms | 497 ms |
| The same with `Collect()` every 1,500 frames | 18 ms | 80 ms | 0.6 ms |
| Worst of 6,000 frames without circles | 2.2 ms | 2.1 ms | 2.2 ms |
| Lua: the table; its worst frame with circles | 0.19 s; 7 ms | 0.93 s; 8 ms | 4.6 s; 14 ms |

**A collection is faster than its steps say:** 8 ns a step and not 13. So a frame in which it comes is a third shorter than the page before has it. The worst frame is the one with the most steps; the phone itself added no longer one but for 2 ms here and there.

## Memory that comes back

A script makes 60,000 rows and forgets them:

| | QuickJS | Lua |
|---|---:|---:|
| The engine holds, before and after `Collect()` | 18.4, then 0.4 MB | 21.5, then 0.3 MB |
| The process grows by | 20 MB | 23 MB |
| Right behind `Collect()` | the same | the same |
| After ten collections of C# | 1 MB above the start | 1 MB above the start |
| That `Collect()` | 0.9 ms | **330 ms** |

**The memory goes back to the phone,** as it did on x64. Lua had not cleaned up by itself yet, so its first `Collect()` has all of the 60,000 rows to do, and holds the game for a third of a second: behind a loading screen, as the comment of the method says.

## Not looked at

Python, a phone that is warm, scripts that are called for the first time in the middle of a frame, and QuickJS-ng 0.19 without our changes for speed, which is to become the engine: these numbers have to be taken anew with it.

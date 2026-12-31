# A second switch in the main loop, written by a script

**Copies of the `switch` behind the eight most common cells, `full`, take 9 % less time on the Moto, 5 % less on an iPad with an M5 and 11 % less on an M2 Pro,** on the mean of 20 programs, in builds with the settings of a new project. An APK grows by 1.2 KB. The loop stays written once in C#, and a script makes the copies.

| Time against the loop of today | Moto | iPad | M2 Pro |
|---|---:|---:|---:|
| all 20 programs | **0.91** | **0.95** | **0.89** |
| the 11 scripts, with "JS events" | 0.90 | 0.95 | 0.92 |
| the 8 programs in C | 0.91 | 0.96 | 0.84 |
| all 20, each loop in an app of its own | 0.90 | 0.96 | 0.91 |
| all 20, with "Faster (smaller) builds" | 0.91 | **1.02** | **1.02** |

Counted and timed on a PC:

| | today | with 8 copies |
|---|---:|---:|
| Jumps that are taken, ARM64 `-Os`, QuickJS | 100 | **73** |
| the same with `-O3` | 100 | **92** |
| Instructions, ARM64 `-Os` / `-O3`, QuickJS | 100 | 105 / 109 |
| Time on x64, 25 programs | 100 | **106** |
| Time in .NET 10 / Mono, the editor | 100 | 102 / 99 |
| Bytes in a game, zipped | | +0.3 to +1.1 KB |

**Recommendation:** take `full` for iOS and Android. The line was 5 % on the Moto and the iPad together, and it is 7 %. On x64 it costs 6 %, so a PC, .NET and the editor keep the loop of today. A game with "Faster (smaller) builds" gains the same on Android and loses 2 % on Apple's chips; but with that setting the loop of today already takes 1.2 to 1.4 times as long, so who wants speed does not take it.

---

## Why a second switch

On ARM64 clang writes one indirect jump for the whole loop. Each cell ends with a jump to that place, and from there goes the next one. The [report from the devices](2026-12-26-combined-form-on-devices.md) found that Apple's large cores wait there for more than half of the time. It put the `switch` once more behind 8 cells, in the C++ that il2cpp writes: 18 and not 9 % less time on the M2, 35 and not 31 % on the Moto. The package may not touch that C++, so this does it in C#.

[twice.py](2026-12-27-a-second-switch-from-csharp/twice.py) reads `Store.Run` and writes the next step again behind the cells that it is told. The eight are `AddConst`, `i32.load`, `i32.add`, `Copy`, `i32.xor`, `BrIfNot`, `Const` and `i32.load8_u`: 52 % of all cells that run in the loads. They are the same as on the devices.

## The shapes

- **full:** the whole `switch` behind each of the 8 cells. All cases are labels in the large one.
- **sixteen:** the same behind 16, one of them the place where all jumps end.
- **few:** behind each of the 8 a `switch` that knows only these, and goes to the large one with all others.
- **front:** a small loop in front of the large one. C# has no jump into a `switch` from outside, so it has bodies of its own, and only for the 7 cells that do not jump.

| Against the loop of today | `-Os`: instructions, full | jumps, full | jumps, sixteen | `-O3`: instructions, full | jumps, full | jumps, sixteen |
|---|---:|---:|---:|---:|---:|---:|
| C loop 6000 | 0.95 | **0.39** | 0.37 | 1.05 | **0.70** | 0.62 |
| C fib 14 | 1.05 | **0.74** | 0.72 | 1.15 | **0.97** | 0.99 |
| C sort 150 | 1.02 | **0.70** | 0.63 | 1.06 | **0.89** | 0.86 |
| C planets 50 | 1.01 | **0.72** | 0.74 | 1.06 | **1.08** | 1.09 |
| QuickJS small-script | 1.05 | **0.73** | 0.68 | 1.09 | **0.92** | 0.89 |
| Lua small-script | 1.05 | **0.73** | 0.67 | 1.10 | **0.92** | 0.88 |
| Event offer | 0.99 | **0.73** | 0.74 | 1.05 | **0.96** | 1.01 |
| Event hunt | 0.99 | **0.72** | 0.73 | 1.06 | **0.97** | 1.01 |

Counted by [jumps.sh](2026-12-27-a-second-switch-from-csharp/jumps.sh) with qemu. 1.00 is the loop of today, at 2166c9df.

**few and front are out.** `front` runs more instructions everywhere and takes more jumps in seven of eight. `few` saves jumps at `-Os`, but fewer than `full`, for more instructions, and at `-O3` it takes more of them in seven of eight. Here at `-Os`:

| | instructions, few | jumps, few | instructions, front | jumps, front |
|---|---:|---:|---:|---:|
| C loop 6000 | 1.09 | 0.53 | 1.26 | 0.97 |
| C fib 14 | 1.15 | 1.01 | 1.20 | 1.04 |
| C sort 150 | 1.09 | 0.85 | 1.26 | 1.06 |
| C planets 50 | 1.06 | 0.83 | 1.44 | 1.33 |
| QuickJS small-script | 1.15 | 0.96 | 1.29 | 1.15 |
| Lua small-script | 1.15 | 0.96 | 1.27 | 1.13 |
| Event offer | 1.06 | 0.84 | 1.33 | 1.18 |
| Event hunt | 1.06 | 0.83 | 1.33 | 1.18 |

| | full | few | front | sixteen |
|---|---:|---:|---:|---:|
| Time on x64, `bench/layouts.sh` | 1.06 | 1.17 | 1.29 | 1.11 |
| .NET 10, [editor.sh](2026-12-27-a-second-switch-from-csharp/editor.sh) | 1.02 | 1.12 | 1.14 | 1.07 |
| Mono, the same | 0.99 | 1.00 | 1.05 | 0.99 |
| Bytes, High, `-O3` / `-Os` | +626 / +1,114 | +249 / +972 | -82 / +78 | +325 / +1,702 |
| Bytes, Minimal, `-O3` / `-Os` | +705 / +320 | +588 / +409 | +166 / -108 | +326 / +1,559 |
| `Store.Run` in IL, 9,553 bytes today | 26,059 | 10,738 | 10,137 | 42,405 |
| clang for `PocketWasm.cpp`, 1.3 s today | 1.6 s | 1.2 s | 1.2 s | 1.9 s |

- **x64 loses** because clang already writes the jump behind each cell there. A copy only adds code.
- **.NET 10** has a limit from which on it no longer optimizes a method, 60,000 bytes of IL if nobody changed it; that number was not checked here. The times show that sixteen copies are below.
- **The time of il2cpp itself** was not measured alone.

## How sure this is

- **A single count of jumps depends on luck.** Between two states of the core today the loop with `-O3` went from 4.16 to 3.57 million jumps in QuickJS, with the same one indirect jump: clang had laid out the cases in another order. So 8 % at `-O3` says little, and 27 % at `-Os` more.
- **The clang here is not that of the NDK or of Xcode.**
- **qemu counts and does not time.** The copies add instructions, and only a processor says what a jump is worth: [here](#on-the-devices).
- `full` and `sixteen` pass the official tests of 3.0, those of `test/Spec/own`, 2,250 random modules and `test/Safety`, on .NET.

## On the devices

[players.sh](2026-12-27-a-second-switch-from-csharp/players.sh)` OUT` makes one Unity project with the core five times, each in a namespace of its own, so one app compares them. Its first lines have the commands to build, start and read it. It built at the first try with Unity 6000.3.27f2, from 4d7f8222c. A Moto G Play 2024 with Android 14, an iPad Pro 11" with an M5 and iPadOS 27.2.1, and a Mac with an M2 Pro that runs the iPad's app. IL2CPP, ARM64, Release, Minimal, "Faster runtime". The Moto had three starts of each shape, the others four or five, in turns. The first column of each device is in ms, the others are parts of it:

| | Moto: today, ms | full | sixteen | few | front | iPad: today, ms | full | sixteen | few | front | M2 Pro: today, ms | full | sixteen | few | front |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| C loop | 95.5 | 0.74 | 0.90 | 0.64 | 0.78 | 12 | 0.98 | 0.91 | 0.92 | 0.99 | 22.7 | 0.82 | 0.82 | 0.83 | 0.83 |
| C fib | 7.68 | 1.00 | 1.01 | 1.20 | 1.24 | 1.02 | 1.00 | 1.02 | 1.33 | 1.28 | 2.22 | 0.80 | 0.82 | 1.06 | 1.10 |
| C sieve | 31.5 | 1.02 | 1.06 | 1.17 | 1.23 | 3.66 | 0.98 | 1.01 | 1.34 | 1.29 | 9.48 | 0.68 | 0.62 | 0.89 | 1.00 |
| C planets | 16 | 1.09 | 0.94 | 1.10 | 1.21 | 1.82 | 0.87 | 0.84 | 0.98 | 1.30 | 3.77 | 0.91 | 0.84 | 0.96 | 1.09 |
| C matrix | 25.4 | 0.85 | 0.97 | 1.28 | 1.08 | 2.82 | 1.01 | 1.00 | 1.34 | 1.39 | 6.35 | 0.81 | 0.82 | 1.10 | 1.01 |
| C checksum | 22.8 | 0.85 | 0.86 | 0.79 | 1.25 | 2.2 | 0.94 | 0.87 | 0.99 | 1.46 | 5.28 | 0.95 | 0.71 | 0.95 | 1.21 |
| C sort | 11.1 | 0.92 | 0.94 | 1.05 | 1.15 | 1.45 | 0.90 | 0.96 | 1.03 | 1.11 | 2.74 | 0.91 | 0.86 | 0.97 | 1.11 |
| C particles | 15.2 | 0.84 | 0.96 | 1.03 | 0.93 | 1.83 | 1.01 | 1.02 | 1.26 | 1.25 | 3.76 | 0.91 | 0.83 | 1.05 | 1.08 |
| QuickJS starts | 41.1 | 0.95 | 0.95 | 1.00 | 0.97 | 6.43 | 0.99 | 1.00 | 1.04 | 1.03 | 9.2 | 1.00 | 1.02 | 1.00 | 0.99 |
| JS fib(20) | 131 | 0.81 | 0.80 | 0.96 | 0.90 | 13.1 | 0.94 | 0.92 | 1.15 | 1.27 | 22.8 | 0.93 | 0.94 | 1.12 | 1.14 |
| JS 20,000 objects | 787 | 0.91 | 0.91 | 1.03 | 0.99 | 80.7 | 0.95 | 0.95 | 1.20 | 1.27 | 134 | 0.92 | 0.95 | 1.10 | 1.15 |
| JS entities | 28 | 0.87 | 0.86 | 1.02 | 0.98 | 3.36 | 0.93 | 0.93 | 1.11 | 1.16 | 5.55 | 0.91 | 0.93 | 1.08 | 1.12 |
| JS vectors | 26 | 0.91 | 0.91 | 1.03 | 1.01 | 2.96 | 0.94 | 0.93 | 1.16 | 1.20 | 4.77 | 0.92 | 0.95 | 1.11 | 1.13 |
| JS particles | 14.5 | 0.90 | 0.86 | 1.06 | 1.04 | 1.72 | 0.92 | 0.95 | 1.09 | 1.18 | 3.16 | 0.91 | 0.90 | 1.05 | 1.16 |
| JS path | 23 | 0.94 | 0.93 | 1.06 | 1.06 | 2.9 | 0.95 | 0.97 | 1.06 | 1.14 | 4.88 | 0.93 | 1.05 | 1.03 | 1.08 |
| JS events | 40.8 | 0.94 | 0.95 | 1.07 | 1.07 | 4.57 | 0.95 | 0.95 | 1.17 | 1.21 | 8.18 | 0.90 | 1.15 | 0.98 | 1.00 |
| JS inventory | 19.8 | 0.91 | 0.91 | 1.05 | 1.02 | 2.31 | 0.98 | 1.02 | 1.10 | 1.15 | 3.94 | 0.92 | 1.06 | 1.01 | 0.99 |
| JS results | 22.1 | 0.93 | 0.93 | 1.04 | 1.04 | 2.54 | 0.95 | 0.94 | 1.14 | 1.18 | 4.11 | 0.90 | 1.06 | 1.07 | 1.09 |
| JS behaviour | 6.73 | 0.89 | 0.87 | 1.02 | 0.98 | 0.847 | 0.92 | 0.91 | 1.06 | 1.09 | 1.4 | 0.90 | 0.92 | 1.06 | 1.09 |
| JS parse | 19.9 | 0.94 | 0.96 | 1.10 | 1.13 | 3.29 | 0.98 | 1.11 | 0.93 | 0.81 | 5.45 | 0.95 | 1.10 | 0.92 | 0.76 |
| **the 8 programs in C** | 1 | **0.91** | 0.95 | 1.01 | 1.10 | 1 | **0.96** | 0.95 | 1.14 | 1.25 | 1 | **0.84** | 0.79 | 0.97 | 1.05 |
| **the 11 scripts** | 1 | **0.90** | 0.90 | 1.04 | 1.02 | 1 | **0.95** | 0.96 | 1.10 | 1.14 | 1 | **0.92** | 1.00 | 1.05 | 1.06 |
| **all 20** | 1 | **0.91** | 0.92 | 1.02 | 1.05 | 1 | **0.95** | 0.96 | 1.11 | 1.18 | 1 | **0.89** | 0.91 | 1.01 | 1.05 |

- **All results are the same** in the five shapes. Between the fastest and the slowest start of a shape lie up to 2 % on the Moto, 4 % on the iPad and 5 % on the M2.
- **`few` and `front` are out here too:** neither wins on the mean of all 20. Only JS parse is fastest with `front` on Apple's chips, 0.76 and 0.81.
- **`sixteen` is no better than `full`** for more code: 0.92, 0.96 and 0.91 for all 20.
- **It is not the luck of one app.** `one`, `full` and on the Moto `sixteen` ran again, each alone in an app: 0.90 on the Moto (3 starts), 0.96 on the iPad (10), 0.91 on the M2 (6). Single programs differ more than the mean does.

**"Faster (smaller) builds"**, the other value of *IL2CPP Code Generation*:

| All 20 programs | Moto | iPad | M2 Pro |
|---|---:|---:|---:|
| the loop of today with it, against today without it | 1.39 | 1.36 | 1.23 |
| `full` against today, both with it, in one app | 0.91 | 1.02 | 1.02 |
| the same, each in an app of its own | 0.87 | 1.02 | 1.01 |

So this setting costs a quarter to two fifths of the speed, far more than any shape wins. Why the copies win nothing there on Apple's chips I did not look at.

**The APK**, one shape in each, bytes more than the same project without a core:

| | today | full | sixteen | few | front |
|---|---:|---:|---:|---:|---:|
| Faster runtime | 212,436 | +1,236 | +1,456 | +848 | -12 |
| Faster (smaller) builds | 203,792 | +1,028 | +1,104 | +512 | -60 |

These builds have all of the engine and no component of Unity's package.

## One call from C#, on the Moto

The module of [the phones' own engines](2026-12-27-the-phones-own-engines.md), median of 1,000 turns of 1,000 calls, three to four starts that agree to 1 %:

| The core at | a call of `add`, µs | a call that calls C# and comes back |
|---|---:|---:|
| 3f604e49a | 0.140 | 0.245 |
| 76fd64a19, before the count for the thread | 0.158 | 0.261 |
| 60d8dda7a, depth and steps count for the thread | 0.242 | 0.323 |
| 740508558, the cheaper call, and 4d7f8222c | 0.200 | 0.299 |

**The cheaper call wins 17 % there. The count for the thread had cost 84 ns, not the 17 of a PC,** and half of that is still there. An app that makes a hundred calls in a frame pays 4 µs for it.

## How it stays honest in the source

It is in the core since the evening of 2026-12-27, on top of [the fewer cells](2026-12-27-fewer-cells.md).

1. `Store.Run` in `Interpreter.cs` stays the only loop that anybody edits. [tools/twice.py](../../tools/twice.py) writes `LoopTwice.cs` from it, and the first line of that file says so.
2. Both files have the same condition, which the script copies: Android, iOS, tvOS and visionOS take the made one, but not the editor. `WASM_SECOND_SWITCH` gives it to any build, for tests. `WASM_NO_SECOND_SWITCH` takes it out, and is a tick on the page of settings.
3. `tools/checks.py` makes the file again and fails when it is another one. When the script cannot read the loop any more, it says that and does not leave an old file.
4. `test/check.sh` and `test/il2cpp.sh` run the official tests, the random modules and `test/Safety` with both loops. `test/Faults/plant.py twice` plants the faults of the main loop into the made one, and five that only a copy can have.

**The eight cells are the same as before.** After the fewer cells, `ConstHigh`, `CopyTwo` and `GlobalGet` run more often than `i32.xor`, `BrIfNot` and `i32.load8_u`. So three choices were counted again, against the loop with fewer cells:

| ARM64, `-Os` / `-O3` | the eight of the devices | the eight that run most now | all eleven |
|---|---:|---:|---:|
| Taken jumps, QuickJS | **68 / 85** | 70 / 87 | 69 / 86 |
| Taken jumps, Lua | **66 / 85** | 68 / 86 | 67 / 88 |
| Taken jumps, event `hunt` | 79 / 102 | **78 / 99** | 80 / 101 |
| Instructions, QuickJS | **103 / 107** | 104 / 108 | 105 / 110 |
| Instructions, event `hunt` | **100 / 104** | 103 / 107 | 104 / 108 |

The tick costs 0.8 to 1.4 KB of a download with stripping Minimal and 0.2 to 0.5 KB with High, in four measurements of `tools/sizes.py`.

No other choice is better by 3 %, so the devices were not asked again. **Their times above are of the core before the fewer cells.** On top of those the second `switch` still takes 5 to 10 % off programs in C and 7 to 10 % off scripts in QuickJS: [the last round](2026-12-27-the-last-round.md).

## What was not done

- An iPhone, and an Android phone with other cores than the Moto's.
- The two events in the table of jumps. In the players 'JS events' stands for them.
- Another choice of cells than by how often they run. The pairs in `bench/profile.py` could choose better.

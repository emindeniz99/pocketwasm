# WaaS with Burst, and modules as C#, in real players

2026-12-27. The programs of [bench/programs/Loads.cs](../../bench/programs/Loads.cs) in players that Unity 6000.3.27f2 built with the settings of a new project: IL2CPP, ARM64, Release, stripping Minimal, "Faster runtime". The core at b24d2dcaf with [cells of 8 bytes](2026-12-27-second-look-at-the-cells.md), without any tick, and at 7dad04949 before them. On a Moto G Play 2024 with Android 14, an iPad Pro 11" with an M5 and iPadOS 27.2.1, and a Mac with an M2 Pro.

- **The new form of the core is worth most on the phone:** the old one takes 1.42 times as long there, 1.20 times on the iPad and 1.10 on the Mac, on the mean of 18 programs.
- **[WaaS](https://github.com/ruccho/WaaS) 0.5.0 with Burst now takes 1.25 times as long as this core on the phone, 1.14 on the iPad and 1.16 on the Mac.** Against the core before it was the faster one on the phone, at 0.88. Some programs in C it still runs faster, such as fib on all three. Without Burst it takes 1.4 to 1.6 times as long.
- **It is much slower at two things:** calls through a table take 8 to 12 times as long, and QuickJS starts in 566 ms on the phone, where this core needs 41.
- **Modules as C# are 6 to 8 times as fast for scripts,** on all three. It was 9 with the interpreter before: that one got faster, the C# did not.

## WaaS

The first column of each device is this core in ms, best of several rounds. The others say how many times as long the same takes: "before" is this core at 7dad04949. Less than 1 is faster.

| | Moto, ms | before | WaaS, Burst | WaaS, no Burst | iPad, ms | before | WaaS, Burst | WaaS, no Burst | M2 Pro, ms | before | WaaS, Burst | WaaS, no Burst |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| C loop | 79.8 | 1.97 | 1.71 | 1.87 | 11.9 | 0.97 | 1.25 | 1.21 | 21.3 | 1.13 | 1.07 | 1.17 |
| C fib | 9.09 | 1.07 | 0.79 | 1.68 | 1.04 | 0.94 | 0.75 | 1.82 | 2.33 | 0.90 | 0.72 | 1.39 |
| C sieve | 31.2 | 1.83 | 1.09 | 1.73 | 3.7 | 1.47 | 0.99 | 1.48 | 9.21 | 1.29 | 1.11 | 1.36 |
| C planets | 17.4 | 1.70 | 2.01 | 2.16 | 1.79 | 1.41 | 1.74 | 1.86 | 3.82 | 1.20 | 1.88 | 1.69 |
| C matrix | 38.9 | 1.22 | 0.75 | 0.91 | 2.99 | 1.54 | 0.91 | 1.04 | 6.62 | 1.17 | 1.00 | 1.07 |
| C checksum | 20.7 | 1.70 | 1.23 | 1.66 | 2.06 | 1.33 | 1.15 | 1.34 | 5.4 | 1.01 | 1.14 | 1.13 |
| C sort, with indirect calls | 12.7 | 1.49 | 11.94 | 8.71 | 1.39 | 1.23 | 9.46 | 7.69 | 2.81 | 1.12 | 7.84 | 6.09 |
| C particles | 17.9 | 1.28 | 0.81 | 1.03 | 1.91 | 1.25 | 1.00 | 1.14 | 3.81 | 1.08 | 0.99 | 1.06 |
| QuickJS starts | 41.2 | 1.07 | 13.73 | 12.59 | 6.56 | 1.02 | 9.55 | 9.67 | 9.61 | 1.02 | 9.68 | 9.52 |
| JS fib(20) | 136 | 1.35 | 1.46 | 1.64 | 13.2 | 1.25 | 1.54 | 1.76 | 23.3 | 1.11 | 1.48 | 1.59 |
| JS 20,000 objects | 802 | 1.34 | 1.47 | 1.78 | 82.5 | 1.15 | 1.32 | 1.69 | 138 | 1.05 | 1.29 | 1.59 |
| JS entities | 28.5 | 1.42 | 1.34 | 1.67 | 3.4 | 1.14 | 1.11 | 1.46 | 5.7 | 1.07 | 1.14 | 1.41 |
| JS vectors | 26.3 | 1.38 | 1.34 | 1.68 | 2.96 | 1.17 | 1.15 | 1.55 | 4.9 | 1.05 | 1.17 | 1.46 |
| JS particles | 15.4 | 1.41 | 1.03 | 1.35 | 1.79 | 1.20 | 0.95 | 1.28 | 3.23 | 1.08 | 0.98 | 1.21 |
| JS path | 24.1 | 1.39 | 1.45 | 1.76 | 2.98 | 1.17 | 1.25 | 1.58 | 5.06 | 1.11 | 1.27 | 1.49 |
| JS events | 41.9 | 1.33 | 1.35 | 1.76 | 4.71 | 1.13 | 1.16 | 1.62 | 8.52 | 1.15 | 1.25 | 1.51 |
| JS inventory | 20 | 1.33 | 1.47 | 1.81 | 2.4 | 1.14 | 1.26 | 1.60 | 3.99 | 1.13 | 1.32 | 1.55 |
| JS results | 22.6 | 1.35 | 1.30 | 1.68 | 2.57 | 1.15 | 1.11 | 1.52 | 4.17 | 1.06 | 1.15 | 1.44 |
| JS behaviour | 6.92 | 1.40 | 1.21 | 1.54 | 0.845 | 1.17 | 1.09 | 1.43 | 1.43 | 1.08 | 1.06 | 1.33 |
| JS parse | 20.2 | 1.34 | 1.46 | 1.84 | 3.38 | 1.18 | 1.20 | 1.48 | 5.53 | 1.16 | 1.22 | 1.43 |
| **Mean, without C sort and the start** | 1 | **1.42** | **1.25** | **1.61** | 1 | **1.20** | **1.14** | **1.47** | 1 | **1.10** | **1.16** | **1.37** |
| **the 8 programs in C** | 1 | **1.50** | **1.51** | **1.89** | 1 | **1.25** | **1.41** | **1.71** | 1 | **1.11** | **1.39** | **1.52** |
| **the 11 scripts** | 1 | **1.37** | **1.34** | **1.68** | 1 | **1.17** | **1.18** | **1.54** | 1 | **1.10** | **1.21** | **1.45** |
| **all 20** | 1 | **1.40** | **1.58** | **1.94** | 1 | **1.19** | **1.41** | **1.76** | 1 | **1.10** | **1.42** | **1.63** |

- **All results are the same** in all engines and on the three devices.
- The Moto had three starts of each engine, the iPad and the Mac five, in turns. A cell is the median of the starts. Between the slowest and the fastest start of an engine lie 1 % on the Moto, 3 to 4 % on the iPad and 5 % on the Mac. WaaS without Burst ran on the Moto and the Mac some hours before the rest.
- The layout of an app moves single programs: in the app of the next table, the same core takes 132 ms for C loop on the Moto and not 80, and 25 for C matrix and not 39. The means of the two apps differ by 1 to 3 %.
- WaaS says itself whether the loop of Burst runs (`NativeInterpreter.IsAvailable`): it did, in each start of that column.
- Without Burst, WaaS runs a loop in C# that IL2CPP compiles. Its DLL from NuGet, which [speed.md](2026-12-26-speed.md) measures on a PC, has only that one.
- WaaS checks and translates all functions of a module when it loads it, this core checks all and translates one at its first call. That is the start of QuickJS.
- The five scripts of JZ are not in the players. WaaS cannot run two of them.

### What each adds to an APK

Four equal projects, KB of 1,000 bytes more than the one without an engine, with the core at 7dad04949:

| | APK |
|---|---:|
| this core, Full | 207 |
| WaaS | 1,598 |
| WaaS and Burst | 1,895 |

[speed.md](2026-12-26-speed.md#what-each-adds-to-a-game) says 1,610 for WaaS by il2cpp on Linux, so its way to measure is right. WaaS has the Component Model in this, and this core has it not: it adds some 100.

## Modules as C#

[tools/to-csharp](../../tools/to-csharp/README.md): all 10 functions of the programs in C, and the 226 functions of QuickJS in which 99 % of the steps ran in nine small games. In brackets: how many times as fast.

| ms | Moto: interpreted | as C# | iPad: interpreted | as C# | M2 Pro: interpreted | as C# |
|---|---:|---:|---:|---:|---:|---:|
| C loop | 132 | 3.45 (38.3) | 12.6 | 2.97 (4.2) | 22.2 | 3.1 (7.2) |
| C fib | 8.29 | 0.566 (14.6) | 1.06 | 0.121 (8.7) | 2.29 | 0.283 (8.1) |
| C sieve | 30.5 | 6.17 (4.9) | 3.7 | 1.21 (3.1) | 9.16 | 1.58 (5.8) |
| C planets | 17.6 | 2.06 (8.5) | 1.75 | 0.235 (7.5) | 3.81 | 0.302 (12.6) |
| C matrix | 24.7 | 2.96 (8.3) | 2.79 | 0.454 (6.1) | 6.4 | 0.578 (11.1) |
| C checksum | 22.5 | 1.18 (19.1) | 2.08 | 0.574 (3.6) | 5.36 | 0.662 (8.1) |
| C sort, with indirect calls | 13.2 | 1.74 (7.6) | 1.35 | 0.406 (3.3) | 2.82 | 0.532 (5.3) |
| C particles | 13.8 | 1.61 (8.6) | 1.82 | 0.192 (9.5) | 3.72 | 0.273 (13.6) |
| QuickJS starts | 40.1 | 31.7 (1.3) | 6.5 | 6.22 (1.0) | 9.61 | 8.22 (1.2) |
| JS fib(20) | 128 | 18.9 (6.8) | 13 | 2.09 (6.2) | 23 | 3.38 (6.8) |
| JS 20,000 objects | 788 | 105 (7.5) | 81.4 | 11 (7.4) | 137 | 17.7 (7.7) |
| JS entities | 28.2 | 3.96 (7.1) | 3.38 | 0.531 (6.4) | 5.73 | 0.774 (7.4) |
| JS vectors | 25.9 | 3.89 (6.7) | 2.99 | 0.428 (7.0) | 4.87 | 0.663 (7.3) |
| JS particles | 14.4 | 2.44 (5.9) | 1.73 | 0.314 (5.5) | 3.21 | 0.474 (6.8) |
| JS path | 23.3 | 3.71 (6.3) | 2.94 | 0.382 (7.7) | 5.04 | 0.61 (8.3) |
| JS events | 41 | 6.01 (6.8) | 4.76 | 0.584 (8.2) | 8.31 | 0.908 (9.1) |
| JS inventory | 19.7 | 3.35 (5.9) | 2.36 | 0.329 (7.2) | 3.94 | 0.511 (7.7) |
| JS results | 22.2 | 3.47 (6.4) | 2.57 | 0.354 (7.3) | 4.13 | 0.522 (7.9) |
| JS behaviour | 6.75 | 1.08 (6.3) | 0.845 | 0.123 (6.9) | 1.41 | 0.189 (7.4) |
| JS parse | 19.9 | 4.08 (4.9) | 3.41 | 0.369 (9.2) | 5.46 | 0.547 (10.0) |
| **the 8 programs in C**, mean |  | **11.2** |  | **5.3** |  | **8.5** |
| **the 11 scripts**, mean |  | **6.4** |  | **7.1** |  | **7.8** |
| **all 20**, mean |  | **7.4** |  | **5.7** |  | **7.4** |

The iPad gains least for programs in C, and nothing at the start of QuickJS.

Both columns are one app with `WASM_COMPILED`, which attaches the C# or does not. The times of the first program in C differ most from start to start on the iPad and the Mac, because the processor is not at full speed yet.

## The Mac runs the iPad's app

No editor here has the module for Mac players with IL2CPP. So the app for iOS ran on the Mac by itself, as the App Store offers iPad apps to Macs with an M chip: the same machine code as on an iPad, on the M2 Pro, with no simulator. A player for macOS was not built. Burst does not run in the simulator of iOS.

## Repeat it

```sh
docs/research/scripts/in-real-players/make.sh OUT   # fetches WaaS at v0.5.0 from its repository, and makes three projects
```

The head of [make.sh](scripts/in-real-players/make.sh) says how to build and start them, and [table.py](scripts/in-real-players/table.py) makes the tables from the lines `BENCH` of the log. Nothing of WaaS or Burst is in this repository.

- WaaS needs `System.Runtime.CompilerServices.Unsafe.dll` in the project, as its page on the installation says. The script fetches it.
- An iOS app gets no arguments from Unity, on an iPad and on a Mac, so it takes the next engine at each start. On a Mac the three apps have one name and count together.

## Not tried

- An iPhone. WaaS with its own programs in Rust and MoonBit, and its calls between C# and a module.
- Android's "Faster (smaller) builds", other levels of Burst, and the tick "Faster main loop" of this core, which [makes scripts and C a quarter faster on the Moto](2026-12-27-the-faster-loop-in-real-builds.md) and is not in this state.

# WaaS with Burst, and modules as C#, in real players

2026-12-27. The programs of [bench/programs/Loads.cs](../../bench/programs/Loads.cs) in players that Unity 6000.3.27f2 built with the settings of a new project: IL2CPP, ARM64, Release, stripping Minimal, "Faster runtime". The core at 7dad04949, without any tick. On a Moto G Play 2024 with Android 14, and on a Mac with an M2 Pro.

- **[WaaS](https://github.com/ruccho/WaaS) 0.5.0 with Burst is about as fast as this core.** On the mean of 18 programs it takes 12 % less time on the phone, up to 41 % less for programs in C, and 3 % more on the Mac. Without Burst it takes 13 and 26 % more.
- **It is much slower at two things:** calls through a table take 6 to 8 times as long, and QuickJS starts in 606 ms on the phone, where this core needs 44.
- **Modules as C# are 9 times as fast for scripts on both devices,** and more for programs in C on the phone. So "7 to 10 times" holds on a phone.

## WaaS

In brackets: how many times as long as this core. Less than 1 is faster.

| ms | Moto: this core | WaaS, Burst | WaaS, no Burst | M2 Pro: this core | WaaS, Burst | WaaS, no Burst |
|---|---:|---:|---:|---:|---:|---:|
| C loop | 158 | 137 (0.87) | 149 (0.95) | 24.3 | 21.9 (0.90) | 24.9 (1.03) |
| C fib | 9.79 | 7.19 (0.73) | 15.3 (1.56) | 2.08 | 1.67 (0.80) | 3.25 (1.56) |
| C sieve | 57.1 | 34 (0.59) | 54 (0.95) | 11.7 | 9.87 (0.84) | 12.5 (1.07) |
| C planets | 29.6 | 35.6 (1.20) | 37.6 (1.27) | 4.5 | 6.47 (1.44) | 6.46 (1.43) |
| C matrix | 47.5 | 29.3 (0.62) | 35.2 (0.74) | 7.71 | 6.46 (0.84) | 7.06 (0.92) |
| C checksum | 35.3 | 25.5 (0.72) | 34.5 (0.98) | 5.38 | 5.93 (1.10) | 6.09 (1.13) |
| C sort, with indirect calls | 18.8 | 144 (7.66) | 110 (5.86) | 3.11 | 19.8 (6.38) | 17.1 (5.50) |
| C particles | 22.8 | 14.6 (0.64) | 18.5 (0.81) | 4.11 | 3.71 (0.90) | 4.04 (0.98) |
| QuickJS starts | 44.2 | 606 (13.71) | 519 (11.74) | 9.48 | 90.7 (9.56) | 91.4 (9.64) |
| JS fib(20) | 184 | 206 (1.11) | 222 (1.20) | 25.4 | 33.1 (1.30) | 37 (1.46) |
| JS 20,000 objects | 1,083 | 1,191 (1.10) | 1,424 (1.32) | 143 | 172 (1.20) | 219 (1.53) |
| JS entities | 40.5 | 37.6 (0.93) | 47.4 (1.17) | 6.01 | 6.3 (1.05) | 8.03 (1.34) |
| JS vectors | 36.5 | 34.5 (0.95) | 44.1 (1.21) | 5.15 | 5.46 (1.06) | 7.13 (1.38) |
| JS particles | 21.9 | 15.9 (0.73) | 20.9 (0.96) | 3.44 | 3.14 (0.91) | 3.91 (1.13) |
| JS path | 33.6 | 34.7 (1.03) | 42.5 (1.26) | 5.6 | 6.29 (1.12) | 7.53 (1.34) |
| JS events | 55.9 | 56.3 (1.01) | 73.6 (1.32) | 9.78 | 10.4 (1.06) | 12.8 (1.31) |
| JS inventory | 26.5 | 29 (1.09) | 36.2 (1.36) | 4.44 | 5.05 (1.14) | 6.19 (1.39) |
| JS results | 30.5 | 29.2 (0.96) | 38 (1.25) | 4.34 | 4.64 (1.07) | 6.02 (1.39) |
| JS behaviour | 9.7 | 8.38 (0.86) | 10.6 (1.10) | 1.51 | 1.49 (0.98) | 1.9 (1.26) |
| JS parse | 27.1 | 29.4 (1.08) | 37.1 (1.37) | 6.31 | 6.46 (1.02) | 7.91 (1.25) |
| **Mean of the ratios, without C sort and the start** | 1 | **0.88** | **1.13** | 1 | **1.03** | **1.26** |
| **the 8 programs in C** | 1 | **1.00** | **1.25** | 1 | **1.21** | **1.39** |
| **the 11 scripts** | 1 | **0.98** | **1.22** | 1 | **1.08** | **1.34** |
| **all 20** | 1 | **1.13** | **1.38** | 1 | **1.26** | **1.50** |

- **All results are the same** in all engines and on both devices.
- The Moto had three starts of each engine, the Mac seven, in turns. A cell is the median of the starts, and each start gives the best of several rounds. Between the slowest and the fastest start lie 1 % on the Moto and 5 % on the Mac.
- WaaS says itself whether the loop of Burst runs (`NativeInterpreter.IsAvailable`): it did, in each start of that column.
- Without Burst, WaaS runs a loop in C# that IL2CPP compiles. Its DLL from NuGet, which [speed.md](2026-12-26-speed.md) measures on a PC, has only that one.
- WaaS checks and translates all functions of a module when it loads it, this core checks all and translates one at its first call. That is the start of QuickJS.
- The five scripts of JZ are not in the players. WaaS cannot run two of them.

### What each adds to an APK

Four equal projects, KB of 1,000 bytes more than the one without an engine:

| | APK |
|---|---:|
| this core, Full | 207 |
| WaaS | 1,598 |
| WaaS and Burst | 1,895 |

[speed.md](2026-12-26-speed.md#what-each-adds-to-a-game) says 1,610 for WaaS by il2cpp on Linux, so its way to measure is right. WaaS has the Component Model in this, and this core has it not: it adds some 100.

## Modules as C#

[tools/to-csharp](../../tools/to-csharp/README.md): all 10 functions of the programs in C, and the 226 functions of QuickJS in which 99 % of the steps ran in nine small games. In brackets: how many times as fast.

| ms | Moto: interpreted | as C# | M2 Pro: interpreted | as C# |
|---|---:|---:|---:|---:|
| C loop | 175 | 3.44 (50.9) | 23.9 | 3.5 (6.8) |
| C fib | 10.2 | 0.557 (18.3) | 2.02 | 0.302 (6.7) |
| C sieve | 65.4 | 6.15 (10.6) | 11.5 | 1.68 (6.8) |
| C planets | 27.3 | 2.08 (13.1) | 4.46 | 0.331 (13.5) |
| C matrix | 41.6 | 2.96 (14.0) | 7.67 | 0.604 (12.7) |
| C checksum | 36 | 1.18 (30.6) | 5.41 | 0.722 (7.5) |
| C sort, with indirect calls | 18.6 | 1.74 (10.7) | 3.08 | 0.555 (5.5) |
| C particles | 24.2 | 1.61 (15.0) | 4.03 | 0.294 (13.7) |
| QuickJS starts | 43.5 | 31.6 (1.4) | 9.5 | 7.92 (1.2) |
| JS fib(20) | 179 | 19 (9.4) | 25.2 | 3.31 (7.6) |
| JS 20,000 objects | 1,066 | 107 (10.0) | 143 | 17 (8.4) |
| JS entities | 39.2 | 3.95 (9.9) | 5.96 | 0.755 (7.9) |
| JS vectors | 35.7 | 3.86 (9.2) | 5.13 | 0.651 (7.9) |
| JS particles | 21.2 | 2.43 (8.7) | 3.44 | 0.466 (7.4) |
| JS path | 32.9 | 3.78 (8.7) | 5.69 | 0.594 (9.6) |
| JS events | 55.3 | 6.1 (9.1) | 10.2 | 0.874 (11.6) |
| JS inventory | 26.4 | 3.4 (7.8) | 4.53 | 0.506 (8.9) |
| JS results | 30.1 | 3.44 (8.8) | 4.48 | 0.519 (8.6) |
| JS behaviour | 9.49 | 1.08 (8.8) | 1.5 | 0.187 (8.0) |
| JS parse | 26.8 | 4.22 (6.4) | 6.47 | 0.533 (12.1) |
| **the 8 programs in C**, mean |  | **17.5** |  | **8.6** |
| **the 11 scripts**, mean |  | **8.7** |  | **8.8** |
| **all 20**, mean |  | **10.5** |  | **7.9** |

On the Moto, two small loops in C gain most, 51 and 31 times. I suppose that clang makes something simpler of them, and did not look. Without these two the programs in C are 13 times as fast.

Both columns are one app with `WASM_COMPILED`, which attaches the C# or does not. The Mac's times for the first program in C differ from start to start, 2.4 to 3.5 ms as C#, because its processor is not at full speed yet.

## The Mac is an iPad here

No editor here has the module for Mac players with IL2CPP. So the app for iOS ran on the Mac by itself, as the App Store offers iPad apps to Macs with an M chip: the same machine code as on an iPad, on the M2 Pro, with no simulator. A player for macOS was not built. Burst does not run in the simulator of iOS.

## Repeat it

```sh
docs/research/scripts/in-real-players/make.sh OUT   # fetches WaaS at v0.5.0 from its repository, and makes three projects
```

The head of [make.sh](scripts/in-real-players/make.sh) says how to build and start them, and [table.py](scripts/in-real-players/table.py) makes the tables from the lines `BENCH` of the log. Nothing of WaaS or Burst is in this repository.

- WaaS needs `System.Runtime.CompilerServices.Unsafe.dll` in the project, as its page on the installation says. The script fetches it.
- An iOS app on a Mac gets no arguments, so it takes the next engine at each start. The three apps have one name and count together.

## Not tried

- An iPhone or iPad: the iPad was locked. WaaS with its own programs in Rust and MoonBit, and its calls between C# and a module.
- Android's "Faster (smaller) builds", other levels of Burst, and the tick "Faster main loop" of this core, which [makes scripts and C a quarter faster on the Moto](2026-12-27-the-faster-loop-in-real-builds.md) and is not in this state.

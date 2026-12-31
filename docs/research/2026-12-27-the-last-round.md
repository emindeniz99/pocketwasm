# The last round on the phones

2026-12-27, the core at dc33eef22, on a Moto G Play 2024 with Android 14, an iPad Pro 11" with an M5 and iPadOS 27.2.1, and an M2 Pro. Unity 6000.3.27f2, IL2CPP, Release, stripping level Minimal, "Faster runtime": what a new project has.

**Both changes of the main loop are worth it on all three devices.** Scripts in QuickJS take 18 to 20 % less time than before, those in Lua 11 to 17 %, and events 1 to 6 %.

| Time, mean of the ratios | Moto | iPad | M2 Pro |
|---|---:|---:|---:|
| **`fewer` / `before`:** pairs of instructions in one cell | | | |
| the 8 programs in C | 0.99 | 0.95 | 0.89 |
| 5 events | 0.99 | 0.99 | 0.96 |
| 11 scripts in QuickJS | **0.91** | **0.88** | **0.86** |
| 4 scripts in Lua | 0.97 | 0.91 | 0.90 |
| **`both` / `fewer`:** and the `switch` once more | | | |
| the 8 programs in C | **0.90** | **0.95** | **0.90** |
| 5 events | 0.95 | 1.00 | 1.00 |
| 11 scripts in QuickJS | **0.90** | **0.93** | **0.93** |
| 4 scripts in Lua | 0.86 | 0.98 | 0.95 |
| **`both` / `before`** | | | |
| the 8 programs in C | 0.89 | 0.90 | 0.81 |
| 5 events | 0.94 | 0.99 | 0.96 |
| 11 scripts in QuickJS | **0.82** | **0.82** | **0.80** |
| 4 scripts in Lua | 0.83 | 0.89 | 0.86 |

- **`fewer` alone has one loser that counts.** The program `loop`, whose taken jumps rose by 38 %, takes 14 % longer on the Moto and 13 % on the iPad, and 9 % less on the M2. The second `switch` turns that round: 0.72 and 0.87 of `before`.
- **What `both` does not repair:** `fib` on the iPad takes 5 % longer than before, and the starts of the two overlap. Nothing else is slower by more than 1 %.
- **Events gain little.** They run 11.9 % fewer cells, and that is worth 4 % on the M2 and 1 % on the Moto and the iPad. The second `switch` gives the Moto 5 % more, and the other two nothing. A run of three days takes 1 to 1.7 ms on the iPad and 7 to 12 on the Moto. It holds a new instance and all answers of the game in C# as well. How much of it is the loop was not measured.

**The whole trial: 23 of 23 parts right on the iPad, 22 of 23 on the Moto.** The one is a test and not the engine: [below](#the-whole-trial).

---

## How the three states were timed

`before` is 4fedb3909, `fewer` is 5645aaf97, `both` is dc33eef22, all three in one app that [players.sh](2026-12-27-a-second-switch-from-csharp/players.sh) made. `both` got its loop by itself, from the `UNITY_ANDROID` and `UNITY_IOS` of the build. Five starts of each by turns, on the Moto each round in another order. A number is the median of the starts, and a start has the best of several rounds. The results of all programs were the same in all states.

For the M2 the iPad's apps ran on the Mac. That app has no event of `tools/scripts`: "JS events" is a script in QuickJS. [events.py](2026-12-27-the-last-round/events.py) makes a second app of the first one, with the five events and Lua from `bench/programs/Work.cs`. [table.py](2026-12-27-the-last-round/table.py) reads both.

`fewer` and `both` as parts of `before`:

| | Moto: before, ms | fewer | both | iPad: before, ms | fewer | both | M2 Pro: before, ms | fewer | both |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| C loop | 98.6 | 1.14 | 0.72 | 10.6 | 1.13 | 0.87 | 20 | 0.91 | 0.91 |
| C fib | 8.3 | 0.98 | 1.00 | 1.02 | 1.00 | 1.05 | 2.15 | 0.97 | 0.83 |
| C sieve | 30.6 | 0.92 | 1.01 | 3.63 | 0.91 | 0.95 | 8.83 | 0.94 | 0.67 |
| C planets | 16.9 | 0.95 | 0.95 | 1.81 | 0.91 | 0.89 | 3.66 | 0.95 | 0.88 |
| C matrix | 26.3 | 0.98 | 0.83 | 2.82 | 0.87 | 0.83 | 6.13 | 0.74 | 0.67 |
| C checksum | 25.1 | 0.97 | 0.91 | 2.1 | 0.87 | 0.90 | 5.11 | 0.80 | 0.84 |
| C sort | 11.5 | 1.05 | 0.97 | 1.37 | 1.03 | 0.90 | 2.67 | 0.98 | 0.85 |
| C particles | 15 | 0.98 | 0.76 | 1.89 | 0.88 | 0.83 | 3.6 | 0.89 | 0.83 |
| QuickJS starts | 39.5 | 1.01 | 0.96 | 6.47 | 0.97 | 0.97 | 8.83 | 0.99 | 0.98 |
| JS fib(20) | 126 | 0.91 | 0.76 | 13 | 0.85 | 0.80 | 21.9 | 0.88 | 0.80 |
| JS 20,000 objects | 786 | 0.91 | 0.82 | 80.9 | 0.88 | 0.82 | 129 | 0.86 | 0.80 |
| JS entities | 28.1 | 0.90 | 0.78 | 3.33 | 0.86 | 0.79 | 5.33 | 0.85 | 0.78 |
| JS vectors | 25.8 | 0.92 | 0.83 | 2.95 | 0.86 | 0.81 | 4.58 | 0.86 | 0.79 |
| JS particles | 14.3 | 0.89 | 0.77 | 1.7 | 0.88 | 0.80 | 2.99 | 0.82 | 0.75 |
| JS path | 22.9 | 0.91 | 0.83 | 2.85 | 0.89 | 0.83 | 4.71 | 0.86 | 0.80 |
| JS events | 40.5 | 0.92 | 0.87 | 4.62 | 0.87 | 0.81 | 7.85 | 0.85 | 0.82 |
| JS inventory | 19.6 | 0.92 | 0.85 | 2.31 | 0.91 | 0.87 | 3.76 | 0.90 | 0.86 |
| JS results | 22.1 | 0.91 | 0.84 | 2.54 | 0.88 | 0.81 | 3.89 | 0.86 | 0.79 |
| JS behaviour | 6.69 | 0.90 | 0.79 | 0.836 | 0.86 | 0.77 | 1.33 | 0.85 | 0.76 |
| JS parse | 19.7 | 0.94 | 0.89 | 3.31 | 0.91 | 0.90 | 5.23 | 0.90 | 0.90 |

Between the fastest and the slowest start of a state lie 0.6 to 3 %, as the median over the programs, and 7 % for `fewer` on the M2.

An event with its code there, and "first" from the bytes of the module on:

| | Moto: before, ms | fewer | both | iPad: before, ms | fewer | both | M2 Pro: before, ms | fewer | both |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| event offer | 6.67 | 0.96 | 0.91 | 1.15 | 0.94 | 0.97 | 1.48 | 0.97 | 0.99 |
| first offer | 11.1 | 0.96 | 0.95 | 1.87 | 0.99 | 1.00 | 2.45 | 0.99 | 0.96 |
| event daily | 6.79 | 1.02 | 0.97 | 0.973 | 1.01 | 1.01 | 1.38 | 0.96 | 0.95 |
| first daily | 11.6 | 0.99 | 0.96 | 1.76 | 1.02 | 0.97 | 2.48 | 0.98 | 0.98 |
| event wheel | 7.83 | 0.99 | 0.94 | 1.09 | 1.00 | 1.00 | 1.6 | 0.92 | 0.92 |
| first wheel | 12.3 | 0.96 | 0.93 | 1.81 | 1.00 | 0.99 | 2.58 | 0.98 | 0.99 |
| event questions | 7.79 | 1.01 | 0.96 | 1.13 | 0.99 | 0.99 | 1.57 | 0.99 | 0.98 |
| first questions | 12.2 | 0.99 | 0.95 | 1.89 | 1.00 | 1.00 | 2.68 | 1.00 | 1.00 |
| event hunt | 11.9 | 0.99 | 0.94 | 1.67 | 0.99 | 0.99 | 2.53 | 0.96 | 0.97 |
| first hunt | 16.9 | 0.99 | 0.95 | 2.52 | 1.00 | 1.00 | 3.71 | 0.94 | 0.97 |
| Lua start | 17.2 | 1.00 | 0.97 | 2.72 | 1.01 | 1.00 | 3.83 | 0.98 | 0.98 |
| Lua small script | 7.68 | 0.97 | 0.85 | 0.865 | 0.93 | 0.90 | 1.38 | 0.91 | 0.86 |
| Lua fib | 44.7 | 0.96 | 0.78 | 5.6 | 0.87 | 0.86 | 9 | 0.90 | 0.87 |
| Lua objects | 392 | 0.95 | 0.84 | 39.4 | 0.91 | 0.89 | 65.3 | 0.89 | 0.86 |
| Lua texts | 67.2 | 0.98 | 0.85 | 6.77 | 0.92 | 0.92 | 11.5 | 0.92 | 0.84 |

With events the starts of the three states overlap nearly everywhere, so 1 or 2 % there mean nothing. The first starts on the Moto took up to 27 % longer than the later ones.

## The whole trial

The app of `unity/Trial/make.sh` with Python. The line that sets the stripping level High was taken out of the generated copy.

| | Moto | iPad |
|---|---|---|
| parts right | 22 of 23 | 23 of 23 |
| official tests, three ways | 64,450 passed, 0 failed | the same |
| WASI 0.1 | wrong, see below; without the links 1,483 tests, 0 wrong | 1,495 tests, 0 wrong |
| `use` | 1,028 tests, 0 wrong | the same |
| programs, WASI 0.2 and 0.3 | 86 pass | the same |
| an event in a frame, ms: median | 0.020 to 0.022 | 0.005 |
| saves until the app was ended, the first time | 678, and 427 at f0aea9df3 | 5,757, and 1,923 at f0aea9df3 |
| to open the folder again and read the save, ms | 12 to 20, and 3 to 5 | 2.0, and 0.9 |

**What is wrong on the Moto:**

```
WRONG System.Exception: on a thread: System.IO.IOException: no link .../files/trial/work/wasi/f8341/link
  at WasiTests.Raw.Link (System.String path, System.String target)
  at WasiTests.Program.Real ()
```

`Real` in `test/Wasi/Real.cs` is new. It makes two symbolic links, to see that a plugin does not follow them out of its folder. `Application.persistentDataPath` is on Android's shared storage, which has no links. In a copy of the test that leaves the links out, the whole part is right on the Moto: 1,483 tests, 0 wrong. So `Linking`, which runs behind it, is right as well. The repair in the test is a `try` around the two lines, and an empty list of paths when they fail.

**Two more things about that part:**

- It takes 33 s on the iPad and 381 s on the Moto until it ends there, against 1.3 and 7.1 s at f0aea9df3. It has 1,495 tests now and not 786. On a Mac it takes 3 minutes on the inner disk and 12 on a USB disk, of which the processor works for 1 to 2: the rest is waiting for the disk.
- It leaves 880 MB in 25,000 files in the app's folder on the Moto. `run.sh android` copies the whole folder at the end, which took 14 minutes. Without `work` it would be seconds.

**Repaired since, and not yet run on a phone:** on a disk without links the test says so and goes on. The app runs a twentieth of the random rounds: 12,656 flushes in place of 63,000, so some 75 seconds on the Moto. The tests take their folders away, and `run.sh` leaves `work` on the phone.

## What is new, and not in the trial

The trial has the events and the files. It does not try Tiny, changed structs, heroes that Unity destroyed or the repairs for Kotlin. [Fresh.cs](2026-12-27-the-last-round/Fresh.cs) does, in two small apps that [fresh.sh](2026-12-27-the-last-round/fresh.sh) makes. **All of it is right on both devices:** 40 of 40, and three starts of Tiny.

| | |
|---|---|
| **A hero that Unity destroyed**, a `MonoBehaviour`, with `Destroy` and with `DestroyImmediate` | Lua gets `nil` by all five ways to it. A use of an old reference says "the game has destroyed this Foe", as does one of a compiled plugin. In the frame of `Destroy` it is still there, as in C#. The next hero is there again |
| **Plugins whose structs changed**, from `test/Guests/shapes.sh` | five with another struct do not start, and the error names both forms. Three that are good start |
| **Kotlin's repairs** | one object 20,000 times, with room for 300: the same number each time. An exception that nobody caught has its words, and the next call works. The plugins are the small ones of the tests: no plugin from Kotlin's own compiler ran |
| **Tiny without files, an event that saves** | the gift of the day is taken, the app is ended, and the second and the third start have the 50 coins and give no second gift |

## Size

The game of [unity/Size](../../unity/Size/Program.cs) in projects that Unity made, bytes more than without the engine, as in [the report on real projects](2026-12-27-the-size-in-real-projects.md):

| | Full | Tiny |
|---|---:|---:|
| Android, the APK | 205,108 | 120,512 |
| Android, the download for one phone from the AAB | 202,235 | 118,968 |
| iOS, machine code and metadata, zipped | 200,286 | 112,690 |
| [sizes.md](../sizes.md), Minimal | 200,988 | 120,686 |
| the download for one phone at 3a84da700 | 205,600 | 136,100 |

The whole APK has 14,751,212 bytes without the engine, 14,956,320 with Full and 14,871,724 with Tiny. For iOS Xcode says 9.1 MB for Tiny and 9.2 for Full.

## The engines for scripts

The nine games, geometric mean, from the whole trial, one run on each device. Before is the whole trial of f0aea9df3, which has neither change:

| ms | Moto: before | now | | iPad: before | now | |
|---|---:|---:|---:|---:|---:|---:|
| QuickJS | 386 | 308 | **0.80** | 45.3 | 37.1 | **0.82** |
| Lua | 127 | 105 | **0.83** | 15.6 | 12.8 | **0.82** |
| Python | 224 | 182 | **0.81** | 24.9 | 20.7 | **0.83** |
| one call into C#, µs: QuickJS | 33.0 | 26.1 | 0.79 | 3.32 | 2.69 | 0.81 |
| Lua | 23.0 | 19.9 | 0.87 | 2.26 | 1.92 | 0.85 |
| Python | 32.5 | 27.5 | 0.85 | 3.00 | 2.55 | 0.85 |

All 27 games got faster on both devices, by 14 to 26 %. The time until the first script has run stays: 208 ms for Python on the Moto, 46 for QuickJS and 22 for Lua. It was 203, 52 and 23.

| The game, ms, now | Moto: QuickJS | Lua | Python | iPad: QuickJS | Lua | Python |
|---|---:|---:|---:|---:|---:|---:|
| entities | 335.8 | 147.6 | 232.7 | 40.1 | 17.8 | 25.6 |
| vectors | 425.0 | 223.0 | 289.5 | 47.5 | 25.9 | 30.5 |
| particles | 202.5 | 66.2 | 190.8 | 24.7 | 9.6 | 20.2 |
| path | 322.7 | 135.2 | 127.6 | 39.7 | 16.5 | 14.5 |
| events | 686.6 | 77.5 | 189.7 | 73.5 | 8.7 | 19.3 |
| inventory | 322.9 | 185.7 | 198.7 | 38.4 | 22.0 | 22.1 |
| results | 368.5 | 58.2 | 192.1 | 39.8 | 7.1 | 19.4 |
| behaviour | 97.0 | 45.2 | 95.4 | 11.2 | 5.4 | 9.8 |
| parse | 338.8 | 132.6 | 197.5 | 56.5 | 17.0 | 37.0 |

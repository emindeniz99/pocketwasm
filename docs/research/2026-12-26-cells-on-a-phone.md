# The denser form of the register code on a phone and on an M2

Measured on 2026-12-26 on a Moto G Play 2024 (Snapdragon 680, Android 14): the core at 8cb39333e of `research/csharp-wasm-fast-form`, and the same commit with `cells.patch`. [unity/Trial](../../unity/Trial) with `ONLY="speed ready-code"`, Unity 6000.3.27f2, IL2CPP for speed, stripping High. Two apps by turns, three fresh starts each, the battery at 26 to 27 °C.

**The cells pay on a cheap phone and hardly on Apple's large cores: 19 % less time on the Moto, 3 % on the large cores of an M2.** All results of the 22 loads are the same everywhere.

| Geometric mean of the 22 loads | Instructions | Cycles | Time |
|---|---:|---:|---:|
| Moto G Play 2024 (Snapdragon 680) | not counted | not counted | **-19 %** |
| M2 Pro, large core | -26 % | -3 % | **-3 %** |
| M2 Pro, small core | -26 % | **-12 %** | too noisy, see below |
| PC, x64, from the report before | | | -6 % |

An iPhone or iPad runs a game on its large cores, so expect little there, until the iPad says it itself.

The iPad was locked and nobody was near it, so it waits.

## Speed

ms, the middle of three starts. The starts of one app differ by less than 4 %, but for one of 132 ms in the C loop with cells.

| | Today | Cells | |
|---|---:|---:|---:|
| Loop of 1,000,000 | 46.4 | 45.9 | **-1 %** |
| `fib(22)` | 4.0 | 3.1 | -23 % |
| C: loop | 139.7 | 110.9 | -21 % |
| C: fib | 10.4 | 7.9 | -24 % |
| C: sieve | 56.5 | 47.9 | -15 % |
| C: planets | 29.2 | 21.5 | -26 % |
| C: matrix | 42.2 | 27.7 | -34 % |
| C: checksum | 33.9 | 23.4 | -31 % |
| C: sort | 17.0 | 13.9 | -18 % |
| C: particles | 25.5 | 17.9 | -30 % |
| QuickJS starts | 45.0 | 42.9 | **-5 %** |
| JS: `fib(20)` | 173.4 | 140.2 | -19 % |
| JS: 20,000 objects | 1,044.5 | 884.0 | -15 % |
| JS: entities / vectors | 37.8 / 34.8 | 32.4 / 29.1 | -14 / -16 % |
| JS: particles / path | 20.8 / 31.9 | 16.8 / 26.4 | -19 / -17 % |
| JS: events / inventory | 54.2 / 25.8 | 45.1 / 21.4 | -17 / -17 % |
| JS: results / behaviour / parse | 29.2 / 9.2 / 26.4 | 24.2 / 7.7 / 21.8 | -17 / -16 / -17 % |
| **Geometric mean of the 22** | | | **-19.1 %** |

So the 30 % fewer ARM64 instructions become 19 % less time here, where the PC had 6 %. The start of QuickJS is mostly reading and checking, which the cells do not touch.

## On Apple's chips

The same 22 loads as a program for macOS, without the engine of Unity around it: Unity's compiler, linker and il2cpp of 6000.3.27f2, stripping High, il2cpp's release settings for macOS on ARM64 (`-O3`, the same as for iOS) and Apple's clang. No editor on this Mac has the module for IL2CPP on macOS, so [Baselib.cpp](scripts/cells/mac/Baselib.cpp) stands in for the one library that is missing. By turns, five starts each, in three orders of the functions. The system counts instructions and cycles for each process, on large and small cores apart.

**Large core,** 3.5 GHz, the middle of 15 starts:

| | Today, ms | Cells, ms | Time | Instructions | Instructions in a cycle |
|---|---:|---:|---:|---:|---|
| Loop of 1,000,000 | 7.99 | 7.08 | -11 % | -39 % | 5.4 to 3.7 |
| `fib(22)` | 0.74 | 0.78 | **+5 %** | -19 % | 5.5 to 4.2 |
| C: loop / fib | 23.8 / 1.94 | 21.3 / 2.03 | -11 / **+5 %** | -39 / -19 % | 5.4 to 3.7 / 5.5 to 4.2 |
| C: sieve | 11.2 | 13.1 | **+17 %** | -22 % | 5.5 to 3.7 |
| C: planets / matrix | 4.30 / 7.24 | 3.79 / 6.03 | -12 / -17 % | -32 / -32 % | 5.8 to 4.5 / 5.8 to 4.7 |
| C: checksum / particles | 5.25 / 3.83 | 4.88 / 3.65 | -7 / -5 % | -38 / -31 % | 5.9 to 3.9 / 5.3 to 3.8 |
| C: sort | 2.96 | 3.20 | **+8 %** | -20 % | 5.6 to 4.1 |
| QuickJS starts | 8.61 | 8.68 | +1 % | -8 % | 4.1 to 3.8 |
| JS: `fib(20)` / 20,000 objects | 24.2 / 136.6 | 23.5 / 134.3 | -3 / -2 % | -27 / -24 % | 5.3 to 3.9 / 5.5 to 4.2 |
| JS: the nine games | 1.4 to 9.6 | 1.4 to 9.2 | -1 to -7 % | -23 to -27 % | 2.9 to 5.0, then 2.4 to 3.8 |

The large core already does more than five instructions of today's code in a cycle. The cells take a quarter of them away, and what is left does not run side by side as well. Why the sieve gets slower was not looked into; it is the same in all three orders.

**Small core,** by `taskpolicy -b`. The clock goes up and down between 0.9 and 2.4 GHz there, and one start often takes two or three times as long as another, once eight times. The times are worth nothing, but cycles are: 12 % fewer in the mean, 12 to 16 % in the scripts, 16 to 23 % in the loops, planets, matrix, checksum and particles, 2 to 4 % more in `fib` and the sieve.

**It is not the compiler.** Unity compiles for Android with `-Os`. The Mac's program with `-Os` gives 4 % less time on the large core and 13 % fewer cycles on the small one.

## Starts, the part `ready-code`

ms, the middle of three.

| | QuickJS, today | cells | and its first script, today | cells | `hunt`, today | cells |
|---|---:|---:|---:|---:|---:|---:|
| Checked | 42.7 | 43.3 | 61.0 | 58.6 | 15.0 | 14.6 |
| of it translating | 2.8 | **6.3** | 15.7 | 17.3 | 2.8 | 3.3 |
| Known | 22.9 | 20.4 | 40.6 | 38.7 | 11.5 | 11.0 |
| With ready code | 21.4 | 18.1 | 35.5 | 28.0 | 10.8 | 8.9 |
| **Saved by the file** | 1.5 | 2.4 | 5.1 | **10.6** | 0.8 | 2.2 |
| KB of code | 228 | 114 | 908 | 455 | 268 | 134 |

- **The file saves 11 ms at most,** below the line of 20 that the report drew. It can stay undone.
- **Translating got slower,** because it still goes through the old form: all 1,818 functions of QuickJS take 38.8 ms in place of 34.8, those of `hunt` 5.7 in place of 4.6. A start as a whole is not slower with cells.

## Memory and size

- **Code in memory: half,** as counted before.
- The whole app takes the same: 199 to 203 MB (PSS) today, 201 to 203 with cells. The part of the code is too small to be seen there.
- **The app is 0.7 KB larger:** 79,348,441 bytes in place of 79,347,717. `libil2cpp.so` takes 296 bytes more, zipped. That is the trial with all its tests and stripping High. For a small game the report before counted 3 to 4 KB.

## Again

[mac](scripts/cells/mac) has what the Mac needs: `build.sh NAME PROJECT`, `run.sh` and `table.py`. [table.py](scripts/cells/table.py) makes the tables from the reports of the app. One script each builds both apps, plays them on the Moto and on the iPad; they are on the Mac that has the phones, with a name for the commit, so the next form of the loop takes some 15 minutes. A start of the app takes 15 to 20 s.

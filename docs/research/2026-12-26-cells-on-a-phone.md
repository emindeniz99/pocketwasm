# The denser form of the register code on a phone

Measured on 2026-12-26 on a Moto G Play 2024 (Snapdragon 680, Android 14): the core at 8cb39333e of `research/csharp-wasm-fast-form`, and the same commit with `cells.patch`. [unity/Trial](../../unity/Trial) with `ONLY="speed ready-code"`, Unity 6000.3.27f2, IL2CPP for speed, stripping High. Two apps by turns, three fresh starts each, the battery at 26 to 27 °C.

**The cells pay: 19 % less time on the Moto, and between 14 and 34 % in every load but two.** The report before asked for a tenth. All results of the 22 loads are the same in both apps.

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

[table.py](scripts/cells/table.py) makes the tables from the reports of the app. One script each builds both apps, plays them on the Moto and on the iPad; they are on the Mac that has the phones, with a name for the commit, so the next form of the loop takes some 15 minutes. A start of the app takes 15 to 20 s.

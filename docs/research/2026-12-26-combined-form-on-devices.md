# The combined form on a Moto and an M2, and where its cycles go

Measured on 2026-12-26: `research/csharp-wasm-fast-form` at f204e6073 against today's core (ea9d9044, whose engine is that of 8cb39333e) and the cells before it. The 22 loads, on a Moto G Play 2024 and an M2 Pro, as in [cells-on-a-phone.md](2026-12-26-cells-on-a-phone.md). All results are the same everywhere. The iPad is locked and waits.

| Geometric mean of the 22 loads, against today | Cells | Combined | Combined, a jump behind 8 cells | Combined, a jump behind each cell |
|---|---:|---:|---:|---:|
| Moto, time | -19 % | **-31 %** | -35 % | **-51 %** |
| M2 large core, time | -3 % | **-9 %** | -18 % | **-34 %** |
| M2 small core, cycles | -12 % | **-23 %** | -26 % | -35 % |
| Instructions, M2 | -26 % | -39 % | -36 % | -50 % |

1. **The combined form pays everywhere.** The sieve is no longer slower: -21 % on the large core, -51 % on the Moto. Only `fib` stays 2 % above today on the large core.
2. **What holds the large core back is the one jump of the main loop, and nothing else.** No waiting for memory, no wrong guesses. The last two columns are experiments that show what is in it.

## Where the cycles go

`xctrace` with *CPU Counters* says which part of the core's width was used. Large core, 4 s of one load:

| The sieve | Useful | Waits for instructions | Waits for data | Thrown away after a wrong guess |
|---|---:|---:|---:|---:|
| Today | 69 % | 30 % | 0 % | 1 % |
| Cells | 46 % | **54 %** | 0 % | 0 % |
| Combined | 44 % | **56 %** | 0 % | 0 % |
| Combined, a jump behind 8 cells | 67 % | 30 % | 0 % | 3 % |
| Combined, a jump behind each cell | 67 % | **4 %** | 22 % | 8 % |

| Waits for instructions / wrong guesses | Today | Cells | Combined | behind 8 | behind each |
|---|---:|---:|---:|---:|---:|
| `C fib` | 28 / 3 % | 45 / 2 % | 51 / 0 % | 33 / 3 % | 8 / 7 % |
| `JS events` | 25 / 27 % | 42 / 18 % | 51 / 11 % | 42 / 16 % | 31 / 21 % |

The finer mode splits the waiting of the sieve: in the combined form 28 % are cycles in which nothing arrives and 28 % those in which too little does.

**Why.** On ARM64 clang writes one indirect jump for the whole loop. Each cell ends with a jump to that place, and from there goes the next one: two taken jumps for each cell, and few instructions between them. Today's longer cases hide that, for the core has other work meanwhile. Fewer instructions for a cell make the jumps the larger part, and that is why the cells took 26 % of the instructions away and 3 % of the time. It is the same with Apple's clang 21 at `-O3` (Mac, iOS) and with Unity's NDK, clang 18, at `-Os` (Android): one `br` in all three forms. For x64 the branch says that clang writes 100.

clang's four options for copying blocks (`-tail-dup-size`, `-tail-dup-placement-threshold`, `-tail-dup-pred-size`, `-tail-dup-succ-size`) did not change that. It copies such a block for a table of labels, not for a `switch`.

## Two experiments

Both change the C++ that il2cpp wrote for `Store.Run`, in a copy, with [threaded.py](scripts/cells/mac/threaded.py). They passed the 22 loads and no other test.

- **Behind each cell:** the `switch` becomes a table of labels (`goto *Next[op]`), 115 to 129 jumps.
- **Behind 8 cells:** the whole `switch` once more behind the cells 210, 106, 115, 40, 32, 5, 65 and 45, which are 55 % of all that run in the C loads and the scripts. C# can write that too: labels outside of the `switch`, and a second `switch` that goes to them. It was not tried in C#.

| M2 large core, against today | Time | The program, zipped, against the combined form |
|---|---:|---:|
| Combined | -9 % | |
| `switch` behind 8 cells (7 places) | **-18 %** | +0.7 KB |
| behind 16 (12 places) | -19 % | +1.9 KB |
| behind 32 (23 places) | -15 % | +1.8 KB |
| behind all (119 places) | -19 % | +9.0 KB |
| Labels behind all | **-34 %** | +0.0 KB |

More copies of the `switch` bring no more: clang keeps fewer values in registers then, and the instructions go up again. Labels do not have that.

**So:** eight copies are cheap and double the gain on Apple's chips. The labels are worth far more, on the Moto above all, and need a step that changes the generated C++. If Unity lets a package do that for Android and iOS was not looked into.

## The loads

Moto, ms, the middle of three starts:

| | Today | Combined | | behind 8 | | behind each | |
|---|---:|---:|---:|---:|---:|---:|---:|
| Loop of 1,000,000 | 46.5 | 36.4 | -22 % | 27.2 | -41 % | 25.3 | -46 % |
| `fib(22)` | 4.0 | 2.5 | -37 % | 2.7 | -32 % | 2.1 | -48 % |
| C: loop / fib | 140 / 10.4 | 109 / 6.5 | -22 / -38 % | 71.7 / 7.0 | -49 / -33 % | 76.0 / 5.2 | -46 / -50 % |
| C: sieve | 56.5 | 27.5 | **-51 %** | 31.7 | -44 % | 22.2 | -61 % |
| C: planets / matrix | 29.2 / 42.2 | 16.5 / 25.0 | -43 / -41 % | 17.1 / 31.1 | -42 / -26 % | 11.2 / 19.2 | -62 / -54 % |
| C: checksum / sort / particles | 33.9 / 17.0 / 25.5 | 22.9 / 10.8 / 15.0 | -32 / -37 / -41 % | 20.1 / 11.4 / 13.3 | -41 / -33 / -48 % | 13.4 / 8.3 / 11.2 | -61 / -51 / -56 % |
| QuickJS starts | 45.0 | 41.6 | -8 % | 38.7 | -14 % | 36.9 | -18 % |
| JS: `fib(20)` / 20,000 objects | 173 / 1,036 | 125 / 779 | -28 / -25 % | 107 / 721 | -38 / -30 % | 76.0 / 525 | -56 / -49 % |
| JS: the nine games | 9.3 to 54.0 | 6.7 to 40.5 | -23 to -29 % | 6.0 to 37.9 | -29 to -38 % | 4.4 to 29.6 | -45 to -56 % |

M2, the middle of 15 starts in three orders of the functions on the large core, of 6 on the small one:

| | Large: today, ms | Combined, ms | Time | Instructions | Instructions in a cycle: today, cells, combined | Small: cycles |
|---|---:|---:|---:|---:|---|---:|
| Loop of 1,000,000 | 7.95 | 7.28 | -8 % | -46 % | 5.4, 3.7, 3.2 | -23 % |
| `fib(22)` | 0.73 | 0.75 | **+2 %** | -27 % | 5.5, 4.2, 3.9 | -16 % |
| C: loop / fib | 23.8 / 1.92 | 21.8 / 1.96 | -8 / **+2 %** | -46 / -27 % | as above | -22 / -15 % |
| C: sieve | 11.1 | 8.85 | **-21 %** | -49 % | 5.5, 3.7, 3.5 | -34 % |
| C: planets / matrix | 4.28 / 7.13 | 3.60 / 6.13 | -16 / -14 % | -49 / -43 % | 5.8, 4.4 to 4.7, 3.5 to 3.9 | -22 / -21 % |
| C: checksum | 5.23 | 5.21 | **-1 %** | -45 % | 5.8, 3.9, 3.2 | -39 % |
| C: sort / particles | 2.96 / 3.83 | 2.69 / 3.64 | -9 / -5 % | -36 / -43 % | 5.3 to 5.6, 3.8 to 4.1, 3.1 to 4.0 | -26 / -26 % |
| QuickJS starts | 8.61 | 8.29 | -4 % | -12 % | 4.1, 3.8, 3.7 | -9 % |
| JS: `fib(20)` / 20,000 objects | 24.2 / 135.7 | 21.8 / 125.8 | -10 / -7 % | -42 / -39 % | 5.2 to 5.4, 3.9 to 4.2, 3.4 to 3.6 | -23 / -22 % |
| JS: the nine games | 1.45 to 9.53 | 1.30 to 7.79 | -8 to -18 % | -37 to -43 % | 2.9 to 5.1, 2.4 to 3.8, 2.1 to 3.3 | -20 to -26 % |

Against the cells, the combined form is slower in four loads on the large core: the two loops by 3 %, `matrix` by 2 % and `checksum` by 7 %. The times on the small core are too noisy to tell anything, as before.

## Two things on the side

- **The part `ready-code` of the trial is wrong with this form,** three times out of three: a `NullReferenceException` in `Store.Run`. It is the measuring tool: `ReadyCode.Take` gives a function five fields back, and `Constants`, `Given` and `Main` are new. The part `speed` is right.
- `xctrace --launch` waited without end for this program; `--attach` works.

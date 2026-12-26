# The fourth round: planted faults, and everything together

2026-12-26, on `feat/csharp-wasm-disk-2` at 1ac6d1c3e, which has compiled modules, the faster main loop and all repairs. Linux x64, four cores. The first run of the planted faults was at 3f03a49d2.

## Planted faults

| List | Faults | Noticed |
|---|---:|---:|
| `test/Faults/faults.txt` | 256 | 256 |
| `test/Faults/faults-objects.txt` | 100 | 100 |
| `tools/to-csharp/test/faults.py` | 34 | 34 |

At 3f03a49d2, with 245 and 95 faults, one got through: `Instance.Link` that is half done. The test called both functions, so it trapped either way. The session of the core found the same meanwhile, and its line is the one that stands.

`plant.py` works in memory now. On the disk the tests of files waited half a minute with four runs at a time, close to the limit of 60 seconds, after which a fault counts as noticed. It names each test that runs into the limit; those were faults that make a program run for ever.

## A new fault

The core refuses a valid module whose load or store has its offset in more than five bytes. The standard has a number of 64 bits there, for each memory. `Reader.Address` reads it that way only when addresses have 64 bits. V8 and wasm-tools take such a module. No compiler is known to write one, and no official test has one. `known.txt` has the line.

## Together

| What | With .NET | With il2cpp |
|---|---|---|
| C and C++ programs, and libraries | 17,427 and 292: no difference; two libraries are too long to finish | the same |
| Modules of wasm-smith, with objects, several memories and pauses | 26,000: no difference | 14,000, with objects only: no difference |
| Code full of casts | 7,500 modules, at once and in slices | 3,600 |
| Damaged modules | 64,000: nothing wrong | 24,000: the new fault, once |
| Modules of wasm-smith compiled to C#, all functions or half of them | 4,500: no difference | 400 |
| Programs compiled to C# | 600, and 200 of them half and in slices | 200 |
| `func.new` | 5,597 functions made anew | not built |
| Kinds of builds | 17, all right | |

## Repaired in the tests

- A test asked .NET for something that Unity's class library does not have, so the attack did not build for il2cpp.
- `ticks.sh` ended with 0 when a build was wrong.
- `build.sh` had lost the define for the test of `func.new`, so `attack inside` ran something else.
- A call in slices waited below functions that were compiled to C#, which is a trap by design.
- The price of writing the index of files was measured too tightly for a busy computer.

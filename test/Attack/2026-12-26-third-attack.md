# The third attack: the new parts of the core

2026-12-26, on `fix/csharp-wasm-core-attacks` (d1f6e50), then on `feat/csharp-wasm-disk-2` (56ba92b). Compiled modules: `feat/csharp-wasm-core` (0b53f73). Linux x64, four cores that were busy with other tests, so times are rough. `known.txt` has the file, line and cause of each fault.

## Found

| Fault | Weight |
|---|---|
| Changing the times of a file, or making and removing one, writes the index to the disk each time: about 4 ms for 5,000 steps with .NET. Ten billion steps take two hours | A program can stall the game and wear out the memory of a phone |
| `Instance.Link` does not reach functions that were compiled to C#: they go on calling the missing one | Two modules that need each other do not work compiled |
| `Instance.Link` replaces the function for other instances too, and not in code that ran before | Wrong function, only when a game links in this order |
| One `Joiner` for two stores: functions of the second store are replaced | NullReferenceException |
| `Call.Bytes`, `Text` and `Memory.Read` with a length above 2^31 | OverflowException, only with a limit above 2 GB |
| `Services.Start` with a program that has no memory | ArgumentNullException |
| A long path in a folder with 4,000 files: 60 ns a step, 280 with il2cpp. Random bytes: 50 | Ten to seventy times slower than the fuel says |
| `Prepare` stops for good at a function that it cannot translate | The functions behind it are translated late |
| A compiled function pays nothing for its variables: 80 ns a step with 4,000 of them | .NET only; not looked at with il2cpp |

## Held

All 22 repaired faults stay repaired. No difference to V8 or to a model in any of these:

| What | How much |
|---|---|
| The whole set on `disk-2` | 17,427 C and C++ programs and 292 libraries, with .NET and il2cpp; 40,000 modules of wasm-smith; 88,000 damaged modules; 12 of 17 kinds of builds. In the other five two of these new tests were wrong themselves, for builds without exceptions or without the validator, and `ticks.sh` ended with 0 all the same. Both are repaired, and all 17 were right in the fourth round |
| Pauses | about 117,000 modules and 1,923 programs with .NET; 20,000 and 1,923 with il2cpp |
| Casts and jumps (`casts.sh`) | 12,000 modules with .NET, 3,600 with il2cpp, at once and in slices. With the old fault put back, 34 differences in 4,500 |
| Several memories, 64 bits, pages of one byte | 10,000 modules, and 60,000 operations against a model |
| Vectors | 195 operations with 8,000 rows each |
| `func.new` | 20,000 functions made anew from their own bytes; damaged bytes get the verdict of the validator |
| Modules that join and leave | 4,993, with 1,909 paused calls and 2,424 damaged modules |
| Files | 18,753 operations against a model, and 400,000 random calls of the plugin for WASI |
| Compiled modules | 3,300 modules of wasm-smith and 160 programs; 1,060 of these in slices |

## Seen, without a test

- A joined module with a memory of its own: the bytes stay counted after it left, though the memory is gone. A plugin that does this often ends at its limit.
- Reading a module takes memory outside of `Limits.Bytes`: 10 MB of nested blocks took about 500 MB for a moment.
- clang needs more than four minutes for a compiled function with 4,000 variables that are all in use at once.

## Not tried

iOS, Android, ARM64 for the new parts, and the Unity editor. Wide arithmetic and compact imports only with the tests that the core has. A power cut while a file is written. Two games in one folder.

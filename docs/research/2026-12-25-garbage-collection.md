# Garbage collection of WebAssembly 3.0

2026-12-25, branch `feat/csharp-wasm-gc`. It adds typed references to functions, garbage collection and relaxed SIMD, each behind a tick. **Programs that js2, Kotlin and Dart compile run on the core** and give the results that they should. How objects live, and why not as objects of C#: [objects.md](../objects.md).

The names of the ticks are those of the day's measurements. Since 0394dd9 every part is in a plain build and `WASM_NO_GC` and the like take one out; the sizes and speeds were measured before that.

## What works

| Test | Result |
|---|---|
| Official tests of 3.0, all ticks | 60,975 pass, none fails, 6 known; 1,578 more than without the new ticks. The 4,141 left out are the text format, 64-bit memory and several memories |
| Random modules with objects against V8, with collections forced in between | more than 100,000 calls on .NET, 42,000 each as IL2CPP code for x64 and for ARM64 in an emulator, 7,000 on Mono: no difference |
| Hostile modules | 136 attacks on time and memory, and 10,000 damages to modules in each run, half of them without the validator: each ends in a `WasmTrap` |
| Planted faults, `test/Faults/plant.py objects` | 70 of 70 noticed |
| js2 on a sample of 600 files of test262 | 499 modules, and **all 499 end as they do in V8.** 381 pass their test; the other 118 fail in V8 too. [With js2's own runner](2026-12-26-js2-and-the-main-loop.md) it is 87%, as js2 states |
| Kotlin 2.5.0, target `wasm-wasi` | classes, `HashMap`, sorting, exceptions, `println`: right. 773 KB, 211 KB zipped. Imports three functions of WASI |
| Dart 3.14.5 | the same kind of program: right. 38 KB, 14 KB zipped. It expects the host to have texts; here each is a `string` of C# |

The official tests also pass on Mono and as IL2CPP code for x64 and ARM64. `test/Compilers/run.sh` repeats the last three rows.

## What js2's modules import

Of the 600 files, 70 test the parser and give no module. Of the other 530:

| | Files |
|---|---:|
| import nothing | 499 |
| js2 refuses them | 22 |
| import `js2wasm:runtime-eval`, a second module that evaluates texts | 8 |
| import functions for `AsyncDisposableStack` | 1 |

A module of test262 has 367 KB on average.

## How fast

`bench/js2.sh`: IL2CPP, x64, `-O3`, stripping Minimal. Milliseconds, the median of three runs on a shared machine, so differences under 20% say nothing. All three give equal results.

| Script | csharp-js-engine | js2 on the core | JZ on the core |
|---|---:|---:|---:|
| `fib` | 17.5 | 18 | **10.8** |
| a loop with numbers | **68** | 430 | 230 |
| many small objects | 43 | 102 | **34** |
| an event of a game: JSON, class, `Map`, closures | 14.7 | 124 | 13.3 |
| texts | **35** | 103 | 245 |

- js2 takes 1 to 8 times as long as our JavaScript engine. In the event the collector takes 3% of the time; the rest is js2's own code, 36.5 million instructions.
- js2 needs 81 MB for the small objects, and its first run there takes about 300 ms.
- **JZ stays the better choice for events of a game.** js2 is for JavaScript that JZ refuses.

## Size

What the core adds to a game, zipped bytes, ARM64, `-Os` (`bench/size.sh`, `LEVELS="High Minimal"` for both columns):

| | High | Minimal |
|---|---:|---:|
| before this branch | 47,540 | 54,223 |
| now, without a new tick | 47,780 | 54,300 |
| + `WASM_FUNCTION_REFERENCES` | + 5,521 | + 5,690 |
| + `WASM_GC`, on top of that | + 15,075 | + 18,510 |
| + `WASM_RELAXED_SIMD`, on top of `WASM_SIMD` | + 671 | + 1,905 |
| SIMD, exceptions and tail calls, without the new ones | 59,249 | 67,804 |
| the same with the new ones | 81,715 | 90,492 |

The machine code without a tick grew by 24 bytes. They are the repair below, not garbage collection. The rest of the 240 bytes is how the file zips.

## Speed of modules without objects

Milliseconds on a shared machine vary by up to 30%, so `bench/count.sh` counts machine instructions of the main loop, ARM64, against the core before this branch:

| Ticks | Instructions |
|---|---:|
| none | the same |
| references and garbage collection | −0.15% to +0.30% |
| SIMD, exceptions and tail calls, all older | +5.2% to +5.8% |
| all | +5.2% to +6.1% |

**On x64 the goal of 1% is missed:** with `WASM_GC` each instruction of a module costs one machine instruction more, about 6% by count. Phones are ARM64, so I left it that day; [the day after](2026-12-26-js2-and-the-main-loop.md) it went to zero.

## Found on the way

- **The core gave wrong results, without any tick, since d8262bdb.** An `if` or `br_if` after a comparison went the wrong way when the second operand was a constant on one path and something else on another. A random module found it. bf9d227 repairs it, with a test and a planted fault.
- The three older ticks slow every module by 5% on ARM64. The cause is probably that the call for rare operations takes too many arguments, as it was for garbage collection. Not looked at further.

## Open

1. **A state with objects cannot be saved.** `Instance.Save` says so with an exception.
2. **The collector stops the game while it works:** 0.2 ms with 10,000 objects alive, 4 to 15 ms with 300,000, on a PC. A game can choose the moment with `Store.Collect()`.
3. **A ring across the border is never freed:** a C# object that holds an object of the module that holds that C# object.
4. **With `WASM_GC`, C# must take the numbers for its objects from `Store.Reference`.** Another number ends in an `ArgumentException`. Without that tick C# still chooses them freely.
5. C# cannot read a field of an object; the module has to export a function for it.
6. Dart shortens the names of its imports, and they change with the program.

Not tried: a real phone, Unity itself, compilers for Java, OCaml or Scheme, js2's module for `eval`, js2's own examples as a whole (five scripts of ours instead), larger programs in Kotlin or Dart.

## After the join

2026-12-26, `fbcb200a0`, with compiled modules, pausing and the repairs of the core in one branch. `bench/count.sh`, against the core without any part:

| | ARM64, this branch before the join | ARM64, joined | ARM64, with `WASM_COMPILED` | x64, before and joined |
|---|---:|---:|---:|---:|
| loop | 1.0000 | 1.0000 | 1.0000 | 1.0061 |
| fib | 1.0096 | 1.0096 | 1.0135 | 0.9951 |
| sort | 1.0321 | 1.0321 | 1.0350 | 1.0208 |

The join costs no instruction in the main loop. The place for compiled modules, which is off, would cost calls 0.4%.

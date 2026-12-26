# The endurance test: random modules for hours, and ten million damaged ones

2026-12-26. Linux x64, four cores, four processes. The first run was on the core at 43712ff38, the second one and ten million damaged modules at 64bc0c2b8, which has the atomics and the repairs of the first two faults below, the third one and two million more at 5323a4571, where paused calls go on in any order. Judges: V8 of Node 22.24 and 26.15.1, wasmtime 52.0.1, and wasm-tools 1.264.0 for what is valid.

## Faults

| Build | What happens | State |
|---|---|---|
| `WASM_NO_MEMORIES` with `WASM_NO_VALIDATOR` | A module with two memories loads, and the data of the second one goes into the first: no error, wrong bytes | repaired in 4d0d3693e |
| `WASM_NO_GC` | `extern.convert_any` in a constant: "constant expression required" instead of the name of the define | repaired in 4d0d3693e |
| `WASM_PROPOSALS` | A valid module is refused when a compact group of imports has zero names and a type that does not exist. No tool is known to write one | stands, in `known.txt` |

A build with all parts computed the same as V8 and wasmtime in every module. The three runs together: 2,051,039 runs of 701,972 different modules, 14 hours of computing in four processes.

## Random modules

`endure.py` takes a way to run the core and a set of ticks, builds the programs, and gives them new modules of every maker.

| Way | First run: modules | things compared |
|---|---:|---:|
| .NET, at once | 220,498 | 4,629,154 |
| .NET, in slices | 101,756 | 3,259,881 |
| IL2CPP `-O3`, at once | 210,000 | 4,784,979 |
| IL2CPP `-O3`, in slices | 94,957 | 3,297,964 |
| IL2CPP `-Os`, at once | 210,178 | 4,510,654 |
| IL2CPP `-Os`, in slices | 96,096 | 3,177,344 |
| As C#, all functions or half of them, on .NET and IL2CPP | 18,794 | 170,772 |
| Save and continue, little fuel, little memory, four threads | 277,796 | |

In all 1,230,075 runs of 436,452 different modules, in 184 jobs with a build or two each, 9.3 hours of computing. A module counts once for each judge, for the slices, and for saving. Each of the 35 sets of ticks ran on .NET, with `-O3` and with `-Os`. 138 calls of the test program ended with a difference; each one was the first or the second fault above, checked module by module for those that the program shows, up to twelve a call.

### After the repairs, with atomics

The second run took nine sets of ticks that had changed or had shown a fault, each in all three ways: 52 jobs, 2.9 hours of computing, 448,940 runs of 148,877 modules, 13.9 million things compared. The core differed nowhere. Nine calls of the test program failed for reasons of the test: an address that was wrong in two ways, and a copy of a memory for C# when the module had filled its store, which `Memory.Read` refuses by design.

### Paused calls in any order

While the second run ended, the core got a new rule: paused calls of a store go on in any order, and `Stop` ends only one. The model of waiting calls noticed it at once, because it still had the old rule. My slices noticed none of four faults planted in the code that moves a paused call aside and back: the noise between them has no vectors and ends before the call goes on.

So `attack beside` is new: six random modules in one store, each with a paused call, which go on in any order with whole calls between. Every result has to be what V8 or wasmtime gave when the module ran alone. Of six planted faults it notices four. `test/Stacks` notices the fifth, and the sixth changes a register that no function uses.

The third run took eight sets of ticks, each in all three ways: 40 jobs, 2.2 hours of computing, 372,024 runs of 116,643 modules, 10.1 million things compared, among them 94,760 calls beside each other in 748,159 turns. No difference.

## What the modules reach

`reached.py` builds a core that counts an instruction when it runs, not when it stands in the file. The first count was a surprise:

| Maker | Instructions of 570 that ran |
|---|---:|
| wasm-smith, plain / all of 3.0 / with every proposal | 194 / 315 / 317 |
| `test/Random/make.js`, all parts / with atomics | 439 / 505 |
| `test/Random/objects.js`, `casts.py` | 78, 36 |
| `refs.py`, new | 65 |
| `loops.py`, new: 3.0 / proposals / atomics | 295 / 319 / 365 |
| all together | 569 |

The functions of wasm-smith end at a trap after a few instructions. 8,000 of its modules with relaxed vectors and arithmetic with 128 bits had shown no difference, and next to none of those instructions had run. So a count of modules says little without a count of what they did.

The makers so far never ran `return_call_ref`, `array.new_elem`, `array.init_elem`, the relaxed vectors or wide arithmetic, and `call_ref` once. `refs.py` and `loops.py` do. The one that is left is `memory.discard`: no other engine here has it, and `attack new` tests it against a model in C#.

All types came up as parameters, results, variables, globals, elements of tables and fields, with and without null, 164 combinations, the rarest one 12 times. So did blocks with zero, one and several values in and out, tables and memories with addresses of 64 bits, pages of one byte, up to four memories, and all traps but the exhausted stack, whose depth is each engine's own.

The five relaxed instructions where the core and wasmtime give different numbers are not faults: `madd` and `nmadd` may round once or twice, and the dot product with a sum may use 16 or 32 bits in between. The core takes what the standard fixes for its deterministic profile. `loops.py` gives them operands where every choice comes to the same.

## Damaged modules

`hurt.py`, ten million modules with the validator, on the build with all proposals and atomics, in 13 minutes:

| Program | Modules | Refused | The slowest |
|---|---:|---:|---:|
| .NET | 6,000,000 | 4,992,974 | 473 ms |
| IL2CPP `-O3` | 3,000,000 | 2,493,331 | 72 ms |
| IL2CPP `-Os` | 1,000,000 | 832,422 | 118 ms |

Each one ended in a `WasmTrap` or a result. Two million of them ran beside another instance, which stayed as it was, and wasm-tools gave its verdict on them: 2 differ. Both have `array.new_fixed` with 2^31 elements in code that nothing reaches, which is valid, and the core refuses it as too much work. The third fault above came from a shorter run before this one. Two million more with other seeds, on the core of the third run: nothing wrong.

## Atomics

`loops.py` with atomics compares every atomic instruction with V8 and wasmtime, on shared memories and others, with 32 and 64 bits of address, aligned and not. After the last correction of the maker: 2,400 modules, on .NET and as IL2CPP with `-O3` and `-Os`, at once and in slices, and no difference. Where an address is wrong in two ways, engines name different traps, so the maker breaks one rule at a time.

Waiting is not for random modules: V8 would stand still. So `attack new` has a model: up to 40 calls wait in one memory while `notify`, the clock and `Stop` come at random, 100,000 steps. The core agrees with it, and the test noticed three planted faults of three.

## Not tested

Phones, the Unity editor, ARM64, and components. Modules as C# are 1.5 percent of the runs, because each set of them needs its own build. The damaged modules without the validator are those of the third round.

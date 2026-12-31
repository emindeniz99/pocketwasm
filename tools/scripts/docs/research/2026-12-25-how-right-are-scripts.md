# How right are scripts on the core?

Asked on 2026-12-25: a game's team writes events in JavaScript, JZ 1.0.3 compiles them, PocketWasm runs them. How often is the result wrong, and whose fault is it?

## How it was measured

[conformance](../../conformance) puts PocketWasm in the place of V8's `WebAssembly` object in Node 22.24: an add-on made of the core's sources by NativeAOT, with all ticks, and `webassembly.mjs` around it. JZ's test programs run unchanged. What fails runs once more on V8: a test that passes there is a fault of the core, or of the stand-in. The core is that of commit 6454eb9a, x64.

`JZ=<JZ's repository at v1.0.3> node conformance/run.mjs own`, `262` or `builtins` repeats it. On four processors the language part of test262 takes 51 minutes, the builtins 11, and JZ's own tests about two and a half hours, because JZ compiles each test anew.

## Results

| | pass | fail on V8 too | fail only here |
|---|---:|---:|---:|
| test262, the language | **4,125** | 0 | **0** |
| test262, the builtins | **896** | 0 | 14, all `Atomics` |
| JZ's own tests, all 258 files | **6,822** | 15 | 46 |

- **These are the parts of test262 that JZ takes.** Its runner leaves out 15,490 of the 23,660 language tests and 8,421 of the builtins, such as generators' prototypes, `Proxy` and property descriptors, and expects 37 more to fail. JZ refuses 4,045 texts with mistakes in the syntax, as it should; nothing of them reaches the core.
- 13 of JZ's own tests are skipped by JZ itself. 13 of the 15 that fail on V8 too want a newer Node than 22 (`using`, `Float16Array`). The other two were not looked into.

The 46 that fail only here:

| | |
|---:|---|
| 19 | threads: shared memory and atomics, which the core leaves out |
| **7** | **the core: an exception does not cross a function of the host** |
| **4** | **the core: a wrong result**, see below |
| 4 | more than 2 GB of memory, which the core does not give |
| 11 | the stand-in: 6 want V8's own `Memory` for `node:wasi`, 1 its debugger, 1 the keys of a `Memory`, 2 error classes without `new`, 1 a loop of 25 billion steps, over the limit set here. The keys and the classes are repaired since |
| 1 | a time under 2 ms, on a busy machine |

With both repairs below, the 11 of the core pass, and nothing else changes for the worse in those 22 files.

## Two faults of the core

**A wrong result.** `conformance/constant.mjs`. In `(i32.eq (local.get 0) (if (result i32) … (then (i32.const 1)) (else (i32.const 2))))` as the condition of a jump, `Compiler.Condition` finds a constant just before the comparison and joins the two. But that constant belongs to the `else` arm. The other arm then jumps behind the comparison. JZ writes such code for `s?.[1]` on a text of up to six letters; other compilers write it for `a == (b ? 1 : 2)`. No error appears, only a wrong value.

A repair that was tried on a copy: `Patch` remembers `landing = cn`, the last place that a jump leads to, and `Condition` joins only when `last > landing` in place of `last > 0`. `landing` starts at 0 for each function. With it the example is right, and so are the official tests of version 2.0 (27,506 pass, 0 fail) and 3.0 with SIMD, exceptions and tail calls (59,397 pass, 0 fail), the core's own three files, and 1,500 random modules against V8. None of those tests noticed the fault, so they need one for it.

**An exception does not cross a function of C#.** `conformance/exception.mjs`. A module calls C#, C# calls the module, which throws: the first module cannot catch it, on V8 it can. And C# cannot throw something that a module catches. The glue of these tools goes around it: C# gives errors back as a value, and the script's side throws them.

A repair that was tried on the same copy: `WasmTrap` carries the `Thrown` that `Unwind` found no clause for, the call of a host function catches a trap with one, writes its frame and goes to `Unwind` like `throw` does. A way for C# to throw is not in it.

## Size, speed, memory

`bench/bench.sh`, programs of Unity's il2cpp 6000.0.85f1 for Linux, x64, stripping High, a quiet machine, best of 5 to 20 rounds.

| The C# class adds to a game | zipped, `-O3` | zipped, `-Os` |
|---|---:|---:|
| `JzScript` | 14.6 KB | 13.1 KB |
| `ScriptcScript` | 12.5 KB | 11.1 KB |

| | JZ | scriptc |
|---|---:|---:|
| the same script of 30 small functions | 58 KB | 630 KB |
| read and check the module | 0.7 ms | 5.7 ms |
| start it | 0.9 ms | 12 ms |
| C# → script → C# → script → C#, a number | 0.8 µs | 8.7 µs |
| the same with a text of 20 letters | 2.6 µs | 10.8 µs |
| the same with an object as JSON | 56 µs | 63 µs |

The weekend offer of `samples/scripts` is 77 KB, 34 KB zipped: most of it is JZ's code for promises and JSON. It starts in 1.2 ms, and a second of its timer costs 2 µs.

JZ frees nothing by itself between calls. `JzScript` asks for it after each 16th call when enough has gathered, also in scripts with promises, where JZ's own bridge does not. 1,200 calls with 10 such clearings gave what Node gives.

## What JZ does otherwise

Of 86 constructs that an event could use, 36 differ from JavaScript. JZ refuses 18 of them and gives something else for 18, and [rules.mjs](../../rules.mjs) has a message for each that the check can see. JZ's README does not name four: a tagged template has no `raw`, `localeCompare` compares character codes, `instanceof` does not work for an own class of errors, and `Date` has no `setDate`. Not seen by any rule: a method taken off its object keeps its `this`, and a variable read before its `let` gives a value and no error.

A trap of this kind stood in our own way. JZ makes a parameter of which only numbers are read a `Float64Array`, and leaves the conversion to its bridge in JavaScript. A `byte[]` from C# then looked empty. The glue copies bytes now, and `build.mjs` refuses a module with such a parameter.

## Not tried

- A phone. All times are from a PC.
- JZ's module in a player of Unity. The C# classes ran as programs of Unity's il2cpp for Linux with stripping level High.
- `optimize: true` and SIMD for scripts beyond JZ's own tests. The build takes the small form without both, `--fast` and `--simd` give them.
- Scripts that run for days. The longest had 1,200 calls with 5 MB alive.

## After the repairs of the core, 2026-12-26

The 22 files with those 46 tests ran again on the core with both repairs. 15 of the 46 pass now, and one more fails. The other 31 are no fault of the core:

| | Why |
|---:|---|
| 19 | Threads: shared memory and `Atomics`, which the core leaves out |
| 4 | They want more than 2 GB of memory |
| 7 | The stand-in for V8's `WebAssembly`: its memory is no real `WebAssembly.Memory`, and it has no debugger |
| 1 | 20 billion steps are not enough for it; V8 has no such limit |

The one that is new is `charCodeAt: runtime correctness` in `optimizer`. The core now takes a reference from C# only when `Store.Reference` gave it, and `conformance/Addon.cs` still makes up its own numbers. That is open; `JzScript` gives no references.

The whole suite did not run again: it takes more than 28 minutes here, and the two repairs touch only what these files showed.

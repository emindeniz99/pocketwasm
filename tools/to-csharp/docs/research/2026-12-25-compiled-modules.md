# A module as C#: speed, size, time to build

2026-12-25. Unity 6000.0.85f1's il2cpp, clang 18, Linux x64, one core of a cloud machine with four; no phone and no Unity editor. Time is the best of several rounds, in three runs. "Zipped" is zlib 9 of the stripped program and of its metadata, less the same program that only interprets.

**Numbers of the first day.** Since then the core keeps its memory in pieces, the hooks are part of it, and the chapters "Pausing" and "Open" are done in part: [what changed](2026-12-26-in-the-core.md).

## The answer

Compiling QuickJS is not hopeless: clang needs one minute for all of it. Size draws the line, so compile the hot functions.

| | interpreted | all of QuickJS | the 227 hot functions |
|---|---:|---:|---:|
| Code in WebAssembly | | 544 KB, 1,818 functions | 167 KB |
| Eleven programs in JavaScript, mean | 1 | 10.6 times faster | 9.4 times faster |
| Machine code, x64 `-O3` | | + 2.12 MB | + 0.60 MB |
| Download, x64 `-O3`, zipped | | + 1.13 MB | + 0.30 MB |
| Machine code, ARM64 `-Os` | | + 1.96 MB | + 0.56 MB |
| Download, ARM64 `-Os`, zipped | | + 0.96 MB | + 0.27 MB |
| C++ that il2cpp writes | | 20.7 MB | 6.5 MB |
| clang for the core and the module, one core | 4 s | 64 s | 29 s |

A byte of WebAssembly becomes 38 bytes of C++ and 3.6 (ARM64 `-Os`) to 3.9 (x64 `-O3`) bytes of machine code. The sizes include 4.5 KB of test programs in C.
`quickjs.wasm` has 0.68 MB; 1.4 MB, which the task named, is not the size of the file in quickjs-wasi 3.11.0. It takes 0.3 MB zipped, and a game still needs it: the data and the interpreted functions are in it.

The list was made with the same nine games that the table times. A list from four of them (entities, path, inventory, parse), timed with all, was as fast: 10.2 times on the mean of all programs against 10.3. Functions that make 90 % of the steps instead of 99 % save 0.12 MB zipped and cost a fifth of the speed.

## Each program

| ms | interpreted | all | hot |
|---|---:|---:|---:|
| C loop | 27.5 | 2.42 | 2.53 |
| C fib | 2.32 | 0.216 | 0.202 |
| C sieve | 12.7 | 1.50 | 1.53 |
| C planets | 4.86 | 0.515 | 0.526 |
| C matrix | 7.79 | 0.322 | 0.322 |
| C checksum | 6.02 | 0.455 | 0.455 |
| C sort | 3.45 | 0.578 | 0.586 |
| C particles | 4.04 | 0.144 | 0.149 |
| QuickJS starts | 14.5 | 11.1 | 12.2 |
| JS fib(20) | 25.1 | 3.84 | 4.34 |
| JS 20,000 objects | 162 | 19.5 | 20.8 |
| JS entities | 6.61 | 0.748 | 0.826 |
| JS vectors | 8.44 | 0.700 | 0.749 |
| JS particles | 3.55 | 0.447 | 0.524 |
| JS path | 7.48 | 0.678 | 0.733 |
| JS events | 15.9 | 1.06 | 1.16 |
| JS inventory | 6.60 | 0.507 | 0.579 |
| JS results | 8.52 | 0.577 | 0.643 |
| JS behaviour | 1.60 | 0.209 | 0.242 |
| JS parse | 8.85 | 0.517 | 0.675 |

The C programs are compiled in both columns. The start of QuickJS hardly gains. I did not measure its parts; reading and checking the file is work that compiled code does not touch.

## By hand first

`hand/` has two functions in several forms. fib(27): 10.0 ms interpreted, 1.44 ms with fuel and stack, 0.58 without. 100 rounds over 64 KB of memory: 33.2 ms, 1.20 with all checks, 1.19 without.

- The stack that is left goes from call to call as an argument. A field that goes down and up again took 1.62 ms in fib.
- One check for bounds and alignment together (turn the address so that its two low bits come to the top) looked smart and lost: 2.84 ms, and 9.4 instead of 10.4 on the mean of all programs.
- `return` behind each call that throws saves 0.2 MB of machine code: C++ does not know that nothing follows.
- il2cpp's null checks would cost 0.2 MB and a tenth of the speed. The generated class switches them off. What it reads through is set before the instance runs, or gets a check of its own.

## How it was checked

- Official tests 2.0 and 3.0 and the core's own, every module as C#: the same counts as the interpreter, 52,862 and 59,397 passed, on .NET and as il2cpp code; 3.0 also with a random half of the functions compiled; 2.0 and the own ones on ARM64 with qemu. Of the 5,762 functions in the modules of 3.0, 1,555 stay interpreted, most because they use vectors.
- Random modules against V8: over 7,000 on .NET and 750 as il2cpp code, some with half of the functions compiled, and none differs. In those with vectors nearly every function is interpreted, so they say little here.
- `test/Limits`, 246 checks on a thread with 1 MB of stack: endless loops and recursions, memory that grows below a caller, exceptions and C# functions between both kinds. On .NET, x64 and ARM64.
- 25 planted faults, all noticed. The first round let five through: three got new tests, one changed no result, and one shows only as il2cpp code, so another stands in its place.
- `bench/stack.py` compares what a function pays for the stack with what clang gives it. With 8 bytes for each variable, 1,625 functions of QuickJS paid 325 KB for 150 KB, but the worst took twice what it paid. Now a variable pays 12 bytes, so by the same numbers the worst takes 1.5 times.

Two faults showed only as il2cpp code. clang drops `x * 1` and `x - 0`, and with them the step that makes a signalling NaN quiet, so 24 official tests failed. And clang takes 256 brackets inside each other, which one long row of assignments reached, because the C# compiler and il2cpp join them.

## Pausing

The core's session builds it; I saw none of it in the core's branch at `0da0643`. What compiled functions mean for it:

1. Interpreted functions keep their state in the store's arrays, so the core can leave them and come back. A compiled function's state is on C#'s stack, and the core cannot.
2. So a pause is possible only while no compiled function is active. `Store.Enter` and `Store.Out` are the only ways in and out of compiled code, and a counter there tells.
3. A C# function that wants to pause below a compiled one has to end in a trap that says so.
4. A pause because time is up can wait: compiled code runs on until it returns to interpreted code. For QuickJS that can be the end of the script, because its main loop is the hottest function.
5. A module that must pause inside should have the functions that lead there interpreted. The tool can find them from the names of the imports that pause, but calls through tables lead nearly everywhere in QuickJS. I would not build that before a game asks for it.

For QuickJS: pause between calls from C#, or in the script itself with promises. Or run Binaryen's Asyncify over the module on the build machine; then the module saves its own state, at a cost in size and speed that I did not measure.

## Open

- **The hooks are a patch** (`core/core.patch`, 14 places). It has to go into the core, or it breaks with the next change there. It broke once today.
- **Not tried:** Unity's editor and a build by Unity, Xcode, a phone, Mono, 32-bit ARM, Visual C++. The stack on those is a guess with a margin.
- **Not run:** Lua. The tool writes its C#, which compiles; nobody ran it.
- **I did not read wasm2c or w2c2**, though the task asked. The design comes from the core's own compiler.
- **One class, one C++ file.** clang works on it with one core. Several classes would build QuickJS in parallel.
- **The number that recognizes a file is no signature.** Someone can build another file with the same number and length. That one gets wrong results inside its own sandbox. Check signatures with the core's loader.

For the core: a module that `Attach` knows was checked on the build machine, so a signed one can be read with `check: false`.

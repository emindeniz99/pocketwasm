# Compiled modules in today's core: Lua, memory in pieces, several classes

2026-12-26. Same machine and method as [the first report](2026-12-25-compiled-modules.md): il2cpp, clang 18, x64 `-O3`, one core. "Zipped" is what a module adds to the program and its metadata.

## Speed and size

| | all functions | the hot ones (99 % of the steps) |
|---|---:|---:|
| QuickJS and 8 programs in C, memory in pieces | 8.5 times faster, + 1.25 MB zipped | 8.1 to 8.7 times, + 0.34 MB |
| the same with `WASM_NO_PIECES` | 9.9 times, + 1.17 MB | 9.6 times, + 0.33 MB |
| Lua 5.4, memory in pieces | 5 to 13 times, + 0.63 MB | 5 to 9 times, + 0.17 MB |
| Lua 5.4, `WASM_NO_PIECES` | 7 to 13 times, + 0.56 MB | 7 to 9 times, + 0.15 MB |

ARM64 `-Os` with `WASM_NO_PIECES`, sizes only: QuickJS + 1.04 MB zipped for all functions and + 0.30 MB for the hot ones, Lua + 0.50 and + 0.13 MB.

**A game with compiled modules should set `WASM_NO_PIECES`** when it does not need pieces: its hot functions run a tenth to a sixth faster. With pieces, each access reads the list, then the piece. An interpreter hides that behind its other work, and compiled code does not.

## One check less with memory in pieces

Each access had two checks: of the list of pieces, which is the check of the standard, and of the place in the piece. The second can never fail, because the address is cut to 14 bits and each piece has 16,384 words. Now il2cpp leaves it out, and .NET and Mono keep it. Two planted faults show that the tests would notice a wrong place or a piece that is not made.

| Hot functions, in one run | with both checks | without the second | remembering the last piece |
|---|---:|---:|---:|
| QuickJS and C | 7.6 times | 8.7 | 4.9 |
| Lua | 3.3 | 4.2 | 2.1 |

Each function that remembers its last piece has to forget it at each call and to compare numbers at each access. Engines jump between their stack and their objects, so it guesses wrong most of the time.
The same change in the interpreter brought nothing: 1.00 on the mean of 25 programs, three orders of the linker. The core stays as it is.

## Lua

Lua 5.4 as Emscripten builds it for wasmoon: 658 functions, 236 KB of code. 89 functions, 62 KB, make 99 % of the steps of nine programs.

| ms | interpreted | all | hot |
|---|---:|---:|---:|
| fib(22) | 33.3 | 4.61 (7.2 times) | 4.71 (7.1) |
| loop | 118 | 13.1 (9.0) | 13.1 (9.0) |
| tables | 22.5 | 2.55 (8.8) | 2.67 (8.4) |
| methods | 61.5 | 8.10 (7.6) | 7.84 (7.8) |
| text | 44.0 | 3.38 (13.0) | 6.60 (6.7) |
| sort | 38.3 | 4.93 (7.8) | 5.08 (7.5) |
| closures | 29.4 | 3.53 (8.3) | 3.65 (8.1) |
| 500 errors that `pcall` catches | 14.6 | 11.4 (1.3) | 16.4 (0.9) |
| coroutines | 85.6 | 100 (0.9) | 134 (0.6) |

**Coroutines get slower.** Emscripten makes each `yield` and each `error` an exception of the host, which leaves as an exception of C#. It passes through more frames of C# when functions are compiled. A script that yields in each frame of a game is better off with Lua interpreted, or with a build of Lua that uses WebAssembly's own exceptions; I did not try that one.

150 `pcall`s inside each other work in all three.

## What changed in the tool

- **Imported functions that come late.** The class kept the `Function` that an import had when the instance was made, so it never saw what `Instance.Link` put there. Now it keeps the number. `test/Limits/late.wat` failed before.
- **Variables cost fuel.** A function with 4,000 of them took 80 ns for a step that it paid for, because .NET sets them to 0 at each call. It pays an eighth of a step for each now, like the interpreter. The attack found this one.
- **Changes between the kinds cost too much of the stack.** Each paid 1,024 bytes and clang takes 816 for the way there and back, so a deep nesting of compiled and interpreted functions ended early. As il2cpp code each pays 416 now. .NET keeps 1,024.
- **The memory is looked up at each access** through its object. Before, functions kept its words and fetched them again after each call that might make it grow. Lua's tables went from 5.5 to 8.8 times faster, methods from 6.0 to 7.6, and the search for functions that may make it grow is gone, with four faults that it could have had.
- **Several classes.** A new one begins after 50 KB of WebAssembly, so clang uses more than one core. On four cores all of QuickJS builds in 46 seconds in place of 67, at the same speed.

## Checked

Official tests 2.0 and 3.0, whole and with half of the functions, on .NET and as il2cpp code; random modules; limits, on ARM64 too; the attacks of `test/Attack`; 32 planted faults, all noticed.

## Open

- [On a phone, on 2026-12-27](../../../../docs/research/2026-12-27-in-real-players.md#modules-as-c).
- Not tried: Unity's editor, Mono with compiled modules, Visual C++, 32-bit ARM.
- I did not read wasm2c or w2c2.

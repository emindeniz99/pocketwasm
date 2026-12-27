# A second engine, only for tests: built, and left out

**It agreed with the core in all 54,680 calls of the official tests and in 1,750 random ones, and it noticed no planted fault that the other tests miss. So its 4,900 lines are not in this repository.**

The idea was a judge that shares nothing with the core. An agent that had not read `Compiler.cs`, `Interpreter.cs` or `Numerics.cs` wrote an interpreter from the text of the specification: a plain stack of values, one instruction after the other, without a thought for speed.

| | |
|---|---:|
| The second engine alone: official tests of 3.0, without the parts that it lacks | 34,288 right, 0 wrong |
| The same for 2.0 | 26,696 right, 15 that 3.0 decides in another way |
| Both compared: calls of the official tests | 54,680, all the same |
| Both compared: calls of 300 modules from `wasm-tools smith` | 1,750, all the same |
| Faults planted in `Compiler.cs`, 54 that compile | 20 noticed |

It compared results, traps, exported globals and memories after each call. It knew numbers, control, calls, tables, memories and references, and no objects, exceptions, SIMD, pauses or WASI.

## Why it is not here

- **The 34 faults that it missed are in what the core does by itself:** which register holds a value, what becomes one cell, what is copied late. Modules from `smith` do not get there. `test/Random` writes modules for these places and lets V8 judge. [`test/Faults`](../../test/Faults) has the test that notices each of the 34.
- **The 20 that it noticed are noticed without it,** 18 of them by the official tests.
- **There are two judges already that share nothing with the core:** V8 for each run, and wasmtime for [the long run](../../test/Attack/2026-12-26-endurance.md).
- **It would have to grow with the core.** Objects, exceptions and SIMD are half of WebAssembly 3.0, and the core's worst fault was among the objects.

Write one again if V8 and the core ever agree on something that the specification says differently. The fault that it found was its own: a constant with more than eight values on its stack.

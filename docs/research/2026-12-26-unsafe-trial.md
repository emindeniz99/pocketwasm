# How fast can the interpreter get with unsafe code and Burst?

2026-12-26. Unity 6000.0.85f1's il2cpp, clang 18, `-O3`, Linux x64, one core of a cloud machine. No phone, no Unity editor, and Burst did not run. `tools/unsafe-trial/run.sh` repeats all of it.

## The answer

**Pointers in place of arrays make the main loop 1.16 times as fast on the mean of 25 programs.** That is below the bar of 1.3 that the task set, so there is no `WASM_UNSAFE` in the core. Safe C# stays.

wasm3, an interpreter in C, is 2.3 times as fast as the safe core. The rest of its lead comes from how it goes from one instruction to the next. C# can copy that with pointers to functions: 1.4 to 2 times on three loops. But then the process of a game can die with a stack overflow, depending on a setting of the build. I would not build it.

| ms | safe, one block of memory | safe, pieces (the default) | pointers | wasm3, C |
|---|---:|---:|---:|---:|
| C loop, whole numbers | 29.8 | 26.8 | 21.6 (1.38 times) | 10.5 (2.8 times) |
| C sieve, memory | 14.6 | 13.8 | 11.2 (1.30) | 4.64 (3.1) |
| C fib, calls | 2.66 | 2.56 | 2.17 (1.23) | 1.39 (1.9) |
| JS fib(20) in QuickJS | 31.1 | 32.3 | 22.8 (1.36) | 12.2 (2.5) |
| JS 20,000 objects | 190 | 200 | 156 (1.22) | 86.9 (2.2) |
| JS entities | 7.74 | 7.99 | 6.38 (1.21) | 3.36 (2.3) |
| JS parse | 9.59 | 9.43 | 8.95 (1.07) | 5.69 (1.7) |
| mean of 25 programs | 1 | 1.02 | 1.16 | 2.3 |

Two orders of the linker, the mean of both. Another build of the same loops took 27.1, 13.0 and 2.37 ms with pointers, so a single row can be off by a quarter. Do not read the rows one by one.

## What the trial changed

`pointers.py` takes the core as it is and rewrites the main loop, all of it: registers, code and memory are pointers, and a load is one comparison and one read, with or without alignment. The arrays stay and are pinned, so everything outside of the loop works as before. The official tests passed with it on .NET: 2.0 with 52,853, 3.0 with 64,196 and the core's own with 169, as many as the safe core.

## From instruction to instruction

wasm3 has no loop. Each instruction is a small function that ends by calling the next one, and clang makes a jump of that call. The processor can then guess each jump on its own, and pointer, registers and fuel stay in the processor's registers. `Threaded.cs` does it by hand for the three loops, with the register code that the core made:

| ms | safe | pointers, one loop | from instruction to instruction | wasm3 |
|---|---:|---:|---:|---:|
| loop | 29.8 | 21.6 to 27.1 | 18.9 (1.6 times) | 10.5 |
| fib | 2.66 | 2.17 to 2.37 | 1.35 (2.0) | 1.39 |
| sieve | 14.6 | 11.2 to 13.0 | 10.5 (1.4) | 4.64 |

It checks fuel, depth, registers and memory too. Three reasons against it:

1. **Neither C# nor C++ promises the jump.** With `-O0`, the same program dies with a segmentation fault, and a module cannot be stopped from causing it. A debug build of a game compiles like that. Mono in the editor and WebGL need a second main loop: I expect no jumps there either, and did not try.
2. All 300 operations, vectors, exceptions and pausing would exist twice.
3. A module that is known when the game is built already runs 8 to 10 times as fast through `tools/to-csharp`, in safe C#.

## What Burst could add

Burst compiles C# without managed objects. I read this from the code; nothing here was measured.

| Part of the interpreter | Could Burst run it? |
|---|---|
| Whole numbers, floating point, jumps, loads and stores | yes, once registers, code and memory lie outside of C#'s heap |
| Calls between functions of modules | yes, with a table of plain numbers in place of `Function` objects |
| Global variables, tables, objects of the garbage collection | yes, after a move of their arrays out of C#'s heap |
| Calls to C# functions, `memory.grow`, compiling a function at its first call | no: leave the Burst code, do it, come back |
| Traps and exceptions | no: a number to return, and C# throws |

For the loop I expect little beyond the 1.16. (A guess. [WaaS](https://github.com/ruccho/WaaS) has such a loop and advises it for IL2CPP: [what its page says](2026-12-26-speed.md#would-unitys-burst-help).) il2cpp's C++ goes through clang, and Burst uses the same LLVM behind it. Two things would gain more, and only a trial in Unity can say how much: vector operations, for which Burst has the processor's own instructions, and the editor, where Mono compiles the core today. The price is a dependency on a package and memory that somebody has to free.

## Checks

With arrays, C# itself checks each access. With pointers, each check is a line that somebody can forget. The trial keeps all of them, and `checks.py` takes one away at a time:

| Check | What fails without it |
|---|---|
| End of memory, for each of 7 kinds of load and 4 kinds of store | official tests: `address`, `align`, `memory_grow`, `memory_trap`; for 5 loads the process dies |
| Address and offset add up to more than 32 bits | `address` for a load, `checks.wat` for a store |
| The memory is looked up again after `memory.grow` | `checks.wat` |
| and after a call to C# | `checks.wat` |
| Room for the registers of a function | `skip-stack-guard-page` |
| Depth of calls | `call` |

The official tests do not notice the two that only `checks.wat` finds, nor the store. Vectors, tables and global variables still go through arrays.

## When to look again

- Unity gets a C# compiler that promises tail calls, or `il2cpp` marks them for clang.
- A game shows that vectors in downloaded modules are too slow. Then try Burst for vectors alone.

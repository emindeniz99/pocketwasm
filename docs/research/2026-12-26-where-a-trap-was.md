# Where was the trap?

A `WasmTrap` says what went wrong, and not where. The plan is a call stack for it: each function with its number, its name and the offset of the instruction in the file, as V8 prints them. **Nothing of it is built yet.** This page has the design and the one measurement that it rests on, both of 2026-12-26.

## What is known already

- **The callers:** the store keeps a function, a place and a first register for each call that waits. That is exact and costs nothing new.
- **The function that failed, and its first register:** they follow from the call instruction of its caller.
- **The place inside that function is missing.** It is a variable of the main loop, and it is gone when the exception has left.

## What it costs to keep the place

The trial puts the main loop into a `try` whose `catch` writes the place down. `bench/count.sh` counts the machine instructions of the main loop, IL2CPP, `-O3`. The number is against the core without the trial:

| | loop | fib | sort |
|---|---:|---:|---:|
| ARM64, only the place | 1.003 | 1.008 | 1.004 |
| ARM64, the function and its register too | 1.003 | 1.010 | 1.001 |
| x64, only the place | 1.101 | 1.104 | 1.092 |
| x64, the function and its register too | 1.112 | 1.104 | 1.095 |

- **Phones pay less than 1 %.** ARM64 has enough registers.
- **x64 pays 10 %,** whether the `catch` keeps one value or three.
- **WebGL was not measured.** Where a build makes exceptions with JavaScript, each call inside a `try` may take a way through JavaScript.

`python3 docs/research/scripts/trace-trial.py FOLDER` makes the change in a copy.

## The design

1. **Take the stack apart where it ends.** `Store.Call` catches each trap on its way out. There it adds the calls between its own start and the trap, before it forgets them. So calls through C# and into joined modules come together by themselves. A long stack loses its middle.
2. **Offsets on demand.** The place is a number in the inner code. To find the offset in the file, the core translates that one function once more and notes where each instruction came from. Nothing is kept before a trap.
3. **Names on demand,** from the custom section `name`, when somebody asks for the text.
4. **Modules as C#** have no such place. Their methods are called `f` and the number of the function, so .NET's own stack trace gives the function, if the game's build keeps it, and no offset.
5. **Lines of the source** come from a source map on the developer's computer: `tools/where.mjs FILE.wasm OFFSET...`. The phone sends only offsets.
6. **A report as a short text:** name and version of the module, the trap, its stack, the steps used and the memory held. No data of the player.
7. **`WASM_NO_TRACES`** takes all of it out, the `try` included.

## To decide when it is built

On x64 the choice is 10 % of time or less knowledge. Without the `try` the stack would still have all functions and the offsets of all callers, and only the place in the last function would be missing. An offset that was guessed must say so.

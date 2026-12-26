# Where was the trap?

A `WasmTrap` said what went wrong, and not where. Since 2026-12-26 it has the calls: each function with its number, its name and the offset of the instruction in the file, in the words of Chrome and Node.

```
Trap: unreachable
    at ~lib/array/Array<shop/Offer>#__get (wasm:wasm-function[24]:0x474)
    at shop/pick (wasm:wasm-function[25]:0x49d)
    at shop/buy (wasm:wasm-function[29]:0x4f2)
```

On the developer's computer, `node tools/where.mjs shop.wasm < report.txt` writes the line of the source under each, from the source map of the compiler: `shop/shop.ts:12:10 (shop/pick)`.

## Is it right?

V8 says the same for each trap, so it is the judge. `test/Random` made 3,000 pairs of modules and compared: **21,714 traps, the same functions and offsets as V8 in all of them.** Vectors, several memories, tail calls, objects and two modules that call each other are among them, and each operation that can trap with values at its edges.
What V8 does not have stands in `test/Safety`: C# between two modules, slices, limits, exceptions, a hostile name section. `test/Compilers/run.sh lines` goes the whole way with AssemblyScript.

## How it works, and what it costs

- **The callers** were known: the store keeps a function and a place for each call that waits.
- **The last place** is a variable of the main loop. What can trap writes it down first (`Store.At`), and only there. The loads and stores of the main loop check the bounds themselves and share one exit that knows the place.
- **Each border to C#** (`Store.Call`, `Go`, `Enter`) takes the calls above it apart while the trap passes. It does that in the filter of a `catch`: a `catch` that throws again kept the stack of each of 250 calls into each other on .NET, and the stack ended.
- **Offsets and names are made when somebody asks.** The core translates the function once more and notes where each instruction came from. A name comes from the custom section `name`, cut at 200 letters and without line breaks, because a stranger wrote it.
- **A long way loses its middle:** 40 calls at the trap and 24 at the start stay.

`bench/count.sh` counts the machine instructions of the main loop, IL2CPP, `-O3`, against the core before:

| | loop | fib | sort |
|---|---:|---:|---:|
| x64 | 0.974 | 0.995 | 1.022 |
| ARM64 | 1.000 | 1.002 | 1.008 |

It adds 5.2 KB to a game with the stripping level High and 5.4 KB with Minimal (ARM64, `-Os`, zipped). `WASM_NO_TRACES` takes it out.

The first plan was a `try` around the main loop whose `catch` keeps the place. It cost ARM64 less than 1 % and x64 10 %, whether it kept one value or three, so it was not built. `scripts/trace-trial.py` made it, in a copy of the core at 79c30cca.

## What it does not say

- **A function that runs as C#** (`tools/to-csharp`) has its number and no offset. Those that it called as C# are only in the stack trace of .NET, as `f` and their number, if the game's build keeps names.
- **The steps in a report** can be off by the length of one function.
- **Without the validator** a wrong module can stop at a place that nobody expects; then the last place can be one before it.
- **A trap that a game keeps** also keeps the instances, until the game forgets it.

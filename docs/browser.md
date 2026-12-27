# Modules in the browser's own engine

A WebGL game runs inside an engine for WebAssembly already. `Browser.Use` gives it a module, and the C# of the game stays the same. The 20 programs of `bench/browser.sh speed` run 17 to 19 times as fast as interpreted in Chromium, and 14 to 15 times in the engine of Safari (mean of two runs each, on a PC). A WebGL build grows by 13 KB with Brotli (`bench/browser.sh size`, `-O3`).

It is there with the define `WASM_BROWSER` only: in Unity the tick *The browser's engine* of *Project Settings > WebAssembly*. Without it the compiled core has not one byte more. With it a phone gets less than 1 KB, a method that says `false`.

```csharp
var module = new Module(bytes);
if (!Browser.Use(module, out string why))
    Debug.Log("interpreted: " + why);
var instance = new Instance(module, imports, store);
// ...
instance.Dispose();
```

[The trial](research/2026-12-26-the-browsers-engine.md) says why it is this way, which browsers can do it, and what a page needs.

## What a game has to know

- **Choose for each module.** One that calculates much gains a lot. One that mostly calls C# gains little: a call out takes 170 ns and not 50. A start of QuickJS takes 22 ms and not 17, and 40 in Safari's engine.
- **`Use` reads the module again.** That is 10 ms for 676 KB in Chromium and 16 in `jsc`, beside the 9 of `new Module`. Do it while the game loads.
- **Dispose of instances.** Chromium has room for some 124 memories in a page. From 100 on `Use` says `false`, and an instance that finds no room ends in a `WasmTrap` that says how many are there. The collector of C# gives them back too, but late.
- **Memory is copied.** `Memory.Read` of 1 KB takes 500 ns, `ReadInt` 14. What `Read` gives is a copy, so a change of the module does not show in it.
- **Words of errors.** The kind is right. The text is what the browser said, or the standard's words where that is clear. `Calls` is empty.
- **Fuel** is near that of the interpreter and not the same number.

## What stays interpreted

`Use` says `false`, and why, for a module that

- imports a memory, a table, a variable or a tag, or has several memories, addresses of 64 bits, small pages or a shared memory;
- makes objects (GC): no browser lets a page limit their memory. A table of exceptions is refused for the same reason;
- takes or gives references or vectors in a function that C# sees, or has such a variable with a name that changes;
- writes code for itself with `Joiner`, uses `Stacks`, or was made by [tools/lower](../tools/lower/README.md): its collector has to see the variables of all functions;
- is too large for the browser, more than 8 MB in Chrome, or uses something that the browser does not know.

An instance in the browser cannot be saved, and a module that goes on from a saved state is interpreted. Another module cannot take its memory or its table: that is an `Unlinkable` with those words. A C# function that it calls cannot `Wait`.

## Why nothing runs without a counter

A browser cannot stop a module. An endless loop would end the game, so this is the one thing that may not be wrong.

`Counter.cs` writes the counter. The rule is short: **each loop, and each function that calls something, begins with a payment that ends the module when nothing is left.** There is no other way back in WebAssembly than the start of a loop or a call. So no way through the code goes on for free.

- The payment stands before the code that it pays for, also for each branch.
- `memory.fill` and `copy` pay for each 16 bytes, tables for each element, `throw` 300 steps, `memory.grow` 1,000. These come from measurements in both engines.
- `memory.grow` and `table.grow` ask a second counter, of bytes. C# sets it from `Limits.Bytes`.
- The module cannot name either counter: each number of a variable is looked at, also without the validator.
- **What the counter does not know, it refuses.** Read with a wrong length, an instruction could hide a loop.
- The browser reads the result and nothing else. It checks it once more.

In 38 attacks a step took 5 ns at most in both engines, where one of the interpreter takes some 3. So the same `Limits.Fuel` ends a module after about the same time.

The other end is the stack. Before C# runs below a module that ran for more than 500 steps, the glue asks for 128 KB of stack and gives them back. If they are not there, the module ends, and not a function of Unity in its middle. A function of C# that needs more than that ends the page, as it does without a module. It is never taken for an error of the module, because the C# that was cut off could not go on.

## The parts

| File | What |
|---|---|
| `Browser.cs` | the class for games, an instance in the browser (`Guest`), and what `Memory`, `Table`, `Store` and `Instance` need for it |
| `Counter.cs` | the counters, and the names that the glue uses |
| `Glue.cs` | two small modules between C# and the module, so that a call needs no JavaScript. They share the game's memory, where C# has its registers |
| [`WasmBrowser.jslib`](../unity/Browser/WasmBrowser.jslib) | the JavaScript: read these bytes, make an instance, copy memory |

In the core itself there are partial methods, which the compiler leaves out when nobody writes them, and seven places in `Memory.cs`.

## A counter before the download: not built

A tool could write the counter when a module is made. Then a game would only have to look whether it is there. Measured for QuickJS, 676 KB:

| | Chromium | `jsc` |
|---|---:|---:|
| Write the counter | 7.0 ms | 6.7 ms |
| Only count, and write nothing | 4.6 ms | 4.6 ms |

To know that a payment is large enough, a game has to count what it pays for. So looking costs two thirds of writing, and saves 2.4 ms. The download grows by 28 KB with Brotli, 11%. A look that is cheaper would have to trust the file, and then one wrong tool ends the game in an endless loop. A signature does not help: it says who made a file, and not that the counter is right.

## How it is tested

- `test/Browser/run.sh`, in `test/check.sh`: the interpreter runs the counted modules with their glue, and counts for itself. A module that runs for longer than its counter says is a fault. 69 modules of our own, 1,613 official ones, 2,000 random and 20,000 damaged ones, and [an attack by another session](research/2026-12-26-browser-engine-attack.md) with 500,000. They also have to do the same as before. Loops of 1 to 40,000 instructions and each dear instruction have to cost what they should, and each instruction with a number behind it is read with a number that looks like a loop.
- `test/Browser/web.sh`, in `test/il2cpp.sh web`: in Chromium and in `jsc` with 1 MB for all calls. The official tests of 3.0, 50 things that a game does, C# that is cut off, random modules against V8, the attacks with a clock, and 20,000 damaged modules.
- `test/Faults/browser.py`: 32 faults planted in the counter and the glue. The tests notice each one. With `random 300` it changes 300 small things: that found that no test held what a loop of 100 instructions costs.

Of the official tests 154 fail in the browser for a known reason ([known.txt](../test/Browser/known.txt)). Nearly all need a memory or a table that two modules share. In `jsc` one more fails, by a fault of that engine.

**Not tried: real Safari, an iPhone, Firefox, an Android phone, and a build of the Unity editor.** [unity/MAC.md](../unity/MAC.md) has the steps.

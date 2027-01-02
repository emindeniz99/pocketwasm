# Modules in the browser's own engine

A WebGL game runs inside an engine for WebAssembly already. `Browser.TryUse` gives it a module, and the C# of the game stays the same.

**Take it when a module calculates much: from about 1 ms in each frame, or a script engine such as QuickJS.** Such a module runs 14 to 19 times as fast. Leave a module interpreted when it does little between its calls of C#, when you save its state, or when one call has to go on in the next frame.

| | Interpreted | Browser |
|---|---|---|
| Speed, mean of 20 programs | 1 | 18 times in Chromium, 15 in WebKit, 16 in Firefox |
| Load QuickJS (676 KB) and start it | 33 to 38 ms | 51 ms in Chromium, 73 in Firefox, 93 in `jsc` |
| A call of a module, and a call of C# | 50 to 100 ns | 190 to 370 ns |
| An endless loop ends | yes | yes |
| A wrong module ends in a `WasmTrap` | yes | yes |
| `Begin` and `Run(steps)` | stops after the steps and goes on later | one `Run` does the whole call |
| `Call.Later` | yes | no, a `WasmTrap` |
| Save a state, `Stacks`, `Joiner` | yes | no |

So the browser pays off after 20 ms of interpreted work in Chromium, 40 in Firefox and 60 in WebKit: that is what the start takes longer. A function that you call from C# has to run for some 50 to 100 instructions before the browser is quicker.

Measured on 2026-12-27 on a PC with Chromium, Firefox 162 and WebKitGTK ([all numbers](research/2026-12-27-the-browsers-engine-in-firefox.md)). A WebGL build grows by 24 KB with gzip, or by 13 to 16 with Brotli ([measured](research/2026-12-27-the-size-in-webgl.md)).

It is there with the define `WASM_BROWSER` only: in Unity the tick *The browser's engine* of *Project Settings > WebAssembly*. Without it the compiled core has not one byte more. With it a phone gets less than 1 KB, a method that says `false`.

```csharp
using System;
using PocketWasm;

public sealed class Enemies : IDisposable
{
    public readonly string Engine;
    readonly Instance instance;
    readonly Store store = new Store();

    public Enemies(byte[] file, bool isHeavy, Func<int, int> height, Action<string> say)
    {
        var module = new Module(file);
        string why = "it does not calculate much";
#if WASM_BROWSER
        // The only lines that know of the browser. Without them, and on a phone, all below is the same.
        if (isHeavy && Browser.TryUse(module, out why))
            why = null;
#endif
        Engine = why == null ? "the browser's engine" : "the interpreter: " + why;
        Imports imports = new Imports()
            .Add("game", "height", "i:i", c => height(c.Int(0)))
            .Add("game", "say", "ii:", c =>
            {
                say(c.Text(0));
                return 0;
            });
        instance = new Instance(module, imports, store);
    }

    public int Think(int seed)
    {
        store.Fuel = 20000000; // for each call: an endless loop ends after some 0.1 s
        return (int)instance.Call("think", seed);
    }

    // Goes on in the next frame when it is interpreted. The browser's engine does it in one go.
    public Execution Begin(int seed)
    {
        store.Fuel = 20000000;
        return instance.Begin("think", seed);
    }

    public void Dispose()
    {
        instance.Dispose();
    }
}
```

`test/Page/run.sh sample` takes this class from the page and plays it with both engines in each browser: the results, the texts and the error of an endless loop are the same. A call takes 6 to 9 ms interpreted, and 0.3 to 0.7 in the browser.

`WasmBehaviour` has the same choice in its `Make`: [settings](../unity/settings.md#webgl).

## Scripts

**In WebGL give the script engine to the browser.** Call `Browser.TryUse(module, out why)` before you make the instance for a `ScriptHost`.

| | Browser's engine |
|---|---|
| Scripts, times as fast as interpreted | 22 in Chromium, 10 to 22 in Safari's engine |
| Calls between scripts and C# | 2 to 4 |
| Larger with gzip, with Brotli | 24 KB, 13 KB |
| `ScriptHost.Checkpoint` | no: after a script hit a limit, make a new engine |

Results, errors and questions that wait are the same ([measured](research/2026-12-27-later-on-the-web.md)). A plugin or a script that comes from a server after the game was built runs in a browser too: 44 of 44, in 14 languages, on *Tiny*.

*Tiny* adds 129 KB to a WebGL build with gzip and 95 with Brotli, *Full* 172 and 129, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59. A game that asks no server takes [one tick](../unity/settings.md#plugins-that-ask-a-server) away, and *Tiny* adds 109 and 80.

[The trial](research/2026-12-26-the-browsers-engine.md) says why it is this way, which browsers can do it, and what a page needs.

## What a game has to know

- **Choose for each module**, before its first instance. One game can have both kinds at the same time.
- **A long call takes its whole time in one frame.** Interpreted, `Run(100000)` spreads the sample's call over 24 parts. In the browser it is one, and `Fuel` is what ends it. Give a call less work, or less fuel.
- **`TryUse` reads the module again.** That is 10 ms for 676 KB in Chromium and 16 in `jsc`, beside the 9 of `new Module`. Do it while the game loads.
- **Dispose of instances.** Chromium has room for some 124 memories in a page, Firefox for more than 300. From 100 on `TryUse` says `false`, and an instance that finds no room ends in a `WasmTrap` that says how many are there. The collector of C# gives them back too, but late.
- **Memory is copied.** `Memory.Read` of 1 KB takes 500 ns, `ReadInt` 14. What `Read` gives is a copy, so a change of the module does not show in it.
- **Words of errors.** The kind is right. The text is what the browser said, or the standard's words where that is clear. Firefox says "index out of bounds" for a memory and for a table. `Calls` is empty.
- **Fuel** is near that of the interpreter and not the same number.

## What stays interpreted

`TryUse` says `false`, and why, for a module that

- imports a memory, a table, a variable or a tag, or has several memories, addresses of 64 bits, small pages or a shared memory;
- makes objects (GC), in its code or in the first value of a variable, a table or a segment: no browser lets a page limit their memory. For the same reason no table and no variable of the module may keep an exception, and none may hold another one, a vector or more than 4 values. Variables of functions may keep one. C++, Rust and jz write one number;
- takes or gives references or vectors in a function that C# sees, or has such a variable with a name that changes;
- writes code for itself with `Joiner`, uses `Stacks`, or was made by [tools/lower](../tools/lower/README.md): its collector has to see the variables of all functions;
- is too large for the browser, more than 8 MB in Chrome, or uses something that the browser does not know.

So joining works in a WebGL game as on a phone, and a plugin that joins others stays with the interpreter, together with what it joins. What it makes there runs as fast as any interpreted module, and not as the browser's own.

An instance in the browser cannot be saved, so `ScriptHost.Checkpoint` is an error there, and a module that goes on from a saved state is interpreted. Another module cannot take its memory or its table: that is an `Unlinkable` with those words. A C# function that it calls cannot `Wait`.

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

Firefox runs all of it with `BROWSERS=firefox FIREFOX=the/path/of/firefox`. No script does that by itself.

**Not tried: real Safari, an iPhone, an Android phone, and a build of the Unity editor.** [unity/MAC.md](../unity/MAC.md) has the steps.

# to-csharp

Turns a WebAssembly module that you know when you build a game into C#. Unity's il2cpp compiles that C# to machine code with the rest of the game, so the module runs about ten times faster than in the interpreter, on iPhones too.
When the game later downloads a newer version of the module, the core interprets that one.

```sh
bash core.sh obj/core && dotnet build -c Release
dotnet bin/Release/net10.0/to-csharp.dll quickjs.wasm Quick.cs -class Quick
```

```csharp
var module = new Module(bytes);
bool fast = Quick.Attach(module);   // false: another file than the one Quick.cs was made from, so it is interpreted
var instance = new Instance(module, imports);
```

You use the instance as before. `Quick.cs` belongs into the same assembly as the core: in Unity, into a folder with an Assembly Definition Reference to the core's.

**The core does not have the hooks yet.** `core.sh FOLDER` writes a copy of the core with `core/core.patch` and `core/Compiled.cs`. They cost an interpreted game no time and 1 KB, zipped.

## Compile the functions that run, not all

All of QuickJS adds 1 MB to the download of a game. The 227 functions in which 99 % of the steps ran in nine small games add 0.3 MB and are nearly as fast.

1. Build with `WASM_PROFILE`, play, and write `instance.Profile()` into a file.
2. `to-csharp quickjs.wasm Quick.cs -class Quick -profile FILE -share 99`

`-only 12,40-50` names functions by hand. The rest is interpreted, and both kinds call each other.

## What stays the same, and what does not

| | |
|---|---|
| Results, traps, memory, tables, variables, saved states | the same |
| Fuel | paid at each call, each round of a loop and longer pieces between. Eight test programs took 0.6 to 1.1 times what the interpreter takes |
| Depth | compiled functions lie on the thread's own stack. Each pays its part of `Limits.NativeStack`, 512 KB, before it runs. A recursion in JavaScript gets about 600 calls deep, 2,000 when interpreted. Give a thread twice of what you allow |
| Always interpreted | functions with vectors, with a tail call, or that throw or catch. An exception passes through compiled functions |

## Pausing

A compiled function cannot be paused: its variables and the place where it stands are on C#'s stack, and safe C# can neither save nor restore that. See [the report](docs/research/2026-12-25-compiled-modules.md#pausing) for what follows for the core.

## Work on it

`src/Writer.cs` writes the C#, and `core/Compiled.cs` holds what it calls.

```sh
test/run.sh net limits              # limits, traps, changes between the kinds; seconds
test/run.sh net spec 3.0            # the official tests, each module as C#. HALF=1: only every second function or so
test/run.sh net random 1 2000 ""    # random modules against V8
test/run.sh il2cpp spec 3.0         # any of them as il2cpp code; ARCH=arm64 with qemu
test/faults.py                      # do these notice faults? Four minutes
bench/speed.sh                      # speed, size and time to build
bench/profile.sh OUT                # the profile of QuickJS that the numbers use
```

# to-csharp

Turns a WebAssembly module that you know when you build a game into C#. Unity's il2cpp compiles that C# to machine code with the rest of the game, so the module runs 7 to 10 times faster than in the interpreter: [scripts 9 times on an Android phone and on a Mac with Apple's chip](../../docs/research/2026-12-27-in-real-players.md#modules-as-c). It works on iPhones too.
When the game later downloads a newer version of the module, the core interprets that one.

```sh
dotnet build -c Release
dotnet bin/Release/net10.0/to-csharp.dll quickjs.wasm Quick.cs -class Quick
```

```csharp
var module = new Module(bytes);
bool fast = Quick.Attach(module);   // false: another file than the one Quick.cs was made from, so it is interpreted
var instance = new Instance(module, imports);
```

You use the instance as before. Two things to set up:

1. Add `WASM_COMPILED` to the scripting define symbols. Without it the core has no place for such functions.
2. Put `Quick.cs` into the assembly of the core: in Unity, into a folder with an Assembly Definition Reference to it. In .NET, compile the files of `src/WasmCore` and `Quick.cs` in one project, with the define `WASM_COMPILED`, and leave out the reference to the engine.

## Compile the functions that run, not all

All of QuickJS adds more than 1 MB to the download of a game. The 226 functions in which 99 % of the steps ran in nine small games add 342 KB (x64, `-O3`, zipped) and run 8 times as fast as interpreted ones. With `WASM_NO_PIECES`, which keeps the memory in one array, they add 326 KB and run 9.6 times as fast: set it when your game does not need pieces.
Lua gets 7 to 9 times as fast for 148 KB. Its coroutines do not: a script that yields all the time stays faster in the interpreter. [The numbers](docs/research/2026-12-26-in-the-core.md).

For the ready QuickJS and Lua [the profile lies beside the engine](../../docs/guests.md#make-scripts-fast). For another module:

1. Build with `WASM_PROFILE`, play, and write `instance.Profile()` into a file.
2. `to-csharp quickjs.wasm Quick.cs -class Quick -profile FILE -share 99`

Play what the game will do, with the calls into C#: a function that is not in the profile stays interpreted, and each change between the two kinds costs. QuickJS with a profile of scripts that only compute called C# 1.9 times as fast, and with calls in the profile 4 times.

`-only 12,40-50` names functions by hand. The rest is interpreted, and both kinds call each other.

## What stays the same, and what does not

| | |
|---|---|
| Results, traps, memory, tables, variables, saved states | the same |
| Fuel | paid at each call, each round of a loop and longer pieces between. The test programs took 0.6 to 1.6 times what the interpreter takes |
| Depth | compiled functions lie on the thread's own stack. Each pays its part of `Limits.NativeStack`, 512 KB, before it runs, and takes no more than it paid. A recursion in JavaScript gets some 330 calls deep, 2,300 when interpreted; with more `NativeStack` on a larger thread it goes deeper. In WebGL the limit is 256 KB, and that recursion gets 148 deep: [why](../../docs/research/2026-12-26-stack-in-webgl.md) |
| Debug builds | in a build that clang did not optimize (Unity's C++ configuration Debug, Xcode's scheme Debug) `Attach` gives false and everything is interpreted. A function takes up to 100 times as much of the stack there |
| Always interpreted | functions with vectors, with a tail call, or that throw or catch; with objects or calls of typed references; that use another memory than the first, one with addresses of 64 bits, or one with small pages. An exception passes through compiled functions |

## Pausing

A compiled function cannot be paused: its variables and the place where it stands are on C#'s stack, and safe C# can neither save nor restore that. So a slice of `Execution.Run` that enters one ends when it returns, and takes at most `Limits.Fuel`. A C# function that such a function called cannot wait: the call ends with a trap. Leave the functions that wait to the interpreter. [The report](docs/research/2026-12-25-compiled-modules.md#pausing) has the reasons.

## Work on it

`src/Writer.cs` writes the C#, and `Compiled.cs` of the core holds what it calls.

```sh
test/run.sh net limits              # limits, traps, changes between the kinds; seconds
test/run.sh net spec 3.0            # the official tests, each module as C#. HALF=1: only every second function or so
test/run.sh net random 1 2000 ""    # random modules against V8
test/run.sh il2cpp spec 3.0         # any of them as il2cpp code; ARCH=arm64 with qemu
test/faults.py                      # do these notice faults? Seven minutes
bench/speed.sh                      # speed, size and time to build; MODULE=lua for Lua
bench/profile.sh OUT                # the profile of QuickJS that the numbers use
```

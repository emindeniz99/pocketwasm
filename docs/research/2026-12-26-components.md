# Components and WASI 0.2 and 0.3: how, and what it costs

2026-12-26. The question: a game should run plugins and programs that compilers make for the Component Model. Three ways were on the table.

- **(a) A tool for the developer** that turns a component into core modules and a small module or C# file with the glue.
- **(b) A loader in C#** behind the define `WASM_COMPONENTS`, off unless asked for.
- **(c) The loader as a plugin** in WebAssembly.

**Decision: (b), and WASI as plugins on top of it.** Nothing of the core changed, so the folders `src/PocketWasm.Components` and `plugins/components` can be deleted again without a trace in it.

## Why

| | (a) tool | (b) loader in C# | (c) plugin |
|---|---|---|---|
| A game without components pays | 0 | 0: the library is the same file, byte for byte | doors in the core |
| A game with components pays (ARM64, `-Os`, zipped) | glue for each one | 119 KB once, [61 to 95 since the evening](#smaller) | not built |
| A stranger's file, straight from a server | no: somebody has to run the tool first, and the file that arrives is no component | yes | yes |
| Two components that call each other | only when they are turned together | yes | yes |
| Async: several calls that wait at one time | needs what (b) has for it | yes | needs what (b) has for it |
| Who checks the types | the tool, on the developer's machine | the game, with the official tests | the plugin |

**Numbers for (a).** `jco` 1.44 is such a tool, with JavaScript as the glue. For a Rust program for wasm32-wasip2 it wrote 198,513 bytes, 21,565 when minified and zipped. For a plugin with two functions, one list, one record and one variant it wrote 59,576 bytes, 10,949 minified and zipped. That is with the glue for WASI itself in a library of its own.
C# that IL2CPP compiles would be larger than minified JavaScript. By these numbers (a) costs less than (b) up to five or ten components.

**The size was not what decided.** This engine is there so that a game can take a file that did not exist when it was built. With (a) such a file needs a build step in between, and the glue has to be a module, since a phone cannot load C#. That module needs to reach into the memories of two others, and has to stop one call and go on with another one for async. The core has the first of these through several memories. The second is what most of `Tasks.cs` does, in C#. So (a) would have needed half of (b) all the same.

**Why not (c).** A plugin cannot make instances of modules, look at their types, or call a function whose type it does not know. The core would need doors for all three, and each door is C# in every game that wants plugins, for all time. `Joiner` is the closest thing, and it joins modules to the memory of their maker, while a component wants its modules apart.

**What stays open.** (a) can still be built on top, and on the device too: [the converter](#the-tool-on-top) exists since the evening.

## What was measured

Machine code and metadata of a program for ARM64, `-Os`, each zipped, less the same program with empty classes. `bench/size.sh` has these lines now.

| Stripping level High | adds, zipped |
|---|---:|
| core with the validator | 53,349 |
| and pausing, which components need | 58,425 |
| and components | 177,825 |
| components without the validator | 164,316 |
| core with the validator, pausing, services and several memories | 88,665 |
| and components for WASI | 205,957 |
| everything | 157,144 |
| everything and components | 276,185 |

Components add 117 to 119 KB. Of the 168 KB of machine code behind that, 28 % is the class that reads and links definitions, 9 % the way of values between memories, and some 10 % the tasks. Small functions made by closures take 17 KB, and .NET's dictionary for these types some 12 KB.

WASI in C# would have come on top. As plugins the two versions are downloads of 11 and 10 KB with gzip, and 0.4 will need no new game.

## Smaller

The table above is the first version. The same day the loader lost a fifth of its size without losing a function, and got a tick for async. Added to the same build without components, in bytes:

| Stripping High, ARM64, `-Os`, zipped | first version | now |
|---|---:|---:|
| everything about components, with services and other memories | 117,292 | 95,223 |
| without async (`WASM_NO_ASYNC`) | | 75,950 |
| without async and without the validator | | 60,845 |
| Unity's package, stripping Minimal: *Component Model* | 109,599 | 95,851 |
| Unity's package, stripping Minimal: *Async in components* saves | | 21,333 |

The aim was 60 KB for components with WASI 0.2. **That works only without the validator.** With it the least is 76 KB: the rules for names and types and their words cost 15 KB, and a game that takes files from strangers needs them.

What saved bytes, from most to least:

- One class for all functions that the standard gives to modules, with a `switch` over their number in the file. Before each was a closure or a class of its own.
- Small lists and maps of our own in place of `List<T>` and `Dictionary<K, V>` at each use. IL2CPP writes 12 to 60 bytes into each function that uses one, even for a type that is there already.
- Fields that never change in one class. A class with such fields makes each call of its static functions ask whether they are ready.
- Constructors in place of objects with their fields in braces, and one function for each phrase that the reader repeats.
- An encoder for texts of our own. The first use of one of .NET's encodings brings six of them.

All fixed words of errors together cost 4.9 KB. They stayed.

## After the attack

An agent that did not write it attacked this part for hours: [the fourth round](2026-12-26-attacks-around.md#fourth-round). Of its 18 faults 17 are repaired, each in a commit with its cause, and `test/check.sh` runs that part of the attack. The last one was none: wasmtime 52 traps when a task ends without its result, and the newest official test says that only who waits for the result does.

Two things came out on the way that the attack had not found:

- **Two towers of 60 types of instances that are compared never ended.** To say whether two types are the same they were compared from both sides, so twice as often for each floor. The bomb for it existed and wrote its types wrong.
- **Most of the stack that C# and a component took by turns was not the calls.** Each turn caught an error and threw it again, and .NET keeps the stack of all of them until the last one is through. Now a turn takes 1.7 KB as IL2CPP code, 1 KB on .NET and 3.2 KB on Mono, with an error at the bottom too.

## The tool on top

The question of the evening: can components work without anything in the app, with all of it from a server? For components without async they can. [plugins/components/join](../../plugins/components/join/README.md) is a plugin of 23 KB with gzip that makes one ordinary module of a component and its plugins, on the device, once. The plain core runs that module.

| The same game, ARM64, `-Os`, stripping High, zipped | adds |
|---|---:|
| the module, and C# by hand for its two functions | 3 KB |
| the module, and `ConvertedComponent.cs` for any function | 22 KB, or 27 with calls that pause |
| the component, with the loader without async and without the check | 65 KB |

The first number is from the trial of the afternoon. `ConvertedComponent.cs` has the API of the loader. 13 of its 30 KB of machine code read and write values. The aim was 10 KB, zipped. That would need another API, one that does not give the game an `object`.

| As IL2CPP code on x64 | shop, 77 KB | TinyGo program, 379 KB |
|---|---:|---:|
| first start: convert, check, keep | 25 ms | 100 ms |
| later starts: find | 0.7 ms | 1.8 ms |
| memory while it converts | 2.4 MB | 6 MB |

### How much of the standard this way covers

The 1,876 commands of the official tests, each component by itself through the converter:

| | |
|---|---:|
| pass, whole and in slices of 7 steps | 860 |
| need async, streams or futures, and are refused with a reason | 720 |
| are wrong and are taken | 296 |
| fail | 0 |

The 296 break rules about names, versions and which type somebody else may see. The converter does not check those, and [a list](../../plugins/components/join/README.md#components-from-strangers) says why they harm no game. It compares the types of functions between components, and the core checks the module. 5 x 300 damaged components end in a reason or in a module that is checked like any other.

Of the 73 programs for WASI 0.2, 62 pass. The other 11 fail with the loader too, for want of links or because the official adapter stops. A program in Go (TinyGo 0.45) and one in C (WASI SDK 35) work as well.

### What exists, and what it leaves over

Tried on 2026-12-26 with the shop and its WASI plugin, a component of 120 KB:

| Tool | What comes out | What is left to do |
|---|---|---|
| `wasm-tools component link` 1.264 | a component, from modules made for dynamic linking | the other direction |
| `wasm-tools component unbundle` | the program's module of 63 KB, and a component of 16 KB that imports it | the component still needs a loader |
| `wac plug` 0.12, `wasm-tools compose` | one component of several | everything |
| `jco transpile` | three modules and 225 KB of JavaScript | the glue is JavaScript, which a game cannot run |
| `wasm-merge` of Binaryen, on the three modules of `jco` | one module with two memories and 53 imports | the imports are the JavaScript of `jco`: resources, copies, context |
| [Meld](https://github.com/pulseengine/meld) 0.77 | one module of 98 KB with two memories, the glue between the components inside | 28 functions for resources, which the game has to write, and a core with several memories |

Meld has the same aim and came closest. It refuses to put this shop into one memory unless all parts are built again with their relocations. Its README also warns that 0.77.0 and older "can produce programs that compute wrong results without an error", with no fixed version yet.

### Three versions in one day

1. **With wasmtime's library**, in Rust. It takes components apart and writes the glue. It worked at once and told us that the way is open. As a plugin it has 450 KB with gzip at best, because it brings a whole validator, and it needs 240 to 500 ms on .NET.
2. **The same with a generator of C#** for each interface: 6.5 KB for two functions. A game would have to know its plugins when it is built, which is just what a plugin from a server is not for.
3. **Our own converter** in C. It reads definitions as the loader does. Values between two components are copied by a runtime that reads a description of their types, in place of code for each type. So the converter writes little code itself, and the runtime is where tasks can go later. It replaced both others.

### What it costs

- **The program and its plugin are no longer apart.** A program with a fault can write into the memory of its WASI plugin. It still cannot reach the game.
- Calls from the program to its plugin are slower than with code made for each type. One `offers`, which reads a file, takes 104 us on .NET. With wasmtime's glue it took 70, and with the loader it takes 107.
- The game downloads the converter once, 23 KB.

## How it works

- **One evaluator walks the definitions, twice.** The first time it only knows types, which is the check. The second time it makes instances. So the rules for names of things exist once.
- **Tasks take turns on the one stack of the store.** The engine pauses a call where it stands, so only the newest can go on. Here the registers and frames of a paused call are put aside and come back to the same place. That costs a copy of the part of the stack that the call uses, and no thread of the system.
- **Calls between components do not nest in C#**, so a long chain of them does not use up the stack of the game.
- **Everything that a component chooses takes fuel or memory from the limits of its store**: comparing types, copying texts, tasks, handles, streams.
- **A WASI plugin names the memory of the game's function.** Its functions take a `list<u8>`, which a plain C# function of the class `Imports` sees as a place and a length. Nothing is copied on the way.

### No doors in the core

A component says for each function whose memory its places mean, while the core asks the module that calls. The loader goes around that: it makes a module of 18 bytes that only imports the memory, and calls the C# function from there. The plan had two doors on a wish list, and both were tried on 2026-12-26:

1. **A `Call` with a memory that somebody names**, a field and a parameter in the core.
2. **A call of a C# function with that `Call` from other C#.** It needs no door. `Store` is a partial class and the components are compiled into the same library, so `Store.CallRaw` in their own folder does it.

For the first one there is also a way without the core: a constructor of `Instance` in the folder of the components, for an instance with nothing but a memory.

| Bytes of code and metadata, zipped, ARM64, `-Os`, stripping High, over an empty program | now | the door | the constructor |
|---|---:|---:|---:|
| smallest core, no components | 46,707 | +306 | 0 |
| every part, no components | 158,645 | +793 | 0 |
| components without async and without the check | 143,134 | +15 | +227 |
| every part and components | 253,201 | +770 | +754 |

The door costs a game without components bytes and saves none for one with them. The constructor saves none either. So the module of 18 bytes stays. Measured with `bench/size.sh NAME=TICKS@FOLDER` on copies of the sources. A zipped size moves by some hundred bytes when only the order of the code changes, but the machine code without components grows too: by 168 and 668 bytes, not zipped.

## How it was tested

| | |
|---|---|
| Official tests of the Component Model, commit `5a1a972d` | 81 of 81 files, 1,876 commands, whole and in slices of 1, 7, 50 and 1,000 steps, on .NET, Mono and il2cpp. wasmtime 52.0.1 passes 75 of the 81 files; the other six use newer syntax |
| Programs for WASI | 84 of 104 pass, on .NET, Mono and il2cpp. 16 want links between files, 4 stop in the official adapter, in wasmtime too |
| A Rust program for wasm32-wasip2 and wasm32-wasip3 | the same output and number at the end as in wasmtime |
| A plugin in JavaScript, by ComponentizeJS 0.25.1 | works. 11 MB, read in 0.4 s on .NET |
| Damaged components | 600,000 with changed bytes, and 60,000 more on the last state: each ends in a `WasmTrap`, the slowest after 0.5 s. On 43,000 of them the verdict was compared with wasm-tools 1.264; one kind of difference is left, resources with a number of 64 bits, which wasm-tools takes with a feature that is off by default |
| Damaged programs with WASI, or with a damaged plugin | 3,000: 0 wrong |
| The side of C# | 50 tests: values of every type there and back, late results, streams, resources, calls inside of calls, mistakes of the game |
| Planted faults | `test/Faults/components.py`: 30 of 30 noticed |
| Small files that ask for much | 17 kinds, such as types that double 40 times: each is refused within a second and 250 MB of short-lived memory |

## What the tests found

- `Copy` gave a named type a new identity, so two uses of one record did not fit.
- Damage found that an import could equal an exported resource, and that `thread.new-indirect` took any table. wasm-tools refused both.
- A component without the check that starts itself used up the stack of C#. There is a limit now.
- A Rust program for WASI 0.3 was refused, because the check asked for a memory where only a future of texts crosses. The official tests have no such function.
- C#'s end of a stream lost what a reader left of a write.
- A program's last words were lost when it failed right after `println!`, because the plugin had them in its buffer. It now waits with an empty read, and writes before the program goes on.
- C# in a call that goes on in pieces, which calls the component again, ran out of steps. A planted fault that nobody noticed led to it.
- Our class for a file was called `Component`, as Unity's is. The check of the Unity package found a second name of that kind.
- Under il2cpp `GC.GetAllocatedBytesForCurrentThread` stops the program. Only a test used it.

## Not done

- Sockets. Http came the same day: [WASI beyond files](2026-12-26-wasi-beyond-files.md).
- Speed was not measured. Each call of a component costs a few objects of C#.
- A generator for C# classes from an interface.
- Real phones. il2cpp ran on Linux for x64.

## Sources

WebAssembly/component-model `5a1a972d35f3583bc818577cf787ecf21f8bc0a2`; WebAssembly/WASI 0.2.12 `281ba75fafcd50961ef55f9e52747afcc9b71ede` and 0.3.3 `bf2d026a9bf38c46fe157436f444ead6c2876e08`; WebAssembly/wasi-testsuite, tests for 0.3 from the branch prod/testsuite-all, `3db7f5d1bf71ef31024aa153807e2f243b2e6d24`. wasm-tools 1.264.0, wasmtime 52.0.1, jco 1.44.0. Only read or run; no code of theirs is in this repository.

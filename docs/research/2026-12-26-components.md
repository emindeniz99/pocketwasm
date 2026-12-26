# Components and WASI 0.2 and 0.3: how, and what it costs

2026-12-26. The question: a game should run plugins and programs that compilers make for the Component Model. Three ways were on the table.

- **(a) A tool for the developer** that turns a component into core modules and a small module or C# file with the glue.
- **(b) A loader in C#** behind the define `WASM_COMPONENTS`, off unless asked for.
- **(c) The loader as a plugin** in WebAssembly.

**Decision: (b), and WASI as plugins on top of it.** Nothing of the core changed, so the folders `src/WasmCore.Components` and `plugins/components` can be deleted again without a trace in it.

## Why

| | (a) tool | (b) loader in C# | (c) plugin |
|---|---|---|---|
| A game without components pays | 0 | 0: the library is the same file, byte for byte | doors in the core |
| A game with components pays (ARM64, `-Os`, zipped) | glue for each one | 119 KB once | not built |
| A stranger's file, straight from a server | no: somebody has to run the tool first, and the file that arrives is no component | yes | yes |
| Two components that call each other | only when they are turned together | yes | yes |
| Async: several calls that wait at one time | needs what (b) has for it | yes | needs what (b) has for it |
| Who checks the types | the tool, on the developer's machine | the game, with the official tests | the plugin |

**Numbers for (a).** `jco` 1.44 is such a tool, with JavaScript as the glue. For a Rust program for wasm32-wasip2 it wrote 198,513 bytes, 21,565 when minified and zipped. For a plugin with two functions, one list, one record and one variant it wrote 59,576 bytes, 10,949 minified and zipped. That is with the glue for WASI itself in a library of its own.
C# that IL2CPP compiles would be larger than minified JavaScript. By these numbers (a) costs less than (b) up to five or ten components.

**The size was not what decided.** This engine is there so that a game can take a file that did not exist when it was built. With (a) such a file needs a build step in between, and the glue has to be a module, since a phone cannot load C#. That module needs to reach into the memories of two others, and has to stop one call and go on with another one for async. The core has the first of these through several memories. The second is what most of `Tasks.cs` does, in C#. So (a) would have needed half of (b) all the same.

**Why not (c).** A plugin cannot make instances of modules, look at their types, or call a function whose type it does not know. The core would need doors for all three, and each door is C# in every game that wants plugins, for all time. `Joiner` is the closest thing, and it joins modules to the memory of their maker, while a component wants its modules apart.

**What stays open.** (a) can still be built on top: a tool that joins a component into one module would save a game 119 KB when it has a single plugin without async. Nothing in (b) stands in its way.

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

## How it works

- **One evaluator walks the definitions, twice.** The first time it only knows types, which is the check. The second time it makes instances. So the rules for names of things exist once.
- **Tasks take turns on the one stack of the store.** The engine pauses a call where it stands, so only the newest can go on. Here the registers and frames of a paused call are put aside and come back to the same place. That costs a copy of the part of the stack that the call uses, and no thread of the system.
- **Calls between components do not nest in C#**, so a long chain of them does not use up the stack of the game.
- **Everything that a component chooses takes fuel or memory from the limits of its store**: comparing types, copying texts, tasks, handles, streams.
- **A WASI plugin names the memory of the game's function.** Its functions take a `list<u8>`, which a plain C# function of the class `Imports` sees as a place and a length. Nothing is copied on the way.

The core's own way to say this would be a `Call` with a chosen memory. Without it the loader makes a module of 18 bytes that only imports the memory, and calls the C# function from there.

## How it was tested

| | |
|---|---|
| Official tests of the Component Model, commit `5a1a972d` | 81 of 81 files, 1,876 commands, whole and in slices of 1, 7, 50 and 1,000 steps, on .NET, Mono and il2cpp. wasmtime 52.0.1 passes 75 of the 81 files; the other six use newer syntax |
| Programs for WASI | 84 of 104 pass, on .NET, Mono and il2cpp. 16 want links between files, 4 stop in the official adapter, in wasmtime too |
| A Rust program for wasm32-wasip2 and wasm32-wasip3 | the same output and number at the end as in wasmtime |
| A plugin in JavaScript, by ComponentizeJS 0.25.1 | works. 11 MB, read in 0.4 s on .NET |
| Damaged components | 600,000 with changed bytes, and 60,000 more on the last state: each ends in a `WasmTrap`, the slowest after 0.5 s. On 43,000 of them the verdict was compared with wasm-tools 1.264; one kind of difference is left, resources with a number of 64 bits, which wasm-tools takes with a feature that is off by default |
| Damaged programs with WASI, or with a damaged plugin | 3,000: 0 wrong |
| The side of C# | 46 tests: values of every type there and back, late results, streams, resources, calls inside of calls, mistakes of the game |
| Planted faults | `test/Faults/components.py`: 18 of 18 noticed |
| Small files that ask for much | 14 kinds, such as types that double 40 times: each is refused within a second and 250 MB of short-lived memory |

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

- Sockets and http.
- Speed was not measured. Each call of a component costs a few objects of C#.
- A generator for C# classes from an interface.
- Real phones. il2cpp ran on Linux for x64.

## Sources

WebAssembly/component-model `5a1a972d35f3583bc818577cf787ecf21f8bc0a2`; WebAssembly/WASI 0.2.12 `281ba75fafcd50961ef55f9e52747afcc9b71ede` and 0.3.3 `bf2d026a9bf38c46fe157436f444ead6c2876e08`; WebAssembly/wasi-testsuite, tests for 0.3 from the branch prod/testsuite-all, `3db7f5d1bf71ef31024aa153807e2f243b2e6d24`. wasm-tools 1.264.0, wasmtime 52.0.1, jco 1.44.0. Only read or run; no code of theirs is in this repository.

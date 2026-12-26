# Decisions

What is settled and why. Change this page before the code that it describes.

**The order of wishes:** a small download, safety, portability, room to grow, then speed. Where size costs speed, a define decides.

- **Register code, made at a function's first call.** An operand that only copies a variable or is a constant gets no instruction. So the start is short, and an instruction is one entry of an array: one check of its bounds.
- **A program's files are numbers on the disk, and their names stand in an index** (2026-12-26). The first version gave the names to the system and checked them. Its listing of folders pulled 230 KB of .NET's machine code into the game, 114 KB zipped; with the index all of it is 25 KB.
  The checks for links, `NUL`, `a:b`, names that differ in case and renames in two steps are gone, because nothing of that can happen. The price: a person who looks into the folder sees numbers, and each new or renamed file writes the index.
- **WASI comes as a plugin of 4 KB** over C# functions that know nothing of it, so the next interface needs no new game. The class `Wasi` stays for programs without files, because it is a third of the size.
- **Components are read by C# behind a define that is off, and WASI 0.2 and 0.3 are components of their own** (2026-12-26). Since the evening [a plugin](../plugins/components/join/README.md) does the same, async included, with nothing or a few KB in the app, and is the main way. The loader stays for a first start without a wait, and for a game that has to refuse each wrong component. [The three ways, with numbers](research/2026-12-26-components.md). The core has no line for it: deleting `src/WasmCore.Components` and `plugins/components` takes it back.
- **Components get no door in the core** (2026-12-26). A `Call` with a memory that somebody names would cost every game 0.3 to 0.8 KB, zipped, and save components nothing. [Measured](research/2026-12-26-components.md#no-doors-in-the-core).
- **Tasks of a plugin are stacks: six functions under the name `stacks-1`, whose meaning stays** (2026-12-26). They work in every build and carry [all of the stack switching proposal](stacks.md#these-functions-or-the-instructions-of-the-proposal), which was tested with a converter before the names were fixed. The instructions themselves are behind `WASM_SWITCHING`, off, because the proposal can change and no compiler makes them. A stack that asks the game does not hold up the others: `resume` says so.
- **No main loop with pointers.** [They bring 1.16 times](research/2026-12-26-unsafe-trial.md), and each check would be a line that somebody can forget. What a game knows when it is built runs 8 to 10 times faster through [tools/to-csharp](../tools/to-csharp/README.md), in safe C#.
- **No cache of translated code.** [It would save 3 ms](research/2026-12-26-translated-code.md).
- **Memory is a list of `int[]`, one for each 64 KB that somebody wrote to.** [Why, with numbers](memory.md). The check of .NET is also the check of the standard. Bytes in one word need a shift; a value across two words takes a slower way. C# functions see bytes through `MemoryMarshal.AsBytes`, the one use of that class: it cannot leave the array.
- **All of WebAssembly 3.0, each part with a define that takes it out.** Real threads are out until somebody needs them; `WASM_ATOMICS` has their instructions for a store that runs one thing at a time.
- **The core asks il2cpp for the checks of arrays and of null itself, on the assembly** (2026-12-26). For WebGL Unity leaves them out unless a game changes a setting, and a module wrote outside of its memory. An attribute on each class misses its lambdas and the classes in it. On other platforms it changes not a byte of C++. The attribute is not public, because games have one of the same name, so a game that copies `plugins` also copies `Checks.cs`.
- **WebGL has limits of its own, `Nesting` 100 and `NativeStack` 256 KB** (2026-12-26). The end of a browser's stack is no exception of C#: it ends the page. An iPhone gives 1 MB, and a frame there takes up to three times what clang takes. [Measured](research/2026-12-26-stack-in-webgl.md).
- **In WebGL a game may hand a module to the browser's own engine, one module at a time, and the interpreter stays** (2026-12-26). Tried and recommended, not built: 17 times as fast on average, 10 KB more, and the counter for steps goes into the module, because a browser cannot stop one. Memory is copied, and what shares a memory, pauses or is saved stays interpreted. [The trial](research/2026-12-26-the-browsers-engine.md).
- **References are whole numbers:** a function is its number in the store, a reference of C# is a number that C# gives out. So tables and registers hold no objects.
- **Objects of garbage collection live in one `int[]` of the store**, with a collector of the core. [Why, with numbers](objects.md).
- **A small app gets modules of 3.0 from a tool that translates them** (2026-12-26). [tools/lower](../tools/lower/README.md) makes a module of Kotlin run 1.3 times as slow as with the core's own collector, with 2 KB in the app in the place of 40. An engine inside of the engine was 58 times slower. The machine that publishes does it; a phone can. [Numbers and how](research/2026-12-26-lowering.md)
- **The module keeps the list of what the game holds of it**, not C# with weak references: the first version did it there, and cost an app 4.2 KB and not 1.9. The price: the game has to say when it lets go.
- **Objects of C# in a small app live in a list of the store** (2026-12-26), because `Dart.cs` and `TeaVm.cs` give their texts to the module and the core has no collector there. The core looks through registers, waiting stacks, globals and tables when as many new ones came as were alive the last time. Whoever adds another place for registers adds it to `Sweep` in `Lowered.cs` too.
- **We ship no C# for physics in 3D** (2026-12-26). 50 boxes cost a cheap phone its whole frame when they are interpreted. [Measured](research/2026-12-26-physics-in-3d.md): Box3D as C# of `tools/to-csharp` does.
- **Null is 0**, so variables, tables and registers start as null by themselves.
- **Fuel counts instructions that ran.** The counter holds what is left plus the place in the code, so only jumps change it. Charging a whole loop for each round was wrong by a factor of 1,000 for the main loop of an interpreter.
- **Exceptions of the module that C# holds a number for** are found again by a collector that takes each number in a register for a reference. It keeps some too long, which does no harm.
- **A trap in C# code of the core is an exception of .NET that becomes a `WasmTrap` at the edge**, so the checks of arrays need no second check. Exceptions of your functions pass unchanged.
- **A paused call stays where it is**, on the stack of its store. Nothing is copied, so a pause costs nothing and the collector sees its objects. The price: of two paused calls in one store the newer one ends first. Two scripts that wait for each other need two stores.
- **What the main loop calls or reads must cost IL2CPP nothing** (found in its machine code on 2026-12-26; .NET shows none of it). A small function gets `AggressiveInlining`, or it is a call into another C++ file: that cost programs with floating point a quarter of their time. A class whose static functions the loop calls has no static field with a start value, or each call asks whether the class is ready: 5 to 7 percent of all programs.
- **The loop of the interpreter never goes on behind a call that saves its place.** When it could, IL2CPP's compiler kept what the call needs in memory, and each instruction took a sixth longer. .NET did not show it.
- **An exception of a module crosses C# functions**, as the standard wants it. An exception of the game does not become one of the module: it goes to the game.
- **What C# passes as a reference is checked at the edge**, against the type that the module gave. Its code does not look again.
- **A joined module leaves by making place.** Each of its functions is replaced by one that traps, and the next function of the same type that the same caller joins takes that number. So 20,000 modules one after the other need no more memory
  than one, a reference that somebody kept is never of another type, and nobody has to search for references. While C# functions stand between calls the module stays, because nobody knows what waits below them.
- **Compiled code belongs to one store.** It names functions and variables by their numbers there, which saves a step in each call.
- **A plugin for WASI without C# in between.** The next step: a memory from outside for a module that wants its own. Then a plugin reads and writes the memory of the program itself, and weighs less than the class `Wasi`, [with numbers](research/2026-12-25-wasi-plugin.md).
- **First a started module from the server, then `SavedStart`** (2026-12-26). [tools/started](../tools/started/README.md) makes it on the computer that builds the scripts: as fast, at the first start too, with nothing in the app, and a signature covers it. `SavedStart` has a define, `WASM_NO_SAVED_START`, and is out of Unity's *Small*; `Save` and `Restore` stay. [Measured](research/2026-12-26-started-by-a-tool.md).
- **No register code on disk.** It makes a start a fifth faster at best with the validator on, and it needs a validator of its own. [Measured](research/2026-12-25-saved-code.md); saved starts give more.
- **The place for compiled modules is off without `WASM_COMPILED`** (2026-12-26). Only a game that brings such a file needs it. While a compiled function runs, nothing can pause: its variables are on the stack of C#.
- **What one language wants of its host is a file of C# in `plugins/languages`**, and the core knows none of them (2026-12-26). They cost 0.5 to 40 KB, and a game takes the ones that it needs.
- **Our own format for signatures stays for now.** The one of tool-conventions is a work in progress and disagrees with its own tool. `plugins/signatures` reads it. Our section is called `signature.ed25519`, because theirs is `signature`: a tool that looks for one does not take the other for it.
- **No Lua or QuickJS in this project.** What C# has to know of an engine is some 100 lines (`samples/two-engines/QuickJs.cs`, `Lua` in `test/Use`) and belongs to the game or a package of its own.

## Not built, and why

- **An interpreter that Unity's Burst compiles.** It could win 14 % at most and needs checks of its own. [Why](research/2026-12-26-speed.md#would-unitys-burst-help)
- **One NaN on all devices, for games that replay.** Measured: 0.1 to 0.8 KB, and up to 19 % on code with much floating point. [Report](research/2026-12-26-same-bits.md)
- **Threads, stack switching, custom descriptors, half precision.** Later, in this order of use. [features.md](features.md) has the reasons.
- **`wasi:sockets`.** A game has better ways. [What it would take](research/2026-12-26-wasi-beyond-files.md#sockets)

## What waits for somebody

- **An expert in cryptography** has to look at the Ed25519 code of `src/WasmCore/Signature.cs` before you trust it.
- **Phones.** [unity/Trial](../unity/MAC.md) is an app that tries everything on one, and has not run there yet.
- **Names that can still change before a first release:** `Loader` with `Keep`, `Find` and the two for states; `Memory.Read` and `Write`; `Begin`, `Execution` and `Pending`; `Joiner`; `Services`; `Instance.Link` and `Prepare`; `Limits.NativeStack`.

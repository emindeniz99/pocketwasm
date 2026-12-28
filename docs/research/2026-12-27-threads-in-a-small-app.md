# Threads, stacks and what else a server may send to a small app

An app in the shops cannot learn what a server sends to it later. So the question was: which module of WebAssembly 3.0, or of a proposal that the core has a define for, could not reach an app with *Tiny* behind `tools/lower`? Modules for threads were the known gap.

1. **Atomic instructions cost the app nothing now.** They become ordinary ones with a check of the address. Only waiting needs C#, in the part for translated modules, which *Tiny* and *Full* have.
2. **All 34 files on npm that were built for threads run on the small core**, and 33 do every step as in V8, with the same bytes in memory. Nine of them have the exceptions from before 3.0 too and needed Binaryen until now.
3. **Stack switching comes too**, through the six functions of `Stacks`. All tests of the proposal pass that way.
4. **The search found eight faults in what was there.** Three gave wrong results without a word.
5. What stays out has its reason in the [README of the tool](../../tools/lower/README.md#what-it-cannot-do). Nothing in that list waits for something in the app.

## Threads

| In the module | Becomes |
|---|---|
| load, store, `rmw`, `cmpxchg`, all 63 of them | the ordinary load and store, with a trap when the address is not a multiple of the size |
| `atomic.fence` | nothing |
| `memory.atomic.wait32`, `wait64` | a look at the value (1) and at the time (2). Only then a call of the game |
| `memory.atomic.notify` | a call of the game, or 0 when nobody else sees the memory |
| a shared memory, own or imported | one that is not shared, with its maximum |

A module cannot pause its own call and has no clock, so waiting has to be in the app. The first form shared the function of `WASM_ATOMICS` and added 2.4 KB. Now the module looks at the address, the value and the time itself, and C# only sleeps and wakes. The calls that wait stand in a row, so a turn among them needs no number.

Tested, on a core without `WASM_ATOMICS`:

- the official tests of the proposal: all 687 that run a module, those with waiting threads too. The other 227 of the 914 that the core passes say what a validator refuses, and the validator of the tool says it before.
- three kinds of random modules with atomic instructions against V8, 0 calls differ
- the waiting tests of `test/Safety/Atomics.cs`, the same file as for the core: who is woken first, a time that ends meanwhile, a call without `Begin`
- a program in Rust with mutexes, channels and four threads, whose host runs the threads by turns (`test/Threads`)
- the files of npm: `SMALL=1 docs/research/scripts/threads/run.sh`

## Stack switching

`test/Stacks/proposal` had a converter from the instructions to the functions of `Stacks`, to prove that those can carry the proposal. It is the first step of `tools/lower` now, with its glue inside of the module. What it makes has objects and exceptions, and the second step translates those.

One half of that was missing in the app, and no later tool could have added it. A stack that belongs to an object, such as a generator that a program drops in the middle, has to end when nobody has the object. On a core with objects its collector did that. With a translated module nobody did: 40,000 dropped continuations took more than 20 seconds and all the room there was. **Now the collector for translated modules ends them**: 0.4 seconds and 3 MB, .NET. A stack's registers count only when its owner is reached, so a stack that knows its own owner goes too.

All 241 checks of the proposal's tests, its examples and our own cases pass, whole and in slices of 7 steps and of 1. Several of them hand continuations from module to module; `wasm-merge` makes one of those before.

The component of the Unity package never gave a module the functions of `Stacks`. So a plugin with tasks from a server would not have started in a game that is out, although *Tiny* has the code. It gives them now to a module that imports them. A program for threads imports its memory, which the component does not make either; there the tool helps, with `-memory`.

## Faults that were there before

The core's own tests in `test/Spec/own` had never run translated. They, the proposal's tests and one look at each `fail` of the tool found these:

| Fault | What happened |
|---|---|
| A table for tail calls that `table.init`, `table.copy` or a first value fills | the tail call took the function that stood there before. **Wrong result** |
| An exception that an object or a global keeps did not hold the object that it carries | the collector gave that object's place to another one. **Wrong result** |
| A global of type `exnref` that begins with null | was not null. **Wrong result** |
| A global whose first value begins with a vector and goes on | the module was not valid |
| `own` of a translated module on a core with objects | the stack ended at the next collection, though its owner was there |
| A module that exports `lower.whole` itself as `lower.slow` | C# ended in a `NullReferenceException`, and not in a `WasmTrap` |
| A mutable global with a reference that the game changes | the module did not notice |
| A table of objects in a module without any other object | was refused |

Each has a test now, and a planted fault that the tests notice. `lower.mjs` lets V8 look at what it made before it writes the file.

New besides: `memory.discard`, elements that are expressions or stand at a sum in tables for tail calls, copies between two kinds of tables, imported globals that change and have a reference, and `-hide` for functions and tables that the game cannot use.

## Size

What the part for translated modules (`WASM_NO_LOWERED` takes it out) adds to *Tiny*, in bytes of a download (`tools/sizes.py`: IL2CPP, ARM64, `-Os`, program and metadata zipped):

| | Minimal | High |
|---|---:|---:|
| before | 4,887 | 4,935 |
| now | 7,100 | 5,942 |

Waiting is most of these 1.0 to 2.2 KB, and the owners of stacks are the rest. (The linker makes numbers of a few hundred bytes jump: *Tiny* itself is 0.3 to 1 KB larger in the same run, where the component got three lines.) An app without the define grows by nothing, and the main loop is the same code. The define `WASM_ATOMICS` would have been 3.6 and 2.3 KB on top.

A game that wants the old size can leave the waiting out only together with all pausing, `WASM_NO_PAUSE`. A tick of its own for 1.5 KB seemed one choice too many.

The tool itself is 339 KB zipped as a module, 46 more than before.

## Open

- No phone has run a translated program for threads. The instructions are the ordinary ones, but the waiting has only run in .NET, Mono and IL2CPP on x64.
- Nobody measured how fast translated atomic instructions are against those of `WASM_ATOMICS`.
- With `AnyOrder` two calls of one translated module by turns were tried with exceptions only, not at length.
- No compiler makes the instructions for stack switching, so only tests have used that way.

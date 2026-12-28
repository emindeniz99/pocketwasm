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
- each line and branch of the collector, of the waiting and of the owned stacks in *Tiny*: `test/coverage.sh`
- a program in Rust with mutexes, channels and four threads, whose host runs the threads by turns (`test/Threads`)
- the files of npm: `SMALL=1 docs/research/scripts/threads/run.sh`

## Stack switching

`test/Stacks/proposal` had a converter from the instructions to the functions of `Stacks`, to prove that those can carry the proposal. It is the first step of `tools/lower` now, with its glue inside of the module. What it makes has objects and exceptions, and the second step translates those.

One half of that was missing in the app, and no later tool could have added it. A stack that belongs to an object, such as a generator that a program drops in the middle, has to end when nobody has the object. On a core with objects its collector did that. With a translated module nobody did: 40,000 dropped continuations took more than 20 seconds and all the room there was. **Now the collector for translated modules ends them**: 0.4 seconds and 3 MB, .NET. A stack's registers count only when its owner is reached, so a stack that knows its own owner goes too.

All 241 checks of the proposal's tests, its examples and our own cases pass, whole and in slices of 7 steps and of 1. Several of them hand continuations from module to module; `wasm-merge` makes one of those before.

The component of the Unity package never gave a module the functions of `Stacks`. So a plugin with tasks from a server would not have started in a game that is out, although *Tiny* has the code. It gives them now to a module that imports them. A program for threads imports its memory, which the component does not make either; there the tool helps. With `-memory` the module brings its memory, and `wasi.thread-spawn` gives -1 without the class `Wasi`, which *Tiny* does not have.

`test/Later` builds the game first and gives it the plugins after that. It has a plugin with a lock and a wait, a program in Rust with mutexes and a `Condvar`, and a generator with stack switching now.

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

What *Tiny* adds to a game, in bytes of a download (`tools/sizes.py`: IL2CPP, ARM64, `-Os`, program and metadata zipped):

| | Minimal | High |
|---|---:|---:|
| *Tiny* before this work, the newest core of 2026-12-28 | 139,421 | 129,591 |
| *Tiny* with it, on that same core | 142,864 | 132,403 |
| | **+3,443** | **+2,812** |

So waiting, the owners of stacks and three lines in the component are **3 KB** for every game with *Tiny* or *Full*. The compiled core alone grew by 2 KB as a DLL. That is not the "nothing" that this work set out for: the instructions cost nothing, and what a module cannot do itself has a price. The define `WASM_ATOMICS` would have been 2.3 to 3.6 KB for the threads alone. The main loop is the same code.

A game that wants the old size can take the whole part out with `WASM_NO_LOWERED`. A tick for waiting alone seemed one choice too many.

The tool itself is 339 KB zipped as a module, 46 more than before.

## Speed

IL2CPP for x64, `-O3`, one processor of a cloud machine, the best of 5 and of 12 runs, three times by turns:

- A lock, an addition, a store and a load, three million times ([atomics.wat](scripts/threads/atomics.wat)): 254 ms with `WASM_ATOMICS`, **80 ms translated**, with the check of each address. The core sends its atomic instructions out of the main loop to a function, and the ordinary ones stand in it.
- The word counters in Kotlin, OCaml, Dart, Java and MoonBit, translated, before and after the work on their collector: the same within 2%, which is what this machine wobbles.

## What ran at the end

On the merged core of 2026-12-28:

- `test/check.sh`: 97 parts right, one not. In `coverage` every place of *Tiny* is taken or has its reason, and two tests of time miss their limits on this machine (303 ms of 300, 27.9 ns a step), without this work too.
- `test/il2cpp.sh`, each part alone: right. It ended with 0 when a part failed since the morning of 2026-12-27, for its last part set the result back. Side by side its 16 parts need more than the 16 GB of this machine.
- `test/mono.sh`, `unity/check.sh` and `unity/Trial/check.sh`: right. In the Trial the test "it waited for them in frames" failed once and passed twice: it hopes that a server answers late.
- 115 planted faults in the tool and the collector, 49 in the waiting: all noticed.

## Open

- No phone has run a translated program for threads. The instructions are the ordinary ones, but the waiting has only run in .NET, Mono and IL2CPP on x64.
- With `AnyOrder` two calls of one translated module by turns were tried with exceptions only, not at length.
- No compiler makes the instructions for stack switching, so only tests have used that way.

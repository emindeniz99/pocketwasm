# What tasks as a plugin need from the core

2026-12-26. The aim: async, streams and futures of the Component Model come from a server as WebAssembly. The app has one small door for them, and `WASM_COMPONENTS` stays off.

**It works, tried on the same day** with [a patch](2026-12-26-door-for-tasks-trial.md) in a copy of the core. `test/ComponentConverter/tasks.sh` does it again:

| | Without the door | With it |
|---|---:|---:|
| official commands that pass, of 1,876 | 894 | 1,575 |
| left out | 686, async | 5: garbage-collected types, memories with 64-bit places |
| fail | 0 | 0 |
| wrong components that are taken | 296 | 296 |
| programs for WASI 0.2 and 0.3 that pass, of 104 | 62 | 84, as with the loader |

The same in slices of 7 steps and of 1, on Mono, and as IL2CPP code for x64. The loader's test of the C# side passes too: results that come later, streams and futures between the game and a component, calls inside of calls. Tasks, sets, streams and futures are in [tasks.c](../../plugins/components/join/tasks.c).

**One change of the door:** a stack that waits for a function of the game has to give control back, or everything else stands still until the game answers. So `resume` gives a third answer, 2, and the scheduler asks again later. That is eight lines: [door-that-waits.patch](scripts/door-that-waits.patch). My list below did not have it. [door-merged.patch](scripts/door-merged.patch) is the whole door for the core as it stands on the evening of that day, with this change and with the names that were decided: module `stacks-1`, functions `new`, `resume`, `suspend` and `end`.

**In one sentence:** `Execution.Run` has to go on with any paused call of a store, not only with the one that began last.

The main loop needs no new instruction and no new check. The rest below is a small C# class above the core, as `Joiner` is one for new code.

## Why the plugin needs it

[plugins/components/join](../../plugins/components/join/README.md) makes one module of a program, its plugins and a runtime. The runtime keeps the lists of the standard: tasks, waitable sets, streams, futures. All of that is numbers in memory, so it can be WebAssembly.

One thing cannot: a call that stands still in the middle while others run. The standard has three places for it.

| Place | Example |
|---|---|
| A task that waits without a callback | `waitable-set.wait`, `thread.yield`, C and Go |
| A plain call of an `async` function | a synchronous Rust program that reads a stream of WASI 0.3 |
| Backpressure | a second call into a component that is busy |

Tasks with a callback, as Rust makes them, return in place of waiting. They need no door, except where they do the second thing in the table.

## The calls

Four functions for modules. The scheduler in the plugin is itself a call that `Function.Begin` made, and all others run below it.

| Function | What it does |
|---|---|
| `make(f, argument) -> stack` | a new call of the function at place `f` of the caller's table, which takes one `i32`. Nothing of it runs yet |
| `resume(stack) -> i32` | runs that stack until it suspends (0) or ends (1). The caller stands still so long |
| `suspend()` | goes back to whoever resumed this stack |
| `end(stack)` | gives up a paused stack. Its registers are gone and none of its code runs again |

These are `cont.new`, `resume` and `suspend` of the stack switching proposal without values and without tags. So a module that uses the proposal could get the same later.

**Who may call them:** only the module, through C# functions that the game adds to its `Imports`. C# itself uses `Execution`, as today. `resume` traps for a stack that ended, that runs, or that waits for one above it. `suspend` traps outside of a stack.

## How it can work without a change of the main loop

`resume` and `suspend` are C# functions that call `Call.Wait`. Then the main loop ends as it does today for a late result, and the C# class picks what runs next:

```text
Run(steps):
  while steps are left:
    k = the stack on top of the chain, or the scheduler
    k.Run(steps left)
    k asked for resume(j):  j goes on top of the chain
    k asked for suspend():  k leaves the chain, the one below gets 0
    k is done:              k leaves the chain, the one below gets 1
    k waits for the game or has used its steps: return false
```

So the core has to give three things:

1. **`Run` for any paused call**, in any order. `IsBelow` goes away as a reason to do nothing.
2. **How many steps a `Run` used**, in every build. Today `Execution.Used` is there only with traces. Without it, two stacks that resume each other are a loop without an end.
3. **`Function.Begin` and `Pending.Done` from inside a C# function that a module called.** Both work today and have to stay.

The part for components has code for the first one, `PutAside` and `BringBack` in `Tasks.cs`. It copies the registers and frames of the paused call to an array and back to the same place, and keeps objects alive through a table. It passes the 1,876 official tests on .NET, Mono and il2cpp. If the core does this itself, that code can go, and the loader in C# gets smaller too.

An array of registers for each call would save the copy. But a joined program pauses with some hundred registers, and `Limits.Registers` is 128,000.

## What a trap does

- A trap in a stack ends that stack. It does not run into the stack that resumed it: `Run` of the C# class throws the `WasmTrap`, as a call without stacks does.
- The other stacks keep their registers and stay paused. The class then ends them all, because the standard says that nothing may enter an instance after a trap. The core need not know that.
- A trap must not change `top`, `depth` or `nesting` for the calls that are paused. This is the case to test most: a trap in the second of three stacks, then `Run` of the first and the third.

## How the limits count

| Limit | How |
|---|---|
| `Fuel` | One `Run` of the class shares its steps among all stacks that it goes on with. A new stack brings no fuel of its own |
| what cannot stop | as today: up to `Limits.Fuel` more for a call back from C#. Once for each `Run` of the class, not once for each stack |
| `Nesting`, native stack | stacks do not nest in C#, however long the chain of `resume` is. Each one has `nesting` 1 while it runs |
| `Depth`, `Registers` | for each stack from its own start |
| `Bytes` | the registers and frames of each paused stack, and some 200 bytes for the stack itself. That bounds how many a module can make. `end`, and coming to an end, give them back |

## What does not have to work

- Pausing through a C# function or through functions of `tools/to-csharp` stays impossible, as today. `resume` and `suspend` trap there.
- Saving a state while a stack is paused.
- Stacks of two stores in one chain.
- Values with `resume` and `suspend`. The plugin puts them into memory.

## What would settle whether it is good

- 0 bytes and 0 time for a game that has paused calls and no stacks, or a number that says what it costs. The main loop should be the same machine code.
- One `resume` and one `suspend`: below 1 us as IL2CPP code. A stream that hands over 64 KB at a time then loses nothing.
- 10,000 stacks that are made, resumed in random order and ended, against a model in C#, whole and in slices of 1 and 7 steps.

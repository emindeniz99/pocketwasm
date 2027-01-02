# Joining in every app: what was looked at

2027-01-02. A plugin may make WebAssembly while it runs and join it to itself (`wasm.join`, the class `Joiner`). Until today the part was off in *Tiny*, and the Unity component never gave it. An app that is out cannot learn it, so the owner chose to have it in every app before version 0.1.0. This page says what stood against it, what was wrong with the door, what it costs and what it gives. [The decision](../decisions.md), and [the door](../doors.md#webassembly-that-a-plugin-makes) as it is now.

## What stood against it

| The reason | Where | What became of it |
|---|---|---|
| "your C# does not compile" without the part, so a team sees before the release that it is missing | `unity/settings.md`, the table of the parts | it held only because the component did not add the functions. Stacks and translated modules are added there without C# of the game |
| "the game decides who may" | the page of settings | it was meant for plugins of strangers. Whoever writes the plugin makes the game, which was decided on 2027-01-01 for servers. Who takes modules of others has *Joins* |
| "decided, with reasons that still hold" | [the second look](2026-12-31-a-second-look-at-later.md) | the two above were these reasons |
| it had faults of the kind "used after it was freed" | [the brothers](2026-12-27-use-after-free-brothers.md), [finding 14](2027-01-01-security-review.md) | repaired, each with a test and a planted fault. The attacks ran again, also on the path through the component |

What the new code can do is no more than what the plugin can: it is checked in the same way, has the same functions, and counts against the same memory and the same steps.

## What was wrong with the door

It stays as it is for the life of an app, so each of these had to come now.

| Before | Now |
|---|---|
| `join` gave 0 for a module that it refused. Every other function at the door gives an error below 0, and one that is not there -52, which a plugin that looks for 0 takes for a good number | -45 and -48 |
| a full limit of memory ended the plugin | an answer, -48: it can let go of something, or go on without |
| a memory, tables, variables and tags of a joined module stayed counted until the plugin ended, and so did their places. After 64 modules with a memory of 64 KB the limit was full with 4 MB, and a store has 2,048 tables | they go with the module |
| a module that a joined module joined belonged to that one. When it went, nobody could let go of the other | it belongs to the plugin |
| `leave` said nothing about a module whose function still runs, and the next look was at the next `join` or `leave` | it gives how many wait, and `leave(0)` looks again |
| a later function of this kind would end a plugin at its start in an app of today | -52 |
| a saved state said nothing of joined modules. The memory in it says that they are there | an error, and a saved start is made anew each time and says why |
| a class with `[Guest]` took a joined module for a second guest and ended it | it is a part of the guest |

Nothing else was missing in what follows.

## The instruction of the proposal

`func.new` of the [JIT interface](https://github.com/WebAssembly/jit-interface) makes one function of the bytes of its code. It is in phase 1, without tests, and its text is that of 92ca4e20, which the define `WASM_PROPOSALS` has here. Can a later tool make calls of `wasm.join` of it, for the apps of today? **Yes, with the door as it is.** `test/Safety/JoinDoor.cs` does by hand what the tool would write:

- What an "environment" lists, functions, variables, a memory, a table, the tool exports, and the module around the new code imports them in the same order. Then the numbers in the new code are right as they are.
- This module around it is known when the tool runs, but for two lengths.
- Its start function makes the table larger by one and writes down the place. There is the reference that `func.new` gives.
- A refused module is the trap that the proposal wants.

What stays different: nobody translates the new bytes, so they have to be what the app runs itself. In an app with *Tiny* that is WebAssembly 2.0 without vectors, with one memory. And nobody knows when the last reference is gone, so such a function stays, as it does with the instruction in this engine.

## What it costs

`tools/sizes.py try TINY`, ARM64 with Android's `-Os`, zipped, against the commit before:

| | Minimal | High |
|---|---:|---:|
| *Tiny* without the part | 186.0 KB | 180.0 KB |
| with the part as it was | 192.6 | 186.4 |
| with the finished door, and given by the component | 194.2 | 187.3 |

So 8.2 and 7.3 KB, and not the 4.2 to 6.3 that the table of parts had: that is what *Full* lost without it, which has some of its code for other parts. *Full* grows by 0.9 and 1.4. A module that never joins one pays with an object at each start. The main loop has not changed.

## What it gives

The sample language, [300 lines of C](../../samples/joins/tiny.c), as IL2CPP code for x64 with -O3 on a Xeon, in the game of `test/Later` with *Tiny*. The best of three, over three runs of the program:

| | It walks through the program | Translated |
|---|---:|---:|
| `fib(20)` | 11.5 to 16.4 ms | 0.32 to 0.33 ms |
| `primes(3000)` | 24.6 to 28.6 | 0.55 to 0.56 |
| `collatz(1000)` | 53.0 to 55.8 | 1.3 to 1.6 |

To translate the three, 373 bytes, check them and join them took 0.38 to 0.43 ms. The part *joining* of the app of `unity/Trial` with `TINY=1` does the same with the component alone, and then makes a new program in each of 1,800 frames. As a program of il2cpp for Linux, one was read, translated, joined, called and gone in 0.033 ms, and 2,000 of them left 32 bytes. **No phone has run it yet.**

## What was tried against it

- `test/Attack`: two joiners and stores that take turns, 5,000 modules in random order with paused calls between them and damaged ones, and each kind of part of their own: 0 bytes stay but for types, which count and which many modules share.
- `test/Safety`: 20,000 modules one after the other with a memory, a table and variables of their own, as many without, damaged ones, one that lets go of itself while it runs, stacks, paused calls.
- `test/NoMemory`: the device has no memory at each place where the engine asks for some.
- `unity/Check`, through the component: a module that joins in each of 216,000 frames, which is an hour; one that joins while a joined function waits for the game; `Load` and the end of the component in the middle of a joined function and while one waits; a saved start; a new version that joined something and failed, and the one before in its place.
- Planted faults for each of these, in `test/Faults/faults.txt` and `faults-hosts.txt`.

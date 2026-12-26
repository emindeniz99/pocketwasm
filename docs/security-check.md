# May it go into a product? A day for security

For somebody who has to say yes or no. It lists what tests show, what the pages only say, what is open, and what to look at in your day.

**In short:** no known fault lets a module out of the core, and many tests look for one. But it was begun on 2026-12-25, AI agents wrote it, only AI agents attacked it, and no expert from outside has looked. Take it for plugins that your own team makes and signs. For plugins of strangers put a process around it. Do not use the converter for components of strangers: [its open faults](#what-is-open) are real ones.

## What is shown, and what is not

| The pages say | What shows it | What nobody showed |
|---|---|---|
| a module reaches its own memory and your functions, nothing else | all official tests of 3.0 about the binary format. [14 hours of random modules](../test/Attack/2026-12-26-endurance.md) with the same results as V8 and wasmtime, and 12 million damaged ones | that no hole is left. On its second day a reader found that a valid module [could treat an object as one of another type](research/2026-12-26-repairs-after-the-attack.md#the-worst-first). |
| no `unsafe`, no native code, no packages | `grep -rnw unsafe src` finds nothing, and no project in `src` refers to a package | that il2cpp keeps the checks of arrays: in WebGL it does so only for files with [the lines of `Checks.cs`](../unity/settings.md#webgl). `Memory.cs` and `Frame.cs` use `MemoryMarshal`, to see an array of `int` as bytes and to measure the stack |
| time has a limit | `test/Safety` and `test/Attack` look for work that costs no steps | a limit in milliseconds: a step takes longer on a cheap phone |
| memory has a limit | the same tests | that `Limits.Bytes` is all of it. [Three things come on top](#what-limitsbytes-does-not-count) |
| a wrong module ends in a `WasmTrap` | 12 million damaged files, and 94,000 more [for this page](research/2026-12-26-a-stranger-follows-the-guides.md#the-third-walk). None ended in another exception | the same for the converter of components, where it is [not so](#what-is-open) |
| the tests notice a fault | [`test/Faults`](../test/Faults) plants more than 600 faults, one by one, and its run fails when no test notices one | faults of a kind that nobody thought of |
| signatures | 2,705 tests, with the vectors of others and against OpenSSL | that an expert in cryptography agrees. None has read it |

## Who attacked it

AI agents that had not written the part before them: one on the core, line by line, one on what stands around it, an independent reader, and more for components, events and signed orders. They found dozens of faults, and the reports say each. [The core](research/2026-12-26-repairs-after-the-attack.md), [around it](research/2026-12-26-attacks-around.md), [the review](research/2026-12-26-review.md), [async components](../test/AttackTasks/2026-12-26-report.md), [signed orders](../test/AttackOrder/2026-12-26-report.md).

**Not yet:** a person, a company, a reward for faults, a fuzzer that runs for weeks, Windows, macOS, and a finished game.

**Nobody looked at time as a leak.** A module runs in your process. Whether it can guess secrets of that process from how long things take is not studied. Without a clock among your functions it is harder; a process of its own is the answer.

## What is open

Each folder of attacks has a `known.txt` with the faults that stand. A test fails when a line there is no longer true.

| Where | What a stranger can do |
|---|---|
| **components through the converter** (`plugins/components`), above all async ones | hold the game for ever, take gigabytes that no limit counts, pass an object as one of another type, end in an exception that is no `WasmTrap`. Good components can get wrong data. [33 lines, with causes](../test/AttackTasks/known.txt) |
| components that call each other, 12 or more, with `ComponentFile` too | fill the stack of a thread, which ends the process. Only you can link so many |
| signed orders of events | nothing without the key on the phone. But whoever can write in your team's folder of events can get a signature for what nobody approved. [22 lines](../test/AttackOrder/known.txt) |
| the preview of events on a developer's computer | [read files outside of the folder](../test/AttackTools/known.txt) of a draft |
| the core | refuse one valid module that no tool writes, only with `WASM_PROPOSALS`. Two stores that call each other through your C# take twice the stack |

## What `Limits.Bytes` does not count

- **Reading a file** comes before there is a store. It takes up to 44 times the size of the file, and 256 MB at most: `new Module(file, true, 16 << 20)` allows less.
- **The registers of a store** are 1 MB. `Limits.Registers = 1 << 14` makes it 128 KB, and a plugin that needs more ends in a `WasmTrap`.
- **What your own functions keep.**

## Your day

1. **Run it,** an hour with the downloads: `test/check.sh safety`. Then change something in `src` that matters to you, a check of a bound for example, and see whether a test fails.
2. **Read [what nobody checks again](how-it-works.md#what-nobody-checks-again)** and [where the limits are counted](how-it-works.md#where-the-limits-are-counted). These two lists are where a hole would be.
3. **Read your own functions, all of them.** What a module can do is what you give it with `Imports.Add`. A number from a module is a stranger's number: check it before it is an index, a price or a path, and call `c.Spend` for work whose size it chooses.
4. **Try your own files:** [the program of this page](research/2026-12-26-a-stranger-follows-the-guides/day.cs) changes bytes in your modules and looks how each one ends.
5. **Decide by who writes the plugins:**

| Who writes them | |
|---|---|
| your team, and a hash or a signature says so | the engine keeps mistakes in, which is what it is best tested for |
| your customers, on a server | [limits, turns and logs](net.md#a-server-with-plugins-of-customers), in a process or container without your secrets, with a limit of the system on memory and time |
| anybody, on a player's device | no secrets in the app, and values that matter on your server. A player can change the app anyway |
| anybody, as components | with `ComponentFile`, and not with the converter today |

A hole? [SECURITY.md](../SECURITY.md) says what counts and where to send it.

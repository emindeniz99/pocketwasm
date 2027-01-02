# May it go into a product? A day for security

For somebody who has to say yes or no. It lists what tests show, what the pages only say, what is open, and what to look at in your day.

**In short:** no known fault lets a module out of the core, and many tests look for one. But it was begun on 2026-12-25, AI agents wrote it, only AI agents attacked it, and no expert from outside has looked. Take it for plugins that your own team makes and signs. For plugins of strangers put a process around it. [Little is known to be open](#what-is-open), which says how hard somebody looked and not that nothing is there.

## What is shown, and what is not

| The pages say | What shows it | What nobody showed |
|---|---|---|
| a module reaches its own memory and your functions, nothing else | all official tests of 3.0 about the binary format. [702,000 random modules](../test/Attack/2026-12-26-endurance.md), 14 hours of computing on four processors, with the same results as V8 and wasmtime in a build with all parts, and 12 million damaged ones | that no hole is left. On its second day a reader found that a valid module [could treat an object as one of another type](research/2026-12-26-repairs-after-the-attack.md#the-worst-first). |
| no `unsafe`, no native code, no packages | `git grep -nw unsafe src` finds nothing, and what runs in the game refers to no package. The generator for `[Guest]` uses Microsoft's compiler, while you build. With `WASM_BROWSER`, off at first, a WebGL game also has a file of JavaScript, which `src/PocketWasm/Browser.cs` calls by `DllImport` | that il2cpp keeps the checks of arrays: in WebGL it does so only for files with [the lines of `Checks.cs`](../unity/settings.md#webgl). `Memory.cs` and `Frame.cs` use `MemoryMarshal`, to see an array of `int` as bytes and to measure the stack |
| time has a limit | `test/Safety` and `test/Attack` look for work that costs no steps | a limit in milliseconds: a step takes longer on a cheap phone |
| memory has a limit | the same tests | that `Limits.Bytes` is all of it. [Some things come on top](#what-limitsbytes-does-not-count) |
| a wrong module ends in a `WasmTrap` | 12 million damaged files, and 94,000 more [for this page](research/2026-12-26-a-stranger-follows-the-guides.md#the-third-walk). None ended in another exception | the same for as long with components: 60,000 damaged ones, and thousands of async ones |
| the tests notice a fault | [`test/Faults`](../test/Faults) plants more than 600 faults, one by one, and its run fails when no test notices one | faults of a kind that nobody thought of |
| signatures | 2,705 tests, with the vectors of others and against OpenSSL | that an expert in cryptography agrees. None has read it |

## Who attacked it

AI agents that had not written the part before them: one on the core, line by line, one on what stands around it, an independent reader, and more for components, events and signed orders. They found dozens of faults, and the reports say each. All that a module can use are repaired. [The core](research/2026-12-26-repairs-after-the-attack.md), [around it](research/2026-12-26-attacks-around.md), [the review](research/2026-12-26-review.md), [async components](../test/AttackTasks/2026-12-26-report.md) and [their repair](research/2026-12-26-between-two-turns.md), [signed orders](../test/AttackOrder/2026-12-26-report.md).

Sanitizers, fuzzers led by coverage and a device without memory: [what they found](../proof/tools.md).

**Not yet:** a person, a company, a reward for faults, a fuzzer that runs for weeks, Windows, macOS, and a finished game.

**Nobody looked at time as a leak.** A module runs in your process. Whether it can guess secrets of that process from how long things take is not studied. Without a clock among your functions it is harder; a process of its own is the answer.

## What is open

This is the list of 2026-12-27. Each folder of attacks has a `known.txt` with the faults that stand. A test fails when a line there is no longer true.

| Where | What happens |
|---|---|
| imports, only with `WASM_PROPOSALS` | one valid module, which no tool is known to write, is [refused](../test/Attack/known.txt) |
| the stack of a thread | an overflow ends the process. The engine keeps within `Limits.Nesting` for all stores of a thread together, and what your own C# functions take comes on top. On .NET a function of yours that catches and throws again takes 16 KB for each turn |

## What `Limits.Bytes` does not count

- **Reading a file** comes before there is a store. It took up to 44 times the size of the file in what we tried, and a review of 2027-01-01 found one of 12 MB, all of it types, that took 1.1 GB for a moment, most of it garbage. What stays are its lists, 256 MB at most, with each parameter of a type counted: `new Module(file, true, 16 << 20)` allows less.
- **One store for each stranger.** In a shared one, a plugin can take the memory and the turn of the others. [One store or many](stores.md).
- **The first registers of a store,** 40 KB, and places for 256 calls. What a plugin needs more counts, up to `Limits.Registers` and `Limits.Depth`.
- **Exceptions in a browser,** only for a module that [the browser runs](browser.md). Those that the variables of functions keep are 21 MB at most in V8, for as long as the call goes on: 120,000 with four numbers each, measured in Node. Firefox and Safari were not measured.
- **What your own functions keep.**

## Your day

1. **Run it,** some ten minutes and the downloads: `test/check.sh safety`. Then change something in `src` that matters to you, a check of a bound for example, and see whether a test fails.
2. **Read [what nobody checks again](how-it-works.md#what-nobody-checks-again)** and [where the limits are counted](how-it-works.md#where-the-limits-are-counted). These two lists are where a hole would be.
3. **Read your own functions, all of them.** What a module can do is what you give it with `Imports.Add`. A number from a module is a stranger's number: check it before it is an index, a price or a path, and call `c.Spend` for work whose size it chooses.
4. **Try your own files:** in the folder of [this program](research/2026-12-26-a-stranger-follows-the-guides/day.cs), `dotnet run -c Release day.cs -- plugin.wasm` changes bytes in your module for 40 seconds and looks how each file ends.
5. **Decide by who writes the plugins:**

| Who writes them | |
|---|---|
| your team, and a hash or a signature says so | the engine keeps mistakes in, which is what it is best tested for |
| your customers, on a server | [limits, turns and logs](net.md#a-server-with-plugins-of-customers), a list and numbers in `HttpRules` if they ask servers, no `Sockets`, in a process or container without your secrets, with a limit of the system on memory and time |
| anybody, on a player's device | a list in *Servers* of the component, and numbers in its `HttpRules`, for at first a plugin asks any server over https, as often as it wants. The tick *Sockets* off, as it is at first: with it a plugin also reaches [whatever is in the player's home](sockets.md#to-whom). No secrets in the app, and values that matter on your server: [what it has to do](../tools/scripts/docs/your-server.md). A player can change the app anyway |

A hole? [SECURITY.md](../SECURITY.md) says what counts and where to send it. You want somebody else to look for a day? [A text to give them](ask-for-a-review.md).

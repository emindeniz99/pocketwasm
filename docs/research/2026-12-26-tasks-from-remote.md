# Async, streams and WASI 0.3 from a server

2026-12-26. The aim: nothing about components in the app but one small door in the core, and everything else as WebAssembly from a server. **It works with a copy of the core that has the door.** The core itself does not have it yet, so a game cannot use this today.

## What a game pays

ARM64, `-Os`, stripping level High, without a validator, zipped. Each line is what a small game grows by.

| | KB |
|---|---:|
| the converter with async, programs for WASI 0.3 and functions with a few numbers (`ComponentTasks.cs`) | 9 |
| the converter without async, functions with any values (`ConvertedComponent.cs`) | 28 |
| the converter with async, functions with any values | 42 |
| the loader without async | 66 |
| the loader with async | 86 |

The first line compares with a game that already runs a module in slices. The others compare with a game that has a module and cannot call it with texts and lists.

From the server come the converter, 71 KB (28 with gzip), and the plugin for WASI 0.3, 34 KB (10). With async the converter grew by 5 KB zipped. Its larger half, `join.c`, is now compiled for size, which costs 15% more steps, once for each component.

## Time

IL2CPP on x64, `-O3`, the best of five.

| | Converter | Loader |
|---|---:|---:|
| a Rust program for WASI 0.3, 318 KB, first start | 60 ms, of them 54 in slices | 13.6 ms |
| later starts | 5.8 ms | 13.6 ms |
| a call with two numbers that calls C# once | 7.4 µs | 6.4 µs |
| a call that waits for C# twice | 12.2 µs | 11.1 µs |
| 64 KB of a stream from C# through the component back to C# | 82 µs | 0.2 µs |

In the last line the component only hands the stream through. The loader then joins both ends in C#; the converted module copies the bytes. A phone was not tried.

## What passes

| | .NET | IL2CPP, x64 | Mono |
|---|---|---|---|
| 1,575 of 1,876 official commands. 5 are left out: garbage collection and 64-bit memories. 296 are wrong components that the converter takes | whole and in slices of 7 | whole and in slices of 7 | whole |
| 49 checks of the C# side: late results, streams and futures between the game and a component, calls inside of calls | yes | yes | yes |
| 84 of 104 programs for WASI 0.2 and 0.3. The loader fails with the same 20 | yes | yes | not tried |
| `wasi:http` 0.2 and 0.3, with the rules and a server | yes | not tried | not tried |
| 2,736 programs at random with tasks, streams, sets and threads, against the loader | yes | not tried | not tried |
| damaged components and modules: 80,000 on .NET, 10,000 on IL2CPP | a `WasmTrap` each time | a `WasmTrap` each time | not tried |
| threads, tasks, streams, sets and errors without end | a limit after a second | a limit after a second | not tried |

`test/ComponentConverter/tasks.sh` does what stands under .NET, some two minutes, with fewer damaged ones.

## Faults that the tests found

- The functions of `Services` ran one after the other, so a second sleep waited for the first. A program that gave up a request in the middle ended in a trap. Now the game takes as many calls as there are, and a cancelled one is over at once.
- A component with a function named `tasks` became a wrong module, because the scheduler had that name too.

## What the core has to bring

[door-merged.patch](scripts/door-merged.patch) is the whole door for the core of this day: paused calls that go on in any order, and the class `Stacks` with the module `stacks-1`. One thing in it is new since [the trial](2026-12-26-door-for-tasks-trial.md): `resume` answers 2 when the stack waits for the game. Without that one slow answer of the game stops all tasks.

With the class in the core, the define `WASM_STACKS` in the two C# files can become `!WASM_NO_STACKS`, and `tasks.sh` can join `test/check.sh`.

## Not done

- The phone app `unity/Trial` has no part for tasks, because its core has no stacks.
- Sockets, as with the loader.
- The 296 wrong components: [why they do no harm](../../plugins/components/join/README.md#components-from-strangers).

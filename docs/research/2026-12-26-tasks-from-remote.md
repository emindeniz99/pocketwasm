# Async, streams and WASI 0.3 from a server

2026-12-26. The aim: nothing about components in the app but one small door, and everything else as WebAssembly from a server. It works: the [converter](../../plugins/components/join/README.md) puts the tasks, streams and futures of the standard into the module that it makes.

## What a game pays

ARM64, `-Os`, stripping level High, without a validator, zipped. Each line is what a small game grows by.

| | KB |
|---|---:|
| the converter, programs for WASI 0.3 and functions with a few numbers (`ComponentTasks.cs`) | 6.8 |
| the converter, functions with any values, no async (`ConvertedComponent.cs`) | 29.5 |
| the converter, functions with any values and async (both files) | 40.9 |
| the loader without async | 66.2 |
| the loader with async | 87.4 |

The first line compares with a game that already runs a module in slices. The others compare with a game that has a module and cannot call it with texts and lists.

From the server come the converter, 71 KB (28 with gzip), and the plugin for WASI 0.3, 34 KB (10). With async the converter grew by 5 KB zipped. Its larger half, `join.c`, is now compiled for size, which costs 15% more steps, once for each component.

## Time

IL2CPP on x64, `-O3`. The starts are the best of five.

| | Converter | Loader |
|---|---:|---:|
| a Rust program for WASI 0.3, 318 KB, first start | 64 ms, of them 58 in slices | 13.5 ms |
| later starts | 5.9 ms | 13.5 ms |
| a task gives way and gets its turn again | 1.1 µs | 1.0 µs |
| a call with two numbers that calls C# once | 5.5 µs | 5.7 µs |
| a call that waits for C# twice | 11.1 µs | 10.1 µs |
| 64 KB of a stream from C# through the component back to C# | 79 µs | 0.3 µs |

In the last line the component only hands the stream through. The loader then joins both ends in C#; the converted module copies the bytes. A phone was not tried. Each turn makes a small object in C# for the garbage collector.

## What passes

On .NET and as IL2CPP code for x64, with `test/ComponentConverter/tasks.sh`, some two minutes:

- 1,575 of the 1,876 official commands, in one go and in slices of 7 steps. Five are left out, because they need garbage-collected types or 64-bit memories. The other 296 are wrong components that the converter takes, and [they do no harm](../../plugins/components/join/README.md#components-from-strangers);
- 49 checks of the C# side: late results, streams and futures between the game and a component, calls inside of calls;
- 84 of 104 programs for WASI 0.2 and 0.3. The loader fails with the same 20;
- `wasi:http` 0.2 and 0.3 with the rules, and on .NET with a server;
- 2,736 programs at random with tasks, streams, sets and threads, which have to say what the loader says;
- threads, tasks, streams, sets and errors without end: a limit after a second at most;
- 3,000 damaged components and modules: a `WasmTrap` each time. 80,000 others ran once on .NET.

On Mono the official commands and the 49 checks passed once.

## Faults that the tests found

- The functions of `Services` ran one after the other, so a second sleep waited for the first. A program that gave up a request in the middle ended in a trap. Now the game takes as many calls as there are, and a cancelled one is over at once.
- A component with a function named `tasks` became a wrong module, because the scheduler had that name too.

## Not done

- Sockets, as with the loader.
- A phone. `unity/Trial` has the programs for WASI 0.3 and the tasks without end in its part *converter*.

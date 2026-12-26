# C# goes into a converted component between two turns

2026-12-26. [An attack](../../test/AttackTasks/2026-12-26-report.md) found that the C# side of the [converter](../../plugins/components/join/README.md) gave good components wrong data. This is what was wrong at the root, how it is now, and what it costs.

## The cause

`Run(steps)` comes back at the next loop or call after so many steps. That can be in the middle of the `malloc` of a component, or of the converter's own code for streams. The C# side went into the module there: for the arguments of the next call, for values of a stream, for a late answer, for the end of a resource. A free block was given out twice, and one call got the text of another one.

The loader was right with calls, because its tasks live in C# and it begins a call only when no other one runs. With streams it had the same fault in one place, see below.

## Three ways that were looked at

| | |
|---|---|
| go on until the module stands still, then go in | simple, and right. But C# waits for as long as the component computes, so a slice of 2 ms can take a second |
| let the core not stop inside of some functions | the core would have to know which functions of a stranger are an allocator, and the main loop would have to look |
| **keep what C# wants, and do it between two turns** | what the loader does. The scheduler is part of the module and knows when it is between two turns |

The third one needs one export that may run at any time. It is called `wish` and sets one variable. The scheduler looks at it once in each turn and calls C# back when it is set. A component without tasks has no scheduler; there C# keeps the open calls in a list, and the newest one goes on until it ends or waits for the game.

## What a second attack found

[Mix.cs](../../test/AttackTasks/Mix.cs) plays games at random with a component in Rust, which has a real allocator and a stack in memory: up to nine calls at a time, slices of up to 60, 700, 5,000 or 60,000 steps, answers in any order and from other threads, streams, futures, resources, calls inside of calls, wrong arguments, calls that are given up. Each result is known, and the loader plays the same games.

In the first version of the repair it found:

- the number of a call that waits for C# was free as soon as the answer was there. A component that gave the call up before it saw the answer ended another call;
- a place for arguments that was asked for before the arguments went in. They can make the memory of the component grow, and then everything behind it moves;
- a stream that the game closed before the call with it began was refused.

In the loader it found three that nobody had seen, because the first attack only sent bytes through streams:

- texts that the game wrote into a stream asked the component for memory at once, also when a slice had ended in its allocator. One of 4,800 games showed it; `parts/texts.wat`, whose allocator is slow, shows it in 37 of 40. Such a write waits for its turn now;
- a stream of texts gave the game an object of the loader's own;
- a component that waited for a stream of the game ended as a deadlock. The converter had this one too.

The last version is right in all games: 9,600 as .NET, 3,000 as IL2CPP code, and 3,000 as IL2CPP code without il2cpp's checks of arrays, half of them with async functions. The loader played the same ones and gives the same results. [faults.py](../../test/AttackTasks/faults.py) takes 22 protections out, one at a time, and the tests notice each.

## What it costs

ARM64, `-Os`, stripping level High, zipped, on the smallest core that each case needs; what a small game grows by:

| | Before | Now |
|---|---:|---:|
| `ComponentTasks.cs`, programs for WASI 0.3 | 6.9 KB | 9.9 KB |
| `ConvertedComponent.cs` without async | 29.3 | 36.6 |
| both files | 40.7 | 51.6 |
| the loader without async | 66.1 | 66.7 |

The first version of the repair cost 3 KB more than this. A search in a text that asks for a culture, two generic lists, locks and closures were most of that.

IL2CPP on x64, `-O3`, one machine, the smallest of ten:

| | Before | Now |
|---|---:|---:|
| a call with two numbers that calls C# once | 7.7 µs | 7.8 µs |
| a call that waits for C# twice | 16.8 µs | 18.2 µs |
| steps of that call until it waits first | 750 | 1,000 |

The steps are not new work. `Begin` did it before, outside of any slice and uncounted. The core is as it was: four members of `Store` became public.

## Still to know

- No phone has run it.
- A component in Rust or C whose functions without `async` wait for a late answer has the variables of all of them on one stack. The converter lets the newest call end first when the component has no tasks. With tasks, and in the loader, the order is the game's business, as the standard has it.
- A wrong argument that comes after a right one in the same call: a resource that the game gave away in the right one is gone.

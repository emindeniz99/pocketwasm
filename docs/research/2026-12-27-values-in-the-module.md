# What a component of any type costs the app

2026-12-27, on ceb6111b, and "before" on 59f0dbf2. ARM64, `-Os`, zipped, Unity 6000.0's own il2cpp on Linux, `bench/converter.sh`. The question: a component comes from the server, and so does the converter that makes a module of it. What of the C# beside it has to be in the app? The goal was 20 KB for any component and 5 for one whose types the game knows when it is built.

| Bytes, beside a game with files, texts, slices and stacks | High | Minimal |
|---|---:|---:|
| `ComponentTasks.cs`, known types, before | 7,800 | 7,150 |
| now | **5,290** | **5,435** |
| with `ConvertedComponent.cs`, any type, before | 44,224 | 41,871 |
| now | **20,353** | **20,676** |
| with [`[Guest]`](../guests.md) and no async function: none of the two files | 0 | 0 |

**20 KB is reached: 19.9 with High and 20.2 with Minimal, of 1,024 bytes. 5 is missed by 0.2 and 0.3.** A zipped program is not the sum of its parts: the same two files gave 20,014 and 21,519, and 5,496 and 4,522, on the core of some hours before. So a difference below 1 KB in this table says nothing. Each number holds the few lines with which the measured game calls the files. `[Guest]` has [a price of its own](../guests.md#turn-it-on). A game that has no slices or stacks yet pays some 6 KB more for them. `join.wasm` grew from 28 to 32 KB with gzip, and that comes from the server, once.

## What the module took over

| Before, in C# | Now |
|---|---|
| a table of all types, and a class for each kind that reads and writes it as the canonical ABI says | `game.c` walks along the types. C# writes and reads one list: a kind, eight bytes, what follows |
| three encodings of texts | the module makes UTF-8 of them |
| the checks: is this number a `u8`, does the record have three fields, may this case come | the module, against the type. C# only says what it got |
| two ways to run calls, with tasks and without | the scheduler of the module. For a component without async functions it lets the newest call go first |
| 13 functions between the module and C#, and one closure for each import | `ask`, whose first number says what, and `task` the other way. The module calls a function of the game by its number |

## What stays, and why

- **The objects.** A `ComponentResource`, a `ComponentStream` and an object of the game live in C#. The module has a number for each, and the table from numbers to objects is C#'s.
- **Making values.** `new Case`, `new uint[n]`, a boxed `long`: only C# can make them.
- **Doubt.** The module comes from a server and may lie. C# believes no length, no depth, no number of a call or an object, and it counts what it keeps against `Limits.Bytes`. `test/AttackTasks/lies.py` has a lie for each check, and `faults.py` takes each one out and looks whether somebody notices.
- **What a game calls**: 33 public methods and constructors and 13 properties, with their errors for mistakes of the game.

To get far below 20 KB one of these has to go, and to get known types below 5 the same: what is left there is the table of calls, what C# wants from the module, the slices, and the errors. Streams with the game are some 2 KB of it, and a define for them would make "any component" untrue.

## What a line of C# costs

Beside [the table of the day before](2026-12-26-what-tiny-weighs.md#what-a-line-of-c-costs). Machine code before zipping, which takes some 40% off:

| | bytes |
|---|---:|
| `text.IndexOf(other, StringComparison.Ordinal)`, when nothing else in the app needs it | 2,700 |
| `new ushort[n]`, the same. `Array.CreateInstance(typeof(ushort), n)` costs nothing | 1,300 |
| a function that the module can call: its closure, its line in the constructor | 200 to 300 |
| `throw new InvalidOperationException("...")` in place of `throw Mistake("...")` | 50 |

A game that uses such a thing already does not pay for it, so the base of the measurement decides. The first base had no `Dictionary` and no files, and the same class weighed 62 KB in it.

## What it costs in time

IL2CPP on x64 with `-O3`, µs for a call:

| | nothing in it | asks C# once | waits for C# twice |
|---|---:|---:|---:|
| a component without async functions, before | 1.0 | 2.6 | 9 |
| now | 3.5 | 12 | 29 |
| with async functions, before | 7 | 9 | 18 |
| now | 9 | 19 | 32 |

The module walks as WebAssembly along what C# walked along as machine code. The smallest call takes some 900 steps, and 1,600 more for each function of the game in it. The shop of the tests takes 24 µs for a purchase in .NET, and 3 to 5 with the loader. A plugin that decides something each second does not notice it. A function that runs a thousand times in a frame should have known types: a converted module without the class is called like every other module, in tenths of a µs.

The converter itself is slower too, because it reads a larger tool and gives each component more code: 45 ms in place of 37 for the shop of 77 KB, 155 in place of 147 for a program in Go of 379 KB, IL2CPP on x64, the best of 12 on a machine that took 1.8 times as long as the one of the older tables. The tables in the pages have 5 ms more for that and were not measured again.

**Can a component without async functions go a shorter way?** It has one already. When nothing stands in the middle of a call, C# calls into the module, and that runs the function where it is, without a task and without the scheduler. Counted with callgrind, an empty call takes 35,600 machine instructions, and 23,600 of them are the interpreter on its way through `game.c`, for 950 steps. The five crossings between the module and C# take 5%. Leaving out one of them changed nothing that could be measured. Only C# that lays out the values itself would be faster, and that is what left the app.

## What the attack found

The tests that found fourteen faults in the class before were the judge: games at random against the loader, the official tests, modules that lie. Four things came out that no test had seen:

- C# kept the arguments of a function of the game until the module said that the call is over. A module that lies never does: 39 texts of 8 MB stood in the app with a limit of 64 MB. The class before had the same hole.
- The converter refused `resource.rep` after a result, which the standard allows.
- A call that began inside of another one's function is newer and still may end later than one that began before it. The list of the module forgot the wrong one.

- A game of the attack counted its doors while a thread still had an answer. That was a fault of the test, and IL2CPP showed it in one run out of four.

Eleven of the planted faults were noticed by nobody after the change, because the module had taken the check over or no lie aimed at it. One check was double and is gone. The others have an aimed lie now.

## How to repeat it

`bench/converter.sh`, eight minutes, for the sizes. For what is in them, `llvm-size -A` and `llvm-nm --size-sort` on the program that it leaves with `KEEP=1`. `test/AttackTasks/run.sh` and `faults.py` for the rest.

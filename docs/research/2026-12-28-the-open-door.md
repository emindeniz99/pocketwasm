# The open door: what reflection finds in an app

2026-12-28. A plugin of a later day can use only the functions that a game gave on the day of its release. xLua and others let a script call any method by its name. Can reflection do that in an app that Unity's IL2CPP made, and what does it cost? It can. Two doors were built, and [the small one](../open-door.md) is in the package's samples.

Measured with the linker, il2cpp and UnityEngine of Unity 6000.0.85f1 for Linux ([how](../../bench/README.md)), x64 for tests and times, ARM64 with `-Os` for sizes, zipped. No phone and no whole Unity project has run either.

## Two doors

| | the large one | the small one |
|---|---|---|
| reaches | the game, private members too, and UnityEngine by name | the game's public members |
| also has | new objects, arrays, lists, callbacks, `Task` and coroutines, overloads by type | |
| `OpenDoor.cs` | 901 lines | 288 lines |
| in the app with Minimal | 72 KB, with its `link.xml` 165 | 16 KB, needs none |
| with High | 153 KB, with its `link.xml` 305 | 14 KB, with the game's code kept 44 |
| tests, planted faults | 375, 51 | 153, 37 |

The large one is in the history: commit `54d5535fd` of 2026-12-28, "feat(csharp-wasm-core): say what each part of the open door weighs, ready to join". It went because of its size, and because its `link.xml` has to be right on the day of the release, years before anybody knows what for.

**Of its 72 KB,** 176 before zipping, 62 were `List`, `Queue` and `Task` written once more for the types of the door, 25 the types for values with their generated code, 24 the door itself, 22 metadata, 21 tables of il2cpp.

**`Enum.Parse` brings the calendars of .NET into an app with High.** A first cut of the small door took 95 KB there. With `Enum.GetNames`, `Enum.GetValues` and casts in place of `Enum.Parse` it takes 14.

## What the linker leaves

A small game with a window, a bag and a script engine, with *Strip Engine Code* and the list of modules that Unity's editor gives the linker. Public methods that stay:

| | Minimal | Low | Medium | High |
|---|---:|---:|---:|---:|
| of the game's `Inventory` and `ShopWindow`, of 6 | 6 | 6 | 4 | 4 |
| of `UnityEngine.CoreModule`, of 6,424 | 918 | 918 | 913 | 891 |
| the same with the large door's `link.xml` | 1,191 | 1,191 | 1,191 | 1,169 |

*Minimal* sounds like "all stays", and for the game it is so. Unity's own engine loses six of seven methods all the same. So a door to the game's classes needs no list with Minimal, and one to UnityEngine does at every level: 19 types cost 82 KB, 13 larger ones such as `Camera` and `Animator` 340 more, the whole module 2,100. `Dictionary` with `preserve="all"` alone was 125 KB, for il2cpp writes its methods once more for each kind that the app has.

## Where il2cpp says yes and .NET no

| | |
|---|---|
| `checked((int)n)` | looks only whether `n` is too large: `checked((int)-5000000000)` is -705032704. `Sqlite.Int` of a sample had this fault. The door compares `n == (int)n` |
| a field that is `readonly` | il2cpp writes it. The door refuses |
| a method that gives a `Span` | il2cpp puts it into a box, and it points at a stack that is gone. `Type.IsByRefLike` says false for `Span` there. The door asks for the name |
| a type's name as `Player[][][]..` with 3,000 brackets | il2cpp read it for more than nine minutes and took 1.7 GB. The door lets only names through, up to 300 letters |
| a delegate out of a method with other arguments | il2cpp makes it, and its first call reads a number as an address: a segmentation fault. The small door has no callbacks |

Private members, defaults, structs, `int?`, and generic methods with a type that no code uses with them all worked there as on .NET.

## What a call costs

IL2CPP for x64, `SPEED=1 test/OpenDoor/il2cpp.sh Minimal`, the best of several rounds on a shared cloud machine, one run:

| `Inventory.Add("key", 1)` | |
|---|---:|
| from C# itself | 0.06 µs |
| over a kept `MethodInfo` | 0.2 µs |
| over one that is looked for each time | 1.9 µs |
| over the small door, from C# | 4.5 µs |
| from JavaScript, Lua over a class with `[Guest]` | 1.6, 2.0 µs |
| from JavaScript, Lua over the small door | 61, 39 µs |
| reading a number over it | 10 µs |

The small door looks for each member anew and keeps nothing. From a script most of the time goes into the records that carry the values.

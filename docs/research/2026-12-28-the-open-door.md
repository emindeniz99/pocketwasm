# The open door: what reflection finds in an app

2026-12-28, and the two doors as they are now on 2026-12-29. A plugin of a later day can use only the functions that a game gave on the day of its release. xLua and others let a script call any method by its name. Can reflection do that in an app that Unity's IL2CPP made, and what does it cost? It can. [The page](../open-door.md) says which door to take.

Measured with the linker, il2cpp and UnityEngine of Unity 6000.0.85f1 for Linux ([how](../../bench/README.md)), x64 for tests and times, ARM64 with `-Os` for sizes, zipped. No phone and no whole Unity project has run either.

## Two doors

| | small | large |
|---|---:|---:|
| lines | 328 | 542 more |
| Minimal | 16 KB | 52 KB, with `link.xml` 140 |
| High | 15 KB, with the game's code kept 46 | 53 KB, with `link.xml` 198 |
| tests | 152 | 230, with 147 of the small one's |
| planted faults, all noticed | 37 | 33 |

**How they stay together.** Each is half of the same `partial` classes. `OpenDoor.cs` has four methods without a body, which the compiler leaves out when `OpenDoorMore.cs` is not there. So nothing stands twice. The small half looks first, also in the large door, and the other half gets only what the small one refuses. `test/OpenDoor/run.sh` runs the same tests, the same scripts and the very same compiled plugin on both. What only the small one refuses stands in `Limits` of `Program.cs`: private members, Unity, and two methods with as many arguments. A planted fault lets the large half look first, and one test notices it: a hidden method that fits a text better than the public one.

**A first large door stood alone** and took 72 KB with Minimal, 165 with its `link.xml`, and 153 and 305 with High: commit `54d5535fd` of 2026-12-28, "feat(csharp-wasm-core): say what each part of the open door weighs, ready to join". What made it lighter:

- **`Enum.Parse` and `Convert` bring the calendars of .NET into an app with High,** 80 to 100 KB. `Enum.GetNames` with `Enum.GetValues`, and casts, do the same.
- **`List`, `Queue` and `async` are written once more for each struct in them.** They hold objects now, and the struct for a value is made at the end.
- It gave each object the same number each time, and found long numbers above 2^53, `decimal` and flags. The values are those of the small one now, and such a value is an error.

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
| a delegate out of a method with other arguments | il2cpp makes it, and its first call reads a number as an address: a segmentation fault. The callback of the large door takes exactly the type's own arguments |

Private members, defaults, structs, `int?`, and generic methods with a type that no code uses with them all worked there as on .NET.

## What a call costs

IL2CPP for x64, `SPEED=1 test/OpenDoor/il2cpp.sh Minimal`, the best of several rounds on a shared cloud machine, one run:

| `Inventory.Add("key", 1)` | |
|---|---:|
| from C# itself | 0.06 µs |
| over a kept `MethodInfo` | 0.2 µs |
| over one that is looked for each time | 1.9 µs |
| over the small, the large door, from C# | 4.5, 5.6 µs |
| from JavaScript, Lua over a class with `[Guest]` | 1.6, 2.0 µs |
| from JavaScript, Lua over the small door | 61, 39 µs |
| over the large one | 70, 48 µs |
| reading a number over the small, the large one | 10, 14 µs |

A door looks for each member anew and keeps nothing. From a script most of the time goes into the records that carry the values.

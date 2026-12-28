# The open door: what reflection finds in an app

2026-12-28. A plugin of a later day can use only the functions that a game gave on the day of its release. xLua and others let a script call any method by its name. The question was whether reflection can do that in an app that Unity's IL2CPP made, and what it costs. It can. [The page](../open-door.md) says how to use it.

Measured with the linker, il2cpp and UnityEngine of Unity 6000.0.85f1 for Linux ([how](../../bench/README.md)), x64 for tests and times, ARM64 with `-Os` for sizes. No phone and no whole Unity project has run it.

## What the linker leaves

`test/OpenDoor/strip.sh` gives a small game with a window, a bag and a script engine to UnityLinker, with *Strip Engine Code* and the list of modules that Unity's editor gives it.

| | Minimal | Low | Medium | High |
|---|---:|---:|---:|---:|
| public methods of `Inventory` and `ShopWindow`, of 6 | 6 | 6 | 4 | 4 |
| of `UnityEngine.CoreModule`, of 6,424 | 918 | 918 | 913 | 891 |
| the same with the `link.xml` | 1,191 | 1,191 | 1,191 | 1,169 |
| of Unity UI, of 1,084 | 1,084 | 1,084 | 1,013 | 1,013 |

**The surprise is the second row.** *Minimal* sounds like "all stays", and for the game it is so. Unity's own engine loses six of seven methods all the same. A window opened by its own method works without a `link.xml`, and `Time.timeScale = 0` does not.

**What a `link.xml` weighs** is not what its length says. The first list had 30 types and all of `Dictionary`, and cost 558 KB zipped with Minimal beside the 72 KB of the file. `Dictionary` with `preserve="all"` alone was 125 KB: il2cpp writes its methods once more for each kind that the app has. `Camera`, `Animator`, `AudioSource`, `Material` and nine more were another 340. Without them the list costs 92 KB with Minimal, and no line of it stands out: from 5 KB for `Canvas` to 18 for `Object`.

## What works in IL2CPP without code made before

| | |
|---|---|
| private members, constants, `ref` and `out`, defaults, structs in and out, `int?`, arrays and lists of a struct, events, a `Task` with a struct | as on .NET |
| a generic method with a type that no code uses with it | runs in 6000.0. The door says no to generic methods anyway, for a text does not say which type |
| a field that is `readonly` | **il2cpp writes it,** .NET refuses. The door refuses |
| a method that gives a `Span` | **il2cpp puts it into a box,** and it points at a stack that is gone. `Type.IsByRefLike` says false for `Span` there. The door asks for the name |
| a delegate out of a method with other arguments | **il2cpp makes it,** and its first call reads a number as an address. A planted fault of this kind ended the program with a segmentation fault. The door takes exactly the type's own arguments |
| a type's name as `Player[][][]..` with 3,000 brackets | **il2cpp read it for more than nine minutes** and took 1.7 GB. The door lets only letters, digits, `.`, `_` and `+` through, and at most 300 of them |
| `checked((int)n)` | **il2cpp looks only whether `n` is too large.** `checked((int)-5000000000)` is -705032704, and `checked((uint)-1)` is 4294967295. `Sqlite.Int` of a sample had this fault, and has it no more |

## Attacks on the door

- **Out of it:** 37 names, among them `System.IO.File` in three spellings, `Type`, `Activator`, `Marshal` and types with NUL, blanks and brackets. Then over objects that the game holds: a `Type`, a `DirectoryInfo`, `MemberwiseClone`, `Finalize`.
- **Over the door itself.** The first version stood in the assembly of the game, which is open: `make("WasmCore.Samples.OpenDoor", ["mscorlib"])` would have made a door to everything. It is closed now, with `Thing` and the callbacks.
- **Around `Closed`:** `Token` was closed, and `<Token>k__BackingField` was not. It is now.
- **With wrong values:** 10 million letters as a name, a million names of an enum, NaN, 1e300 and infinity, a list without end, an object in itself, an event 3,000 times that nobody asks for, scripts and the game calling each other without end, 40,000 wrong names in a row. Each ends in an error or a limit, and nothing stays in memory.
- **A plugin in Rust that lets go of nothing** in 50,000 frames holds one object.

375 tests. `test/Faults/door.py` plants 51 faults, five of them for il2cpp alone, and all are noticed. Five were not at first: the tests did not ask for the best of several overloads when the worst stands first, for `false` in Lua, or for an `await` of an object.

## What it costs to call

`SPEED=1 test/OpenDoor/il2cpp.sh Minimal`, the best of several rounds on a shared cloud machine, one run. The page has the table. The call over the door takes 3.3 µs from C#, against 2.1 for a `GetMethod` with its `Invoke`, and 0.3 for an `Invoke` alone. From an interpreted script it takes 50 to 85 µs, for each value crosses as a record.

IL2CPP's count of memory in use did not move with single calls, so the garbage was counted on .NET: 372 bytes for a call with two arguments, 123 for reading a field.

## A smaller one, to compare

`test/OpenDoor/strip/Small.cs` finds a class or an object of the scene, and reads, sets and calls public members of the game's own classes: 175 lines. It was compiled and weighed, and nobody has run or attacked it. ARM64, zipped:

| | Minimal | High |
|---|---:|---:|
| `Small.cs`, needs no `link.xml` with Minimal and Low | 15 KB | 95 KB |
| with the game's own code kept | 15 KB | 126 KB |
| `OpenDoor.cs`, 901 lines, alone and with its `link.xml` | 72 and 165 KB | 153 and 305 KB |

With High 100 of the 241 KB that the small one adds before zipping are mscorlib's code for dates and numbers. A game that reads a date or a number out of a text has part of it already.

Where the 72 KB of `OpenDoor.cs` go with Minimal, of 176 KB before zipping:

| | KB |
|---|---:|
| `List`, `Queue`, `Task` and others, written once more for the types of the door, mostly for the struct `Value` | 62 |
| `Thing`, `Argument` and `Value`, with what the generator writes for them | 25 |
| `OpenDoor` and the callbacks | 24 |
| metadata: names and types | 22 |
| tables of il2cpp | 21 |

## Left out

- **Generic types and methods by a text.** A plugin can use a list that the game has, and cannot make a new `List<Item>`. `makeArray` makes an array.
- **Functions with a result as callbacks.** The game would wait for the guest within its own call.
- **A door from the engine's core.** It would be a tick, and then each game has it by accident.

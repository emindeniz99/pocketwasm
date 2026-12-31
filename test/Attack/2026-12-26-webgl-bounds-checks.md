# The WebGL bounds-check attribute, attacked

2026-12-26, on the core at 1a782ca2e. In a WebGL build Unity leaves out il2cpp's checks for null and for the bounds of an array, so the wall around a module's memory is gone unless each assembly asks the checks back. `src/PocketWasm/Checks.cs` adds `[assembly: Il2CppSetOption(ArrayBoundsChecks, true)]` to every assembly of the core; `tools/checks.py` makes sure every shipped file has those lines; `bench/unchecked.py` reads the C++ that il2cpp writes for a `CHECKS=off` build and fails if one of our functions reaches into an array through il2cpp's unchecked path (`AtUnchecked`) without a guard of its own. The question for this round: the new work since the last one — `Stacks`, components with async, `lower`, the event host — and the code of .NET that our classes call, which has no such attribute.

**No hole was found. The attribute holds for the new features, and every place where our code hands a module's number to .NET's own array code checks the number first.**

## What `unchecked.py` sees, and what it does not

It reads only the files whose names begin with `PocketWasm` (so `PocketWasm.Components` too), `app` or `Assembly-CSharp` — every assembly of the core and the program. It does **not** read the C++ of `mscorlib` and `System.*`, and it should not: in a `CHECKS=off` build those libraries are compiled with **every** array access unchecked, so a scan of them would name thousands of accesses, each one safe because the library guards it with an explicit `if` in its own C# (a throw that stays whether or not il2cpp adds its check). So the wall has two parts:

1. **Our code** keeps il2cpp's checks through the attribute, and `unchecked.py` proves that the few places which bypass them (`AtUnchecked`, our fast paths) have an explicit guard. 690 to 1,100 of our functions per build, 0 without a guard, for `stacks`, `tasks` and `lower`.
2. **.NET's code** keeps its own explicit guards. So a module's number is safe in `Array.Copy`, `Buffer.BlockCopy`, `Array.CopyTo`, `Span.Slice` and `string.Substring` even without il2cpp's checks: each throws on a bad offset or count. The rule this leans on: **our code must check a module's number before it reaches such a call**, so that a bad number is a `WasmTrap` and not a .NET exception, and so that the second wall is never the only one.

## Which of our calls hand a module's number to .NET

Every `Array.Copy`, `Buffer.BlockCopy` and `CopyTo` in `src` was read. Each falls into one of two kinds, and none hands a raw module number to .NET without a check:

- **Guarded first.** The bulk operations of a module — `memory.copy`/`init`, `table.copy`/`init`, `array.copy`/`new_data`/`init_data`, element and data init — call `store.Within(...)` or `Fail.Trap(...)` on the module's `from`, `to` and `size` against the real length, and only then copy. Interpreter.cs, Instance.cs, Heap.cs (`InSegment` before `FromSegment`), Memory.cs. A bad number traps before the copy; the copy's own check is a second wall.
- **Sizes from our own buffers.** The component ABI (`Values.cs`, `Streams.cs`, `ComponentFile.cs`) copies with a length taken from the array it already holds (`Buffer.ByteLength(list)`, `bytes.Length`, `Done`), and reads or writes a module's memory only through `Memory.Read`/`Write`, which check. A module's own `count` is charged fuel and turned into an array before the read, so a huge one ends in a limit, not a reach past the end.

`Stacks`/`Pause.cs` use no `AtUnchecked` and no raw-number `Buffer.BlockCopy`; their register and frame copies take sizes from the saved continuation, not from the module.

## Attacked on a WebGL-like build

`CHECKS=off test/il2cpp.sh stacks tasks lower`: the features built the way WebGL builds them, with `unchecked.py` over the C++ and the full tests on the binary.

| Built CHECKS=off | unchecked.py | tests |
|---|---|---|
| `stacks` | 690 functions, 0 unguarded | 43,955 Stacks tests 0 wrong; official 241 right; 21,800 damaged modules 0 wrong |
| `tasks` (components, async) | 1,049 / 1,089 / 1,100 functions, 0 unguarded | the C# side 49/49; the official tests 1,575 passed 0 failed, whole and in slices; 76 converted programs; 3,000 damaged async components 0 wrong |
| `lower` | 547 / 514 / 479 functions, 0 unguarded | 60,484 passed; the collector from the game's side 22,021 right 0 wrong |

Every run matched a checked build. An out-of-bounds that only read within our own buffers would not show in these numbers, so the static audit above is what rules that out; the runs rule out a reach past an array that crashes or changes a result, over about 130,000 executions.

## A thought for the tools

`unchecked.py` is right to scan only our assemblies. The part it cannot see — a module's number reaching .NET's array code — is covered only by the rule "check before you hand it over." That rule lives in people's heads today. A small list in `unchecked.py` of the .NET calls we make with a length (`Array.Copy`, `Buffer.BlockCopy`, `CopyTo`), and a check that each call site in our C++ is a few lines below a `Within` or a `Trap`, would catch the day someone adds a copy without the guard. Not a fault, a thin rail for later.

## Not covered

The event host and Guests are not yet in `test/il2cpp.sh`, so they were read, not run; and WebGL itself (a browser) was not run here — this is the il2cpp C++ that WebGL compiles, on x64.

# Where a translated module's references lie

Two findings of [the second review](2026-12-28-second-review.md) were live references in a place where the collector for translated modules does not look: arguments of a tail call (18) and variables of C# (19). This page goes through every other place of that kind. It is about `LoweredHeap.cs`, and about `Heap.cs` where the core's own collector has the same question.

## The places

| Where a reference lies | A root? | Why |
|---|---|---|
| Registers of calls: running, paused, and moved beside the stack | yes | `RegistersOf`. The number has to be the place of a cell, so a wrong one does no harm |
| Registers and first argument of a stack | yes | the same. A stack that an object owns counts only when the object is reached, else the two would keep each other for ever |
| Globals, tables and segments of the module | yes | the core looks at every global of the module, and the tool keeps tables and segments in globals. The module still writes them into a list, which older apps read |
| **Arguments of a tail call in a circle** | **now** | they are in globals that the tool makes. The core looks at them now, and the tool hands them on as arguments, so a new file is right on an older app |
| What an exception carries | yes, now twice | nothing can stop a call between `throw` and `catch`: there is no loop and no new call. Only the game's `guest.again` runs there, and what it threw comes back through a global that the core looks at |
| An exported global that the game changes | yes | it holds what the game sees, not a reference. An object of the module is in the list of those that went out, and one of C# is found in the global by the core |
| **A result that is there and not taken** | **now** | `Pending.Done` left it in C#. When another call or stack ran before the one that waited, the module got another object or a trap. Both collectors had this fault |
| Arguments of a C# function that waits | yes | they are still in the registers of the caller. An object of the module is also in the list of those that went out |
| Results of `lower.wait` | no need | the numbers 0, 1 and 2 |
| Arguments of a call from `Begin` that did not run yet | **no** | the store does not know such a call. To keep it would keep for ever what a game began and dropped. `Begin` says so |
| Variables of the game | no | the core cannot see them: `lower.hold` for objects of the module, `Store.Hold` for those of C# with the core's own collector |
| Variables of C# that `tools/to-csharp` made | none are there | it leaves each function of such a module to the interpreter |

## How it was looked at

`test/Lower/Program.cs` has a test for each row that says "now", for the global of the game, for calls beside the stack and for stacks. `test/Lower/faults.txt` takes each of these roots away, and a test notices it. The rows about exceptions and `lower.wait` come from reading `tools/lower/src/body.rs` and `Lowered.cs`.

The tail calls have two repairs that hide each other. So the test shows the core only the globals that stand in the module's list, which is all that a core of before this day saw. That works on .NET only; the file is the same one everywhere. The review's program ran with the new tool on the core of before too: of 434 calls all were wrong with the old tool, and none with the new one.

## Faults that seemed to be noticed

`test/Lower/faults.py` builds the tool with a planted fault again and again in one folder. Cargo took a `build.rs` with a planted fault for the one of the next copies, because theirs was older. So each fault that came later in that folder was "noticed", whatever it was. The tests did not see eight of 142: what a cut-off tail call leaves for the next call, three ways to fill a table that hid each other in one test module, a copy between two kinds of tables that does not fit, stacks that begin in a table that the module changes, and two about exceptions in globals. Each has a test now, and `faults.py` gives each copy a new `build.rs`.

## What it costs

Measured on 2026-12-28 with `tools/sizes.py try FULL TINY`, against the core `0c551427e` without it:

| | Minimal | High |
|---|---:|---:|
| Tiny | +1,733 | +1,329 |
| Full | +3,711 | +2,834 |

These are bytes of a download, machine code and metadata, each zipped, for ARM64 with `-Os`. Zip makes each line uncertain by about 3 KB.

A tail call in a circle takes 26 steps and not 24. Its time did not change beyond the noise on .NET, 49 to 55 ns. Nothing in the main loop changed.

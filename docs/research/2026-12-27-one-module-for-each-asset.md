# One module for all copies of an asset

**The copies of a prefab share one `Module` now, so the asset is read once and the second copy starts from the code of the first.** Ten copies of a large module take 0.59 of the time, and an event that starts again from its asset 0.16. It costs 0.14 KB in the app, zipped.

The `Module` [keeps its code since today](2026-12-27-where-an-event-goes.md), but the component for Unity made a new one for each copy.

## What was built

`WasmFile.Module`: made at the first use, and the same one from then on. The component takes it, and so do the sample *Event* and the demo game of `samples/scripts`. There is no static list, and nothing is compared but the array of bytes that the asset has.

| Case | What happens |
|---|---|
| Another asset with the same bytes | a module of its own, so a trap names the right asset |
| An import in the editor, which gives other bytes to the same object | new copies get a new module, and those that run keep theirs |
| Play without a domain reload | the module stays, which is right: it has no state of a game |
| The asset is unloaded | the module goes with it, once no copy runs |
| A file that is no module | the error comes each time, and nothing is kept |
| A copy that was stopped, restored or linked | nothing of it reaches the others: each has its own store, and an instance that changed keeps no shared code |
| Checked and unchecked | the importer's mark belongs to the asset, so it is the same for all copies |
| A component with a `Make` in a game with *The browser's engine* | a module of its own, for `Browser.Use` holds for all instances of a module |

**A weak reference would not do.** An event that closes and opens again has no copy in between, and that start is the one to shorten. So the memory stays as long as the asset: 106 to 236 KB of code for a sample event.

**Modules from a server or a file are not shared.** That needs a static list of what is there, by name and version, and the project allows no static field that changes. It would also save less: a kept file is not checked again, and the kit for a live game has one component for each plugin. A game that starts such a module again keeps the `Module` itself ([how](../live-game.md)).

## Numbers

With the component of the package as IL2CPP builds it, and `unity/Check/UnityStub.cs` in place of Unity ([copies.sh](2026-12-27-one-module-for-each-asset/copies.sh)). "Small" is the sample *Orbit* with 711 bytes, and "large" the event `offer` with 95 KB, whose code at the top runs. "Again" is three days of that event from its asset. Milliseconds on x64 with `-O3`, the fastest of 200:

| | ten small | ten large | event, again |
|---|---:|---:|---:|
| before | 1.51 | 5.23 | 2.19 |
| now | 1.18 | 3.07 | 0.35 |

ARM64 instructions of the whole program with `-Os`, in thousands:

| | ten small | ten large | event, again |
|---|---:|---:|---:|
| before | 12,112 | 42,000 | 28,646 |
| now | 6,793 | 24,567 | 4,617 |

- The sample *Event* also checked its asset at each start, though the importer had done it. That is 1 ms of the 2.19, and it is gone too.
- The collector's share changes from run to run, and most with small modules.
- The app for ARM64 grows by 100 bytes of machine code and 80 of metadata.

A phone has not measured this.

## How it was checked

`unity/Check/Program.cs` has the cases of the table, but for the unloaded asset and play without a domain reload: those are read from the code, because nothing here has a Unity editor. [faults.py](2026-12-27-one-module-for-each-asset/faults.py) plants six wrong ways to share, and the tests notice each: a new module for each copy, an import that changes nothing, one module for all assets, one for equal bytes, a wrong file that stays, and a `Make` that takes the browser's engine for all.

On the core of the same night: `unity/check.sh`, `unity/Trial/check.sh` (23 parts), `test/check.sh core pages`, the host for events (504 tests, twice), the simulated world, and the attacks on events, orders and scripts. In `core` only `fuzz` ends with 1, because this machine has no C compiler for 32 bits; its other five targets are right.

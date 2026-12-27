# What the tests of Tiny take, and what they notice

Tiny is the core that a game gets at first: the parts that `unity/Editor/WasmSettings.cs` leaves ticked. It stays in apps for years, so we ask two things of its tests. Do they take each branch? Does one of them fail when a branch goes the wrong way?

| | 27 December 2026 |
|---|---|
| Lines with code that a test takes | 4,382 of 4,393 (99.75 %) |
| Branches that a test takes | 3,374 of 3,379 (99.85 %) |
| Lines and branches that no test takes and that have no reason | 0 |
| Faults in branches that a test notices | 2,604 of 2,683 (97 %) |

We found no fault in the core. We found code that nobody could reach, and took it out.

## The tests take each branch

`test/coverage.sh` measures it in 90 seconds with 4 cores, and `test/check.sh` runs it. It builds Tiny with all optimizations, writes a mark behind each jump of the finished DLL, and runs the tests on that: the official ones, random and damaged modules, attacks, programs of WASI, the loader, and the Unity package as in the editor and as in a player. Processes that a test kills count too.

What counts as a branch:

- Each part of a condition with `&&` and `||` counts by itself, both ways.
- A comparison that is stored or returned has to be true once and false once.
- Each case of a `switch` counts.
- `LoopTwice.cs`, the main loop of phones, counts beside the one of `Interpreter.cs`. In its copies of the switch only the first one counts.

We measure Tiny with the files of programs, `WASM_NO_FILES` taken away, for Tiny gets them soon.

| | At the start | Now |
|---|---|---|
| Lines | 3,882 of 3,963 | 4,382 of 4,393 |
| Branches | 2,997 of 3,160 | 3,374 of 3,379 |
| Places that no test took | 248 | 16 |

The numbers of now include `LoopTwice.cs`, 477 lines and 346 branches. Those of the start do not.

| File | Lines | Branches |
|---|---|---|
| Interpreter.cs | 593 of 597 | 411 of 412 |
| LoopTwice.cs | 473 of 477 | 345 of 346 |
| ServicesFiles.cs | 206 of 207 | 195 of 197 |
| Stacks.cs | 183 of 183 | 107 of 108 |
| Checks.cs, Tooltip.cs | 0 of 2 | none |
| The 24 others | all 2,927 | all 2,316 |

### The 16 that are left

`test/Coverage/why.txt` has a reason for each, and `test/coverage.sh` fails when one is missing or not needed any more.

- Ten stand in the two main loops. Six are behind a cast, which Tiny does not have. Four are the end of a function that no cell runs into: the comparison there lets the loop read cells without a check of its own.
- Three are for an error that Unity's libraries throw when a disk is gone. .NET on a PC does not.
- One keeps a second error out of the way of a first one, in builds with traces.
- Two are attributes that only Unity reads.

### Code that went

For 248 places we wrote a test or took the code away. What went was mostly for parts that Tiny lacks: exceptions, tail calls, several memories, vectors, saved states. The compiler of C# now sees that as a constant (`With` in `Operations.cs`). The core went from 71,680 to 71,168 bytes, Tiny from 101,376 to 100,352.

## The tests notice a wrong branch

A branch can be taken while nobody looks at what follows. `test/Faults/branches.py` turns one branch of the finished DLL the wrong way, and runs the tests that come to it until one fails. It takes 45 minutes for all of them.

The first run went over all but the main loop. The largest gap was the compiler, which joins instructions to make them faster: 133 of the first 400 faults only switched such a thing off, and every module still gave the right answer. `test/Branches/cells.txt` now has the number and a sum of the cells that the compiler makes of QuickJS, Lua and three small modules. A change of the compiler shows there. `test/Branches/run.sh write` writes the new numbers.

The second gap was in what the core says and counts: texts of errors, steps, limits of files. `test/Branches` got 230 more checks for those. Among the things that no test had looked at:

- random bytes for programs were never asked to be random
- a block with a type whose number is above 63
- registers that grow while a stack waits for C#
- steps that a call in slices leaves for the next call
- the limit of a program over its three files on the disk

All of them were right.

### The 79 that nobody notices

We read each one.

| Kind | Faults | Example |
|---|---|---|
| Only time or memory changes | 39 | an array is made anew although the old one is large enough |
| Another line says the same | 26 | `Grow` refuses a size below 0 that the constructor refused before |
| It takes another process, or a disk or file system that behaves strangely | 11 | a file moves between two places while somebody looks for it |
| Only a count for a limit changes, by little | 3 | the bytes for the lists of an instance |

Where the other line made one of ours needless in all builds, we took ours out: fifteen in the compiler, the validator, the memory and the store.

## What this does not say

- The cells of the main loop are not in the second number. That a test runs each one is in the first.
- The numbers are those of .NET. il2cpp makes other code of the same C#; `test/il2cpp.sh` runs the tests on that, without counting.
- A branch that is taken with one value can be wrong with another. Random modules against V8 look for those (`test/Random`).
- A test that takes a branch in a build with all parts does not count here, for Tiny is another build.

## Measure again

```bash
test/coverage.sh                      # the first number
test/Faults/branches.py 300           # the second one, for 300 faults
test/Faults/branches.py -all          # for all
```

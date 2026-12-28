# What the tests of Tiny take, and what they notice

Tiny is the core that a game gets at first: the parts that `unity/Editor/WasmSettings.cs` leaves ticked. It stays in apps for years, so we ask two things of its tests. Do they take each branch? Does one of them fail when a branch goes the wrong way?

| | 28 December 2026 |
|---|---|
| Lines with code that a test takes | 5,433 of 5,448 (99.72 %) |
| Branches that a test takes | 4,272 of 4,295 (99.46 %) |
| Lines and branches that no test takes and that have no reason | 0 |
| Faults in branches that a test notices | 3,354 of 3,497 (96 %) |

We found no fault in the core. We found code that nobody could reach, and took it out.

## The tests take each branch

`test/coverage.sh` measures it in two minutes with 4 cores, and `test/check.sh` runs it. It builds Tiny with all optimizations, writes a mark behind each jump of the finished DLL, and runs the tests on that: the official ones, random and damaged modules, attacks, programs of WASI, the loader, modules that `tools/lower` translated, and the Unity package as in the editor and as in a player. Processes that a test kills count too.

What counts as a branch:

- Each part of a condition with `&&` and `||` counts by itself, both ways.
- A comparison that is stored or returned has to be true once and false once.
- Each case of a `switch` counts.
- `LoopTwice.cs`, the main loop of phones, counts beside the one of `Interpreter.cs`. In its copies of the switch only the first one counts.

| | At the start | 27 December | Now |
|---|---|---|---|
| Lines | 3,882 of 3,963 | 4,382 of 4,393 | 5,433 of 5,448 |
| Branches | 2,997 of 3,160 | 3,374 of 3,379 | 4,272 of 4,295 |
| Places that no test took | 248 | 16 | 39 |

Tiny grew in between: it can now run translated modules and ask the servers of the game, it tries a new version of a module before it keeps it, and a trap says which functions were running. All that came with tests of its own; for what they left we wrote more. The numbers since 27 December include `LoopTwice.cs`, those of the start do not.

| File | Lines | Branches |
|---|---|---|
| Compiler.cs | 549 of 549 | 485 of 486 |
| Interpreter.cs | 617 of 621 | 431 of 432 |
| LoopTwice.cs | 488 of 492 | 361 of 362 |
| Pause.cs | 204 of 205 | 151 of 152 |
| ServicesFiles.cs | 206 of 207 | 195 of 197 |
| Store.cs | 244 of 245 | 164 of 166 |
| Trace.cs | 119 of 121 | 86 of 92 |
| WasmBehaviour.cs | 381 of 381 | 301 of 308 |
| WasmTrap.cs | 28 of 28 | 16 of 18 |
| Checks.cs, Tooltip.cs | 0 of 2 | none |
| The 26 others | all 2,597 | all 2,082 |

### The 39 that are left

`test/Coverage/why.txt` has a reason for each, and `test/coverage.sh` fails when one is missing or not needed any more.

- Ten stand in the two main loops. Six are behind a cast, which Tiny does not have. Four are the end of a function that no cell runs into: the comparison there lets the loop read cells without a check of its own.
- Eleven belong to the text of a trap. Seven ask whether it has a function at all, which it always has. Four are for functions without a number or a place, which only other builds make. They stay because the same text is made in those builds.
- Five belong to the two filters that write down the calls of a trap. They always say no, so what C# wants behind them never runs.
- Four are for errors of .NET that are none of files. Nobody should hide those.
- Three are for an error that Unity's libraries throw when a disk is gone. .NET on a PC does not.
- Three are in how the component keeps a module: two for a wrong signature, which another build checks, and one for a module without a name, which nobody asks for.
- One asks whether the code of a function may go to the next instance. In Tiny it always may.
- Two are attributes that only Unity reads.

### Code that went

For 248 places we wrote a test or took the code away. What went was mostly for parts that Tiny lacks: exceptions, tail calls, several memories, vectors, saved states. The compiler of C# now sees that as a constant (`With` in `Operations.cs`). On 27 December the core went from 71,680 to 71,168 bytes, Tiny from 101,376 to 100,352.

**Five of these lines were a mistake.** We had looked at Tiny and at the build with all parts. Four of the lines decide something in another build. The fifth did in every build: without it a function whose first instruction reads variable 4,088 or a later one ended with an error. All five are back. We then judged every line that went for each build: [which lines went, and what they decided](../docs/research/2026-12-28-lines-that-went.md).

"Nobody can get there" holds for the build that was measured. All of `test/check.sh` has to run after such a change.

## The tests notice a wrong branch

A branch can be taken while nobody looks at what follows. `test/Faults/branches.py` turns one branch of the finished DLL the wrong way, and runs the tests that come to it until one fails. It takes an hour for all of them.

The first run went over all but the main loop. The largest gap was the compiler, which joins instructions to make them faster: 133 of the first 400 faults only switched such a thing off, and every module still gave the right answer. `test/Branches/cells.txt` now has the number and a sum of the cells that the compiler makes of QuickJS, Lua and three small modules. A change of the compiler shows there. `test/Branches/run.sh write` writes the new numbers.

The second gap was in what the core says and counts: texts of errors, steps, limits of files. `test/Branches` got 230 more checks for those. Among the things that no test had looked at:

- random bytes for programs were never asked to be random
- a block with a type whose number is above 63
- registers that grow while a stack waits for C#
- steps that a call in slices leaves for the next call
- the limit of a program over its three files on the disk

All of them were right. A second look on 28 December, after new parts had joined, found 24 more, among them:

- a request to a server that the program let go of before its answer came
- a version of a module that is still in its first frame, which nobody may keep yet
- two translated modules in one store, whose objects have the same addresses

Those were right too. One fault that nobody noticed led to a line that did nothing: two merges had each brought the lines that make `Stacks` in the Unity component, so each start made them twice.

### The 143 that nobody notices

We read each one.

| Kind | Faults | Example |
|---|---|---|
| Only time or memory changes | 64 | an array is made anew although the old one is large enough |
| Another line says the same | 53 | `Grow` refuses a size below 0 that the constructor refused before |
| It takes another process, or a disk or file system that behaves strangely | 12 | a file moves between two places while somebody looks for it |
| Only a count for a limit changes, by little | 10 | the bytes for the lists of an instance |
| Only a hint in the Console of the editor is missing | 2 | "did it want a file?" |
| It takes a rare coincidence, which no test makes | 2 | a stack ends whose number another one got since |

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

# A new project with scripts

2026-12-28. [The last run on two devices](2026-12-28-the-last-run-on-two-devices.md#what-has-to-be-repaired) found that [the first page about scripts](../../unity/first-script.md) does not work in a new project, which gets *Tiny* since that day.

**Now it does, for JavaScript, Lua and Python, with the one tick that the page names.** The engines need no part of the core any more. An app with scripts pays 4.0 KB for it; to bring the missing parts with the tick would have cost 17.7.

## What was wrong

A program that is a new project, `test/Pages/project.py`, played the pages with the package of the morning:

| What | With *Tiny* |
|---|---|
| `Engines/lua.wasm`, when the package comes in | a red line: *Exceptions* is missing |
| the C# of the first page | does not compile: `Remember` was there with *Saved states* only |
| `quickjs.wasm` and Python | *WASI* is missing |
| `lua.wasm` | *Exceptions* is missing |
| the sample JavaScript | *WASI* is missing |

The second line is new: the app on the devices had its own C#, without `Remember`. An endless script would have ended all scripts there.

The page of the package about saved starts and saved states did not say that they have ticks which a new project lacks. It does now. So did [the page about compiled plugins](../compiled-plugins.md#in-the-plugin): those in Go, Kotlin and most in C++ want WASI, and those in Kotlin objects and exceptions. Two tools take that out of the file, and a plugin in Kotlin with a class of the game runs that way with *Tiny*, 434 checks. The other first pages and samples were right.

**Why no test saw it:** each test had a list of defines of its own. The test of the sample JavaScript even said "not without WASI", and so left out the case that everybody has.

## Two ways

What the download of a game gets, ARM64, IL2CPP, stripping level Minimal, zipped, `tools/sizes.py try`:

| *Tiny* with *One class for all guests* | KB |
|---|---:|
| before, when scripts did not run | 226.3 |
| the tick brings *WASI* and *Exceptions*, and `Remember` stays out | 234.3 |
| the tick brings *Saved states* too | 244.0 |
| **the engines need nothing, and `Remember` keeps a copy in memory** | **230.3** |

With *Full* and that tick it is 0.6 KB less than before.

- **The time** comes from `ScriptHost`, as `time` of the module `guest`. QuickJS asked WASI for nothing else. Its file is 26 bytes smaller. Python's file answers the rest of WASI itself, as it did for files already.
- **Lua** goes through `tools/lower` when it is built. Its file has 276 KB and not 260, zipped 107.5 and not 103.5.
- **`Remember`** copies memory, globals and tables. The bytes of `Save` are for another start of the game, and nobody needs that here.

The first way also leaves the red line: a project that never ticks anything has `lua.wasm` in the package all the same.

## Speed

IL2CPP on x64 with `-O3`, both files in turns with one program, the best of 5 runs, for the fast ones of 30, because the machine changed its speed by a third while it ran. New against old, geometric means:

| Lua | nine games | nine kinds of calls |
|---|---:|---:|
| interpreted | 0.98 | 1.03 |
| with *Fast Lua* | 1.02 | 1.07 |

The C# of *Fast Lua* is 170.9 KB in the download and was 177.2. QuickJS runs the same code as before.

## The test

`python3 test/Pages/pages.py unity` makes new projects on the stand-in for Unity. The real page of settings gives the defines: what a new project has, or *Full*, and then the ticks that the text of the page names, and no others. Then the C# and the modules of the page play, as in the editor and as in a build. The five samples are played the same way, and each file of the package is imported once with nothing ticked. A script that never ends is stopped twice, and the next one has to run.

`test/Pages/faults.py` plants eight faults, and the test sees each: an engine that asks WASI for the time, no `Remember` without *Saved states*, a stop that is for good, three pages that forget their tick, a new project without *Files for programs*, and a sample whose module has exceptions.

## What is still there

A list of a million items from the game filled the 128 MB of a store, and the Lua of before had no memory for the next script either. With the new file the limit stops that script, and the engine goes back, so the attack does not see the fault any more. Only the place of the limit moved, by some KB: a script with another list can still find Lua full of what it has not collected yet. `Remember()` helps when the script is stopped, and not when Lua says *not enough memory* by itself.

## Not tried

A real editor, and a phone. Both are for the next run on devices: a new project, the package, the page word by word.

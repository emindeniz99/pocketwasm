# What a script's call of the game costs, in bytes and in time

Two questions. `ScriptHost` added 12.4 KB more than the file `QuickJs.cs` that it replaced, at Unity's stripping level Minimal: what is in them? And what does a call from JavaScript into C# and back cost, and does one change make it a third cheaper?

**In short**

1. **One change makes it four times as cheap: the engine as C#, with calls in the profile.** `tools/to-csharp` could do that before, but its profiles came from scripts that only compute. The functions that carry a call were not in them. A profile now lies beside each ready engine, and nobody has to play first.
2. A shorter way through the bridge for JavaScript saves 12 % of the steps of a call with numbers and 9 % of its time. More is not there: the bridge has a third of the steps, QuickJS the rest, and C# a tenth of the machine instructions.
3. The app pays 61.2 KB of raw code and metadata for scripts, about 30 KB zipped. It was 63.7. No single part is left that a game with *Tiny* pays for in vain and that weighs more than 2.3 KB raw.

## The call

`bench/calls.sh`: IL2CPP code for Linux x64, `-O3`, High, Unity 6000.0.85f1, less an empty loop. The machine has slow and fast minutes 25 % apart, so `scripts/script-calls/three.sh` ran three states by turns, six times, and gives the middle time.

| One call | QuickJS before | today | as C# | Lua before | today | as C# |
|---|---:|---:|---:|---:|---:|---:|
| nothing there, nothing back | 1,159 ns | 1,061 | 302 | 1,379 | 1,411 | 359 |
| two numbers there, one back | 1,742 | 1,591 | 420 | 1,953 | 2,015 | 475 |
| an object and a number there | 1,867 | 1,746 | 457 | 1,955 | 2,052 | 472 |
| "hello world" there and back | 2,943 | 2,919 | 862 | 2,254 | 2,350 | 686 |
| a record with three fields there | 21,373 | 20,669 | 2,277 | 7,715 | 6,775 | 1,693 |
| four such records back | 27,300 | 30,118 | 4,586 | 22,351 | 20,470 | 3,586 |
| read a property | 1,179 | 1,179 | 326 | 1,092 | 993 | 288 |
| set a property | 1,175 | 1,143 | 290 | 1,219 | 1,135 | 326 |
| C# calls a function of the script | 2,204 | 2,359 | 814 | 3,922 | 3,569 | 1,253 |

Steps before and today, for JavaScript: 570 and 524 for nothing, 852 and 741 with two numbers, 640 and 593 to read a property. Lua has the same bridge as before.

**Where they go.** `bench/calls.sh number` counts machine instructions with callgrind. A call with two numbers took 23,568 of them, 21,201 in the main loop of the core: 27 for each step of the engine. All of C# around it, with the generated code, took the other 2,367: no part of it more than 300. Of the steps, about 280 of 788 were in our bridge, by `WASM_PROFILE`, and the rest in QuickJS: it looks up `game`, then `add` in the object and in its class, and calls a C function. As C# the same call takes 6,467 instructions.

**The profile decides.** A function that is not in the profile stays interpreted, and each change between compiled and interpreted code costs.

| QuickJS, a call with two numbers | time | adds, ARM64, `-Os`, zipped |
|---|---:|---:|
| interpreted | 1,640 ns | |
| as C#, profile of nine games alone | 885 | 148 KB |
| as C#, half games and half calls | 371 | 171 KB |

Lua went from 1,647 over 1,356 to 569 ns, with 153 and 176 KB. These are single runs, the best of three processes each. The nine games themselves run as fast with one profile as with the other: 12 and 15 ms for QuickJS, 5 and 5 for Lua. `plugins/guests/profile.sh` makes the profile in ten seconds, and `test/Guests/run.sh` fails when it belongs to another engine: one whose functions moved by a single number keeps 36 % of the steps, and the test wants 97.

**What changed in the bridge** (`quickjs.c`): numbers, `null` and whole answers are written and read in the function that makes the call, and what is rare moved out of it. `wasm-opt -O3` runs over both engines at the end. Together that makes QuickJS 2.6 KB and Lua 3.9 KB smaller, zipped. The nine games take the same time.

**Tried and left:** Lua as one C file, where clang sees through all calls of its interface. A call takes 18 % fewer steps, the engine is 23 KB larger, and the nine games are not faster. As C# the gain would be small, and a game that needs speed takes that way.

A record costs ten calls with numbers in QuickJS. It makes the object, asks for the list of its names, and frees both. That is QuickJS and its allocator; only fewer records help.

## The bytes

`scripts/script-calls/parts.sh`: ARM64, `-Os`, Minimal, the symbols of *Tiny* with WASI, which QuickJS needs. A class with ten members, among them a list, a `Task` and an object. The same game without scripts is taken off; it uses texts, numbers, tables, tasks and events of .NET already.

| Machine code | raw bytes before | today |
|---|---:|---:|
| the start: `Give`, `Beginning`, `First`, `Use`, `AddTo` | 7,692 | 7,368 |
| values, one by one | | 5,728 |
| a call in either direction | 5,436 | 4,484 |
| errors, and a script that was stopped | 4,008 | 4,068 |
| answers that come later | | 3,600 |
| the class with ten members | | 3,316 |
| objects as handles | | 3,252 |
| values of any kind, for `Run` and `Call` | | 2,880 |
| records, enums and names, which this game never uses | | 2,324 |
| tables of il2cpp | | 7,436 |
| **together** | **46,396** | **44,456** |
| **metadata** | **17,284** | **16,720** |

`QuickJs.cs` had numbers and texts, a call and errors. Objects, answers that come later, records, values of any kind and the class are the difference: 15.4 KB raw, and their share of tables and metadata.

The metadata has 5.9 KB for methods, 2.0 for 76 texts of errors, 1.8 for types, 1.7 for parameters, 1.6 for names and 1.1 for fields. All texts together weigh 1.0 KB zipped.

**What went out:**

| | raw code | metadata |
|---|---:|---:|
| one sum over the bytes that the engine starts with, in the place of one for each type and a loop over them | 876 | 64 |
| one function that tells the game of a line or an error, in the place of closures | 476 | 500 |
| a plain loop over a list, not `foreach`, which brings `try` and `finally` | 340 | 0 |

**Tried and left:**

- One function for the two places that enter the engine: 156 bytes of code.
- No `[EditorBrowsable(Never)]` on generated members: 1.3 KB zipped at first sight, and 20 bytes raw as soon as the game has that class of .NET from somebody else, as Unity's own modules use it. It keeps the lists of an editor short, so it stays.
- Constants of `Packed` as plain numbers: some 0.2 KB by the tables of the metadata, and the code would be harder to read.
- To let Unity's linker take unused members out of our assembly: it [cannot at Minimal](2026-12-26-what-tiny-weighs.md).

**How exact is a zipped size?** The zipped program moves by 1 KB up or down when any function changes, because all code behind it moves. The three changes seemed to save 2,022 bytes with one base game and 488 with another, while the raw bytes said the same both times. So judge a change below 1 KB by raw bytes: code zips to 0.64 of itself here, metadata to 0.33.

## Not mine, but seen

`test/AttackAround/run.sh` has three red parts on this machine, `loader`, `unity` and `examples`, and had them on the state before too. Two examples of `docs/use.md` name things that only the text around them has, the test of paused calls in Unity wants an order that the store refuses since `Store.AnyOrder`, and `strace` sees no `fsync` in the loader.

## Run it

`bench/calls.sh` and `bench/calls.sh number`, both also with `COMPILED=99`; `SIZES=1 COMPILED=99 bench/calls.sh`; `scripts/script-calls/three.sh OLD`, where OLD holds the two engines of another state; `scripts/script-calls/parts.sh more` names the largest functions of each part.

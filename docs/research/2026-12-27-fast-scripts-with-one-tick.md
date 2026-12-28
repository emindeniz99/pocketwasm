# Fast scripts with one tick

> **Tried, and not in the package since 2026-12-28.** Two ticks of the package, *Fast JavaScript* and *Fast Lua*, brought the busy functions of QuickJS and Lua as C# into the game.
> **Why it went:** the C# and the file of the engine had to be the same one, so a newer engine from a server ran five times slower and hardly anybody was told. Then 205 and 180 KB of the app were dead. 47,000 made lines came with it, and events do not need it.
> **How to get it back:** revert the commit "refactor(csharp-wasm-core): take the engines as C# out of the package" of 2026-12-28. The last commit that has it is `b812cff18`, "test(csharp-wasm-core): fit the test of a start to the engines as C#", of 2026-12-28. There `plugins/guests/fast.sh` makes the two files again.

QuickJS and Lua run many times as fast when their busy functions are C# that Unity compiles with the game. It took four steps by hand. This page says how it became a tick, what it costs, and what turned up on the way. Measured on 2026-12-27 on a PC with four cores at 2.1 GHz, IL2CPP of Unity 6000.0 for x64 with `-O3`, sizes for ARM64 with Android's `-Os` and the stripping level Minimal, zipped.

## What came out

- **Two ticks, *Fast JavaScript* and *Fast Lua*, off at first.** Scripts run 5 times as fast, and their calls into the game 3 times.
- **The same evening QuickJS became twice as fast by itself.** The tick brings 4.5 times on top of that and weighs 201 KB, not 170: [below](#with-the-faster-quickjs). The rest of the page is about the engine before.
- **The pages said 7 to 10 times, and that was yesterday's interpreter.** It takes 105 ms now for a mean game in JavaScript, and the core of 26 December took 152 on this PC. The C# takes 20 ms with both.
- **On Mono such C# breaks its limit of the stack.** Nobody had tried it. It stays off there, and so in Unity's editor.
- **A script took twice the steps as C#.** A limit found in the editor would not have fitted a phone. It is 0.9 to 1.3 times now.

## How much of the engine

`bench/shares.sh`: the functions in which so much of the steps ran, half of them in nine small games and half in calls between scripts and a class. Each number says how many times as fast. *Games* and *calls* are geometric means of nine each.

| Of the steps | Functions | KB | Games | Calls | Slowest game | Slowest call |
|---|---:|---:|---:|---:|---:|---:|
| **JavaScript**, interpreted | | | 106 ms | 3.4 µs | | |
| 90 % | 45 | 102 | 3.8 | 2.4 | 2.3 | 1.5 |
| 95 % | 68 | 120 | 4.2 | 2.7 | 3.2 | 1.6 |
| 98 % | 103 | 158 | 5.0 | 3.1 | 3.5 | 2.1 |
| 99 % | 124 | 170 | 5.4 | 3.2 | 3.6 | 2.3 |
| 100 % | 296 | 366 | 5.6 | 3.5 | 3.4 | 2.5 |
| **Lua**, interpreted | | | 32 ms | 3.4 µs | | |
| 90 % | 59 | 131 | 3.7 | 2.6 | 2.9 | 1.6 |
| 95 % | 77 | 144 | 4.2 | 2.8 | 3.4 | 1.6 |
| 98 % | 102 | 169 | 4.6 | 3.0 | 3.6 | 1.9 |
| 99 % | 118 | 177 | 4.9 | 3.0 | 3.8 | 2.0 |
| 100 % | 242 | 337 | 4.9 | 3.1 | 3.6 | 2.1 |

**99 % is the default.** The step from 98 to 99 buys the most for each KB, 8 % more speed in the games for 8 to 12 KB. From 99 to 100 the size doubles for 4 % or less. With 90 % a game would save 68 KB of 170 in JavaScript and 46 of 177 in Lua, and take 1.3 to 1.4 times as long. Who takes the tick wants the speed.

What this table cannot say is how scripts do that keep other functions busy than these games. The more functions are C#, the less it matters.

## With the faster QuickJS

[QuickJS in half the time](2026-12-27-quickjs-in-half-the-time.md) gave the package another engine, and `plugins/guests/fast.sh` made its profile and C#. `bench/shares.sh` again, with nothing beside it on the PC:

| Of the steps | Functions | KB | Games | Calls | Slowest game | Slowest call |
|---|---:|---:|---:|---:|---:|---:|
| **JavaScript**, interpreted | | | 57.8 ms | 2.4 µs | | |
| 90 % | 40 | 117 | 3.5 | 2.2 | 3.0 | 1.3 |
| 95 % | 66 | 152 | 3.9 | 2.3 | 3.0 | 1.4 |
| 98 % | 102 | 189 | 4.1 | 2.7 | 2.9 | 2.2 |
| 99 % | 125 | 201 | 4.5 | 2.8 | 3.1 | 2.3 |
| 100 % | 300 | 482 | 4.4 | 2.7 | 2.9 | 2.3 |
| **Lua**, interpreted | | | 32 ms | 3.8 µs | | |
| 90 % | 59 | 127 | 3.7 | 3.0 | 2.9 | 2.1 |
| 95 % | 77 | 143 | 4.2 | 3.3 | 3.5 | 2.3 |
| 98 % | 102 | 166 | 4.6 | 3.4 | 3.7 | 2.5 |
| 99 % | 118 | 176 | 4.9 | 3.4 | 3.8 | 2.5 |
| 100 % | 242 | 336 | 4.9 | 3.5 | 3.6 | 2.6 |

**99 % stays the default.** From 98 to 99 JavaScript gets 10 % more speed for 12 KB, and all of the engine brings nothing for 281 KB more. A mean game takes 13 ms as C# where it took 20 with the engine before. The factor fell because the interpreter has less to do now, and the C# has more KB because the new engine has more code in its busy functions: its compiler puts small functions into those that call them.

## Where the C# comes from

| | Adds to the package, zipped | |
|---|---:|---|
| **The package carries it** | 151 KB | the game gets the very file that the tests ran |
| The editor writes it from the engine and the profile | some 15 KB | the writer reads modules with the code of the core, which is another one with each mix of ticks |
| It is copied into the project | the same as the first | an update of the package leaves the old copy behind |

The first one it is, and nothing is copied: each tick is a symbol, as all others are. The engines are assets of the package in `Engines/`, and a game has one of them only when a scene refers to it. The zip of the package grew from 824 to 1,090 KB. 103 of that are `lua.wasm`, which was not in it before; `quickjs.wasm` moved there from the sample.

With both ticks Unity's compiler takes 5.0 s for the core in place of 2.2. Without them the files are skipped.

## Mono

`scripts/fast-scripts/run.sh mono` starts 22 endless recursions, 12 in JavaScript and 10 in Lua, in the C# without the guard. C# of a module pays for its stack out of 512 KB, and the numbers come from what clang takes. Mono 6.8 takes more:

- With a thread of 1 MB, 15 of 22 ended in a `StackOverflowException`. With 8 MB still 8 did, so a function took more than 16 times what it paid.
- Mono makes an exception of it on Linux. What Unity's editor does on Windows or a Mac was not tried, and no limit of ours would hold there.
- .NET 10 kept the limit with 1 MB, and not with 640 KB, where little is left beside the 512.

`Attach` gives false with `UNITY_EDITOR` or `ENABLE_MONO`. `test/mono.sh` runs the tests of the guests with both ticks; without the guard they fail at once.

## Steps

`scripts/fast-scripts/run.sh steps`. In thousands, the first, the longest and the last of the nine games:

| | JavaScript, interpreted | as C#, before | now | Lua, interpreted | as C#, before | now |
|---|---:|---:|---:|---:|---:|---:|
| entities | 31.8 | 71.4 | 37.1 | 15.7 | 28.6 | 15.3 |
| events | 53.0 | 113.6 | 59.5 | 7.0 | 14.8 | 7.8 |
| parse | 25.9 | 52.2 | 28.1 | 10.7 | 19.4 | 10.4 |

The interpreter does pairs of instructions in one step since this week, and the C# still paid for each. Two are one step now. Two attacks that hide work in small pieces are tried with half the limit.

## What ran

On the core of the next morning, with the faster QuickJS and both engines as C#: the guests under IL2CPP, 8,262 and 8,270 checks, `unity/check.sh`, the guests and the pages in `test/check.sh`. One merge earlier: the trial app on a PC, 23 parts, and the safety part. Two merges earlier: all other parts of `test/check.sh`, of `test/il2cpp.sh` and of `test/mono.sh`. One test counted the module that the copies of an asset share now as a leak, and counts objects since.

## What was not tried

- Unity itself: the ticks ran with its compiler, linker and il2cpp, and the page of settings on a stand-in. Nobody pressed them in an editor.
- A phone. Scripts were 6 to 8 times as fast on a Moto, an iPad and a Mac [with the interpreter of before](2026-12-27-in-real-players.md#modules-as-c), so 4 to 6 times is what to expect there.
- Python has no such tick yet. Its C# weighs 450 KB and makes the games 3.9 times as fast, 56 ms to 14.

## Once more, for a new engine

`plugins/guests/fast.sh` makes the profile and the C# of both engines. `bench/shares.sh` writes the tables above, and `tools/sizes.py` what the ticks say.

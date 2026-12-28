# Ready for years: what was discussed on one evening, and what came of it

2026-12-27, between the maintainer and the agent that leads the work. An app with this engine spreads to all players and is rarely updated for the engine's sake; a library of 2019 can still be in a game of 2026. So the questions of this evening were: what has to be in the app from the first day, how small can that be, and how do we know that it is right? **This page keeps the questions, the answers, who works on what, and the sources.** What was measured has a link; what is an opinion says so.

## What we decided

| Question | Decision | Why |
|---|---|---|
| Which parts does *Tiny* have? | Each part that a team misses **only after the release** is on. A part whose absence shows while you build may be off | No download brings a missing part later. On the same day files had left *Tiny* to save 10 KB: that was the wrong way, and they come back, with the part for translated modules and a small door for WASI 0.3 |
| What does a new project have? | *Tiny*, as soon as a test shows that everything else can come from a server. *Full* until then | 118 KB today, some 140 with the three parts, against 198 |
| May a plugin ask a server by itself? | Yes, on by default, and only servers that the game lists | Without it in the app nobody can add it later |
| Signed files by default? | No. HTTPS is enough for most, and the tick stays | It is noticed while building: a game has to hold the key |
| Files, events and languages from remote or in the app? | From remote, but for the speed of scripts there will be a tick *Fast JavaScript* and *Fast Lua* | See below |
| When is 0.1.0? | When all of this is done. No hurry | What is in it stays with players |
| 32-bit phones? | The engine supports them | The source has nothing special for 64 bits, so leaving 32 out wins no speed, and a browser build has 32 bits anyway |

## What is slower when it comes from a server

IL2CPP on a PC. [Components](../components.md), [translated modules](../../tools/lower/README.md), [scripts](2026-12-27-fast-scripts-with-one-tick.md).

| | From a server | In the app | Worth it in the app? |
|---|---|---|---|
| A program for WASI 0.3, 318 KB: the first start / each later one | 65 ms, 59 of them in slices / 6 ms | 14 / 14 ms, for 85 KB more | no |
| A task gives way to another one | 1.1 µs | 1.0 µs | no |
| 64 KB of a stream through a component | 79 µs | 0.3 µs | no, until somebody needs it |
| Kotlin, Java, Dart | 1.1 to 1.4 times as long | some 40 KB more | no |
| QuickJS and Lua | interpreted | as C#: 7 to 10 times as fast, for some 170 KB each | for logic in each frame, yes; for an offer or a mission, no |

An event takes 0.02 ms of a frame on a Moto G Play. The 6 ms in [the last round](2026-12-27-the-last-round.md) are three days of an event played in one go.

## The door between a plugin and the game

Today there are four: time, random bytes and texts; files; WASI 0.3; and `wasi:http`. All of them are plain functions of numbers, and a text is a place and a length in the plugin's memory. There is no format of our own. For texts, lists and records the types and the layout are those of [WIT](https://component-model.bytecodealliance.org/design/wit.html).

The idea of this evening is one door in their place, to save some KB (a guess, being measured) and to be ready for questions that nobody has asked yet:

1. One call: a number for what is asked, bytes in, bytes out.
2. A number never changes its meaning. Something new gets a new one.
3. An old engine answers an unknown number with "I do not know that", so that a plugin can take another way.
4. Late answers, streams and cancelling are in it from the first day.

## Is WebAssembly the right choice?

An opinion when we talked. The same evening brought [a comparison with nine other ways](2026-12-27-webassembly-or-what.md) and [a trial with RISC-V](2026-12-27-risc-v-trial.md): a bare core of a tenth of the size and a third of the speed, without a check of files, types or names. We stay with WebAssembly.

- **For it:** many languages compile to it, a file is checked by fixed rules before it runs, the standard does not take instructions away, and the part in the app is small.
- **C# from a server** (HybridCLR, ILRuntime) is what a Unity team would like best. The first one changes il2cpp, which this project does not do.
- **One script engine alone** freezes the largest and least regular part in the app: a JavaScript engine of ours has some 67,000 lines with comments, one for Lua 42,000, and the core with the ticks of *Tiny* some 6,000 without comments. From a server a script engine can be repaired without an update of the app.
- **RISC-V** could have a smaller core. It has no rules for checking a file and no standard for what a plugin may call.

## Where we stand in the table of features

[webassembly.org/features](https://webassembly.org/features/) lists 21 finished proposals (read on 2026-12-27). Four of them are for browsers and one is for the text format. Of the 16 others **this core has 15, and passes over the sixteenth, hints about branches,** which an engine may do. By the same count Chrome and Firefox have 16, Wasmtime and Safari 15, WasmEdge 14, Wasmer, Wasmi and wasm3 12, wazero 7; a feature behind a flag does not count there.

| Not finished yet | Here |
|---|---|
| compact imports, wide arithmetic, stack switching, `func.new`, atomics for one thread | behind a tick, off |
| pages of 1 byte, `memory.discard` | on in *Full* |
| threads that run at the same time | no. A game gives threads, and Unity's objects live on one |
| custom descriptors, half precision, and the others of phase 1 and 2 | no. [features.md](../features.md) says why |

With *Tiny* objects, exceptions, SIMD, tail calls, several memories and 64-bit addresses come through [translating a module](../../tools/lower/README.md#what-it-cannot-do) before it is published. Two gaps are being closed: modules for threads, which the tool refuses, and the parts of the table above.

## How we know that it is right

Tests find faults; they cannot show that there are none. So this evening began what large projects do for the parts that they cannot repair later. The results will stand in the folder `proof` and say what is shown and what is not.

| What | Known from | State on this evening |
|---|---|---|
| Another engine as judge, random modules, planted faults, attacks by agents that did not write the code | Wasmtime | there: [test/Attack](../../test/Attack/README.md), `test/Faults` |
| A model with every possible order of steps: saving, waiting calls, the loader | TLA+ at [AWS](https://cacm.acm.org/magazines/2015/4/184701-how-amazon-web-services-uses-formal-methods/fulltext) and [MongoDB](https://mongodb.com/blog/post/technical/rapid-prototyping-safe-logless-reconfiguration-protocol-mongodb-tla-plus) | begun |
| All inputs of an operation, or a proof by Z3; the same for each cell that does two instructions | | begun |
| An interpreter that is itself proven as judge | [WasmRef-Isabelle](https://pldi23.sigplan.org/details/pldi-2023-pldi/5/WasmRef-Isabelle-A-Verified-Monadic-Interpreter-and-Industrial-Fuzzing-Oracle-for-We), which Wasmtime uses; the standard has [a formal text of its own](https://webassembly.org/news/2025-03-27-spectec/) | begun |
| Every branch of the code is taken by a test | [SQLite](https://www.sqlite.org/testing.html) | begun |
| A made world from one seed: disk, network, clock and the end of the app at any step | FoundationDB, [TigerBeetle](https://docs.tigerbeetle.com/about/vopr), [an explanation](https://martinfowler.com/articles/deterministic-simulation-testing.html) | begun |
| Checks in the machine code that il2cpp makes; random tests that learn; memory that runs out at each point | SQLite, for the last one | begun |
| A switch on the server, slow publishing, reports of errors, a way back | | begun |
| More phones | [Firebase Test Lab](https://firebase.google.com/docs/test-lab/usage-quotas-pricing) has 5 runs a day on real ones for nothing | not now. One Android phone and one iPad are enough for the first release; more devices come after it |
| People from outside who attack it | | not done, and it costs money |

**Nobody can promise that there is no fault.** What can be said at the end is which parts are shown to be right, for which build, and how.

## A fault of this evening that shows why

An app whose update had changed a struct refused the plugins that it had kept, as it should, and then never asked the server for a new one, at no start after it. An agent whose only job was to attack found it before anybody had a release.

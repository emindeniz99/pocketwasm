# The engine as one file: Java, Node and Cloudflare

2026-12-31. The plan for a server that is not .NET: PocketWasm itself becomes one WebAssembly file, and each language gets a thin wrapper. Does that run, and how long does one check take?

**Yes, on all three.** 26 questions gave the same bytes in .NET 10, Node, workerd and Java: results, printed lines, calls of the game, errors with their places, steps and memory.

| | the file | a new process until its first answer | an event with its tests, later | a script as text, later |
|---|---|---:|---:|---:|
| Node 24 | 3.3 MB, 1.2 with gzip | 0.2 to 0.5 s | 14 ms | 2 to 4 ms |
| Cloudflare's workerd | the same | not measured alone | 19 ms | 3 to 6 ms |
| Java 21 with Endive | 2.0 MB as a jar, and 0.4 MB of Endive | 2 to 4 s; 1.2 to 3.1 with a started file | 0.15 to 0.8 s | 10 to 35 ms |
| .NET 10, to compare | | 0.3 to 0.4 s | 12 to 45 ms | 2 to 3 ms |

**So the plan holds.** Java is the slow one, 10 to 40 times slower than .NET. Once the server is warm, checking an event or running a small script stays under a second. A check that uses all of 100 million steps takes 3 to 7 seconds there: give a server's checks a lower limit, such as the 20 million that a game gives a frame. Java needs one setting when we build, see below.

## What was built

- [Engine.cs](2026-12-31-the-engine-as-one-file/Engine.cs) is one question in, one answer out. A question is a line of JSON and behind it the bytes of a plugin, an event or a script. It uses `ScriptHost`, `JzScript` and the player of `check.mjs` as they are. **Nothing in `src` was changed.**
- NativeAOT-LLVM makes the module at the first try. QuickJS and Lua are in it, 1.1 MB of its 3.3.
- **It wants one function from outside,** `game.call`, for what a plugin asks the game. The library of C wants 16 functions of WASI; [nothing.c](2026-12-31-the-engine-as-one-file/nothing.c), 38 lines, answers them inside. Without that file it is a plain module for WASI preview 1.
- It exports its memory, `_initialize`, `room` (a place for the question), `ask`, and `prepare` for a started file.
- **It needs no new part of WebAssembly:** no exceptions, no SIMD, no garbage collection, no threads. .NET's exceptions are made of plain code.
- wasm-opt takes 10 % off, 4 % with gzip, and the answers stay the same.

## Java

Endive's interpreter alone is no way: one event takes 15 seconds, a script 1 to 2. Its compiler takes our main loop, 21 KB of JVM bytecode, without a word. But the JVM leaves each method above 8,000 bytes to its own interpreter, and then nothing is won.

Endive can cut long methods in pieces, `withMethodSplitting(true)`. **At its usual limit the piece with the heart of our loop has 8,453 bytes, just too many.** With `-Dendive.hugeMethodLimit=4000` all pieces are short enough:

| best, ms | `fib(27)` | event with its tests | QuickJS, a small script | Lua, a small script |
|---|---:|---:|---:|---:|
| Endive's interpreter | 17,892 | 15,389 | 2,177 | 1,222 |
| compiler | 1,432 | 2,074 | 170 | 166 |
| compiler, pieces of 8,000 | 901 | 3,075 | 217 | 137 |
| **compiler, pieces of 4,000** | **163** | **484 to 697** | **35 to 37** | **18 to 19** |
| the same, only the JVM's first compiler (`TieredStopAtLevel=1`) | 703 | 459 | 49 | 28 |
| compiler and `-XX:-DontCompileHugeMethods` | 1,844 to 2,431 | 1,677 to 1,812 | 158 to 178 | 109 to 110 |

One core, some seconds for each. With several cores the flag of the JVM came to 180 ms for `fib(27)`: it works, but the JVM needs long to compile such a method, and it is a flag for the whole server. **It is not needed.** The property only counts when the classes are made, so a server sets nothing.

- **The classes are made ahead,** on our computer, with Endive's `build-time-compiler`, in 6 seconds. The server then needs neither Endive's compiler nor ASM. Reading the module takes 0.3 to 0.6 s in place of 1 to 2.
- **A started file helps the first script:** [tools/started](../../tools/started/README.md) takes the module as it is, with both script engines started. The file has 7.8 MB, 2.7 with gzip. A new Java process then has its first answer of QuickJS after 1.6 to 2.3 s in place of 3.1 to 4.3. For an event it brings nothing, and Node gains 0.1 s.
- **A first event takes 2 to 4 seconds in a cold JVM.** A server should ask one question of its own while it starts.
- Heap after the questions: 60 to 160 MB, of which the engine's memory is most.

## Every question

Milliseconds: the first time, and the best of up to 40 (Java: in 6 seconds). All on one core of a shared cloud machine with 4 and a load of 11 to 20, so expect half as much again in either direction. In a Worker it is the whole request, because its clock stands still while it computes.

| | .NET 10 | Node 24 | workerd | Java 21 |
|---|---:|---:|---:|---:|
| a call of a small plugin | 0.9 / 0.0 | 16 / 0.0 | 3.0 / 0.6 | 17 / 0.3 |
| an endless loop, stopped after 10 million steps | 21 / 21 | 82 / 27 | 57 / 44 | 866 / 281 |
| event `offer.ts`, its 3 tests | 88 / 46 | 77 / 14 | 59 / 19 | 3,109 / 770 |
| event `gift.ts` | 119 / 3.8 | 102 / 2.2 | 52 / 5.1 | 918 / 111 |
| JZ: `fib(27)` | 17 / 9.2 | 35 / 13 | 36 / 19 | 672 / 290 |
| JZ: 5 million rounds | 336 / 227 | 295 / 145 | 226 / 207 | 2,651 / 2,327 |
| JZ: 100,000 objects | 73 / 31 | 64 / 41 | 72 / 54 | 2,032 / 1,320 |
| JZ: texts | 209 / 199 | 299 / 272 | 474 / 417 | 7,252 / 3,748 |
| QuickJS: a small script | 8.1 / 3.4 | 71 / 4.4 | 8.7 / 6.2 | 25 / 25 |
| QuickJS: 10,000 rounds with texts | 56 / 33 | 154 / 43 | 104 / 72 | 1,742 / 555 |
| Lua: a small script | 3.8 / 1.8 | 34 / 1.7 | 3.8 / 2.7 | 74 / 30 |
| Lua: 10,000 rounds with texts | 49 / 25 | 65 / 34 | 65 / 56 | 1,505 / 575 |

"First" is of a new engine in Node, and of one that had answered others before in the other columns. The order is that of the alphabet.

**Java with all four cores,** at a load of about 11: `offer.ts` 925 / 147, `gift.ts` 452 / 14, `fib(27)` 165 / 164, the small script of QuickJS 80 / 22, that of Lua 18 / 10, QuickJS with 10,000 rounds 965 / 684.

## Memory, and the 128 MB of a Worker

The engine has 52 MB after its first answer, whatever it was. A script that fills its 64 MB makes 117 to 165 MB of that, and the memory of a module never shrinks.

[A Worker may have 128 MB](https://developers.cloudflare.com/workers/platform/limits/). So there: at most 32 MB for a plugin, which came to 101 MB, and a new engine when the old one has more than 100. One takes 2 ms, and its first answer some dozens. workerd on a computer does not stop at 128 MB; the real one was not tried.

The other limits of Cloudflare: 64 MB for the file, no matter. 10 ms of CPU for a request on the free plan, which is **too little for the first question and for `offer.ts`**. 30 seconds on the paid one, which is plenty.

In a Worker a plugin comes as data and runs, which its own engine forbids. That was the reason for this way, and it holds.

## Two things that surprised

- **The steps of Lua and of an event are not the same twice, in .NET either.** Lua begins with four random bytes (`guest.seed`), JZ's `Math.random` too, and `JzScript` numbers its questions from a random start. The order in tables changes, and with it some dozens of steps. Here all of them were fixed: two through `Imports.Add`, which takes the place of a function given before, two by `build.sh` in a copy of `JzScript.cs` and `Script.cs`. A server that runs again what a player did needs the seed and the clock of that player.
- **`OptimizationPreference=Speed` ends the compiler** with "Code generation failed", each time at another method or two. Without that setting it works, and `Size` works.

## The other way: a small program beside the server

The same Engine.cs by NativeAOT for Linux is a program of **3.4 MB, 1.6 with gzip**, and gives the same 26 answers. It has its first answer 5 to 8 ms after its start and takes 85 MB of memory. Java starts it and writes questions to its standard input.

| | one file inside of the server | a program beside it |
|---|---|---|
| speed | in Java 10 to 40 times slower | that of .NET |
| runs on | everything with a JVM, Node, Workers | one build for each system and processor; not in a Worker |
| a crash | an exception in Java | another process, start it again |
| to do | the wrapper below | the same wrapper, and who starts, watches and ends the process |
| functions of the game while it runs | there, `game.call` | not built; the pipe needs a mark for it, about a day |

.NET's own check named an advisory for `Microsoft.DotNet.ILCompiler` 10.0.13, [GHSA-p3jp-9v83-76w9](https://github.com/advisories/GHSA-p3jp-9v83-76w9). Read it before that program is given to anybody.

## Advice

1. **Go on with one file, for all three.** Node and Workers need nothing more than a wrapper. For Java make the classes ahead, with 4,000.
2. **The wrapper is small.** The two of this trial have 15 and 43 lines, some of them long, [pocketwasm.mjs](2026-12-31-the-engine-as-one-file/pocketwasm.mjs) and [PocketWasm.java](2026-12-31-the-engine-as-one-file/PocketWasm.java). What a user would see, the same in each language:

   ```text
   new PocketWasm(game)                                  game(name, arguments) answers what a plugin asks
   call(plugin, function, arguments, limits)             a plugin
   run(language, text, function, arguments, limits)      JavaScript or Lua as text
   check(event, tests, limits)                           an event, as check.mjs plays it
   memory()                                              for who has a limit
   ```

   Each gives result, printed lines, calls, steps and error. Java: one object for one thread, so a pool of some. Node: a long check stands in the way of all others, so a worker thread. Cloudflare: `game` must answer at once, because a call into the module cannot wait for a promise.
3. **Let the seed and the clock be given** in `ScriptHost` and `JzScript`, before 0.2. It is small, and without it "the same steps" is not true for Lua and events.
4. **The risk is the compiler, not the speed.** NativeAOT-LLVM is an experiment of the .NET team: this is 10.0 rc 1 from their own feed, with no promise. The module that it made is an ordinary file, so we can keep one that works. Build it on GitHub, and play the list of cases against each new one.
5. **A Java server with thousands of checks an hour** takes the program beside it. Offer that when somebody asks.

## Not tried

A real Worker at Cloudflare. ARM. Windows and macOS. GraalVM, whose compiler has no limit of 8,000 bytes. .NET's other ways to a module (`wasi-experimental`, Mono), because the first one worked. Class sharing of the JVM, which may shorten its start. More than one thread at a time in Java. Plugins as components.

## Run it again

```sh
cd docs/research/2026-12-31-the-engine-as-one-file
WASI_SDK_PATH=... ./build.sh OUT                  # wasi-sdk 29; NATIVE=1 also makes the program beside
node cases.mjs OUT/cases JZ PLUGIN.wasm            # its first lines say where the two come from
dotnet OUT/net/engine.dll answers OUT/cases A      # A and B: folders that are there; then `diff -r A B`
node host.mjs answers OUT/engine.wasm OUT/cases B
node worker-ask.mjs answers WORKERD OUT/engine.wasm OUT/cases B
./build-java.sh OUT/engine.wasm OUT/java
java -cp "OUT/java/jars/*:OUT/java/engine.jar:OUT/java/classes" Host answers - OUT/cases ahead B
```

`times` in place of `answers` measures. For a started file: `tools/started/build.sh S`, then `node S/start.mjs OUT/engine.wasm -o started.wasm --call prepare`. WORKERD is the program of the npm package `workerd`, here 2026-12-17.

# PocketWasm in Java

2027-01-01. A backend in Java shall run the scripts of a game and give the same answers. [The trial of yesterday](2026-12-31-the-engine-as-one-file.md) said that it goes. Now there is [a class to copy](../../samples/server/java/README.md).

- **It gives the same bytes:** all 110 cases, on Java 11 and 25, with the class of the demo page in C# and with the same class in Java.
- **A claim of a player takes 7 to 13 ms,** a small script in JavaScript 25, an event with its tests 140 to 220. That is 4 to 10 times as long as in .NET and in a Worker.
- **The start takes 4 to 6 seconds,** and 2 when Maven makes the code of the engine ahead.
- **Endive** runs it: plain Java, and the same answers as wasmtime, which is faster and native.

[All numbers](../../samples/server/java/README.md#how-fast) are of Temurin 25.0.5.1 with `-Xmx1g`, 15 seconds for each line, at a load of 2 to 5 on 4 cores, once with the code made at the start and once ahead. Java 11 was as fast, as far as a load of 12 to 18 lets one say.

## Which engine for WebAssembly in Java

The same `engine.wasm` in three of them, each in its newest version that is older than a week:

| | [Endive](https://github.com/bytecodealliance/endive) 1.3.1, code made ahead | [GraalWasm](https://www.graalvm.org/webassembly/) 25.6.5.1 | wasmtime 48 by [wasmtime4j](https://github.com/tegmentum/wasmtime4j) 2.0.0 |
|---|---:|---:|---:|
| cases with the bytes of .NET | 110 of 110 | 110 of 110 | 110 of 110 |
| start of the process until the first answer, s | 1.5 | 2.4 to 6.0 | 4.1 |
| event `gift.ts`, later, ms | 29 to 62 | 150 to 260 | 3 |
| event `offer.ts` with its 3 tests, later, ms | 250 to 570 | 1,500 to 2,500 | 26 to 36 |
| a small script in Lua, later, ms | 16 to 39 | 72 to 97 | 2 |
| a loop of 5 million steps, ms | 210 to 640 | 1,900 to 2,700 | 25 to 32 |
| packages, MB | 0.4, and 0.6 to make the code at the start | 22 | 51, and one more for its way into Java |
| licence | Apache 2.0 | UPL | Apache 2.0 |
| native code | no | no | yes |
| its classes are for Java | 11 | 17 | 8 |

Java 21 on x64, the middle of 6 and of 15 seconds each, two rounds at a load of 8 to 17 on 4 cores. The start of wasmtime is its compiler, and it can keep what it made; not tried.

- **wasmtime is the fastest, and it is native code:** 35 to 45 MB for each system, for Linux, Windows and macOS on ARM, taken out of the jar into a folder at the start. A fault in it ends the whole server, and no `catch` helps. A server with thousands of checks an hour can take it: the wrapper around `engine.wasm` stays as it is.
- **GraalVM's WebAssembly runs on an ordinary JDK in its interpreter.** Its compiler is a part of GraalVM's own JDK, and with the compiler from Maven on Temurin 25 it said *Version check failed* and went on without. A backend that runs on GraalVM already may look again; not tried.
- **Endive is plain Java,** two packages and ASM, and on an ordinary JDK the faster one of the two that are. So it is Endive.

Endive has its own way to native code, *Redline*, and calls it an experiment. Not tried.

## What was built

- **`PocketWasm.java` and `Json.java`,** for Java 11, as Endive. The JSON is there because each backend has another library for it, and two versions of Jackson do not like each other.
- **`tools/server/Door.cs`:** the class `Game` of the engine, which asks its server for each function. So the functions of the game stand in an interface in Java, and `engine.sum` of the Worker stayed as it was.
- **Threads of its own.** The thread that asks waits, runs the methods of the game itself, for transactions belong to threads, and ends a script whose time is over. So scripts never take more processors than there are engines, also when 1,000 virtual threads ask. Their stack needs no care: with 200 KB in place of the usual 1 MB every case and every recursion ended as before.
- **A started engine is copied.** The first one starts QuickJS and Lua, and all others begin with its memory. So one that broke is there again in about a tenth of a second.

## Traps

- **A method of 8,000 bytes is never compiled by the JVM, without a word.** Endive cuts long methods, and at its own limit three pieces were still too long, one of them in the main loop. With `endive.hugeMethodLimit=4000` none is. One method of 33,791 bytes stays, a copy of 8 KB written out, and takes no time that a profile sees. [Methods.java](../../tools/server/test/java/Methods.java) looks at each, for a later version of Endive.
- **`secret` has to be called before `_initialize`,** once for the whole server, because all engines are copies of the first.
- **That limit is read when the code is made,** so Maven needs it in `.mvn/jvm.config`, and a build that forgot it is slow and right.
- **A `long` above 2^53 as an argument** would lose its last digits, and the numbers of customers are often such. `call` refuses them.
- **A mistake in the game's own method** comes out of `run`, and the script does not see it. In C# a script can catch each exception. On a server a script could swallow a database that is down.
- **`Object.keys(game)` and the addresses that Lua prints** have the order of the class in C#. Java gives the methods of an interface in no certain order, so `@Guest(order = "...")` can say it.

## The same answers, and what strangers try

`tools/server/test/java.mjs`, on Temurin 11.0.33.1 and 25.0.5.1, 913 checks each and none wrong: the cases with the game in Java, with the game in C#, with four threads that play different ones at once, and with the code made ahead. Then `Hostile.java` and the example over HTTP.

What was tried: loops without an end in both languages and in a pattern, by steps and by time; memory without an end; calls, lists, JSON, patterns and proxies that are deep in each other; 27 names through which a script could find Java; 400 pieces of garbage and damaged scripts; 18 events that are none; a method of the game that throws, that is slow, and that runs a script itself; a thread that is interrupted; a `close` while a script runs. And 1,000 requests from 50 threads on two engines, and from 1,000 virtual ones, each with a game of its own and some of them stopped in the middle: none saw anything of another.

**18 planted mistakes in the Java, and 4 in `Door.cs`, are all noticed.** At first 5 of the 18 were not, and each said something:

- A check of *the line of a mistake* never had a number in a message, and one of *a long answer* asked with a question that was as long. Both look now.
- Three pieces of the class did nothing, so they are gone: one cleared an interrupt that Java clears itself, one gave the threads a large stack, and one looked a second time for a number that is too large.

## Not done

- No package on Maven.
- Compiled plugins: the engine as one file takes scripts and events, here as in the Worker.
- Objects of the game with methods, and answers that come later.
- Windows, macOS and ARM: plain Java, and nobody tried. The job in `long.yml` has not run on GitHub yet.
- It is no part of `test/check.sh`: two builds of the engine and Maven take minutes.

## Run it again

```sh
pnpm --dir tools/scripts install --frozen-lockfile
tools/server/build.sh out/server && GAME=tools/server/Door.cs tools/server/build.sh out/java
KEEP=out/keep node tools/server/test/java.mjs out/server out/java
KEEP=out/keep test/Faults/java.py out/java
```

[Times.java](2027-01-01-pocketwasm-in-java/Times.java) measures the class. [Compare.java](2027-01-01-pocketwasm-in-java/Compare.java) with one of the three files beside it measures the engines, with the questions of [questions.mjs](2027-01-01-pocketwasm-in-java/questions.mjs). Each says in its first lines what it wants.

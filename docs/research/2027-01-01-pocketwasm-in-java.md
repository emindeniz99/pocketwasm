# PocketWasm in Java

2027-01-01. A backend in Java shall run the scripts of a game and give the same answers. [The trial of yesterday](2026-12-31-the-engine-as-one-file.md) said that it goes. Now there is [a class to copy](../../samples/server/java/README.md).

SUMMARY

## Which engine for WebAssembly in Java

The same `engine.wasm` in three of them, each in its newest version that is older than a week:

COMPARE

- **wasmtime is the fastest, and it is native code:** 35 to 45 MB for each system, for Linux, Windows and macOS on ARM, taken out of the jar into a folder at the start. A fault in it ends the whole server, and no `catch` helps. A server with thousands of checks an hour can take it: the wrapper around `engine.wasm` stays as it is.
- **GraalVM's WebAssembly runs on an ordinary JDK in its interpreter.** Its compiler is a part of GraalVM's own JDK, and with the compiler from Maven on Temurin 25 it said *Version check failed* and went on without. A backend that runs on GraalVM already may look again; not tried.
- **Endive is plain Java,** two packages and ASM, and on an ordinary JDK the faster one of the two that are. So it is Endive.

Endive has its own way to native code, *Redline*, and calls it an experiment. Not tried.

## What was built

- **`PocketWasm.java` and `Json.java`,** for Java 11, as Endive. The JSON is there because each backend has another library for it, and two versions of Jackson do not like each other.
- **`tools/server/Door.cs`:** the class `Game` of the engine, which asks its server for each function. So the functions of the game stand in an interface in Java, and `engine.sum` of the Worker stayed as it was.
- **Threads of its own.** The thread that asks waits, runs the methods of the game itself, for transactions belong to threads, and ends a script whose time is over. So scripts never take more processors than there are engines, also when 1,000 virtual threads ask. Their stack needs no care: with 200 KB in place of the usual 1 MB every case and every recursion ended as before.
- **A started engine is copied.** The first one starts QuickJS and Lua, and all others begin with its memory. So one that broke is there again in some dozens of milliseconds.

## Traps

- **A method of 8,000 bytes is never compiled by the JVM, without a word.** Endive cuts long methods, and at its own limit three pieces were still too long, one of them in the main loop. With `endive.hugeMethodLimit=4000` none is. One method of 33,791 bytes stays, a copy of 8 KB written out, and takes no time that a profile sees. [Methods.java](../../tools/server/test/java/Methods.java) looks at each, for a later version of Endive.
- **That limit is read when the code is made,** so Maven needs it in `.mvn/jvm.config`, and a build that forgot it is slow and right.
- **A `long` above 2^53 as an argument** would lose its last digits, and the numbers of customers are often such. `call` refuses them.
- **A mistake in the game's own method** comes out of `run`, and the script does not see it. In C# a script can catch each exception. On a server a script could swallow a database that is down.
- **`Object.keys(game)` and the addresses that Lua prints** have the order of the class in C#. Java gives the methods of an interface in no certain order, so `@Guest(order = "...")` can say it.

## The same answers, and what strangers try

TESTS

## Not done

- No package on Maven.
- Compiled plugins: the engine as one file takes scripts and events, here as in the Worker.
- Objects of the game with methods, and answers that come later.
- Windows, macOS and ARM: plain Java, and nobody tried. The job in `long.yml` has not run on GitHub yet.
- It is no part of `test/check.sh`: two builds of the engine and Maven take minutes.

## Run it again

```sh
tools/server/build.sh out/server && GAME=tools/server/Door.cs tools/server/build.sh out/java
KEEP=out/keep node tools/server/test/java.mjs out/server out/java
KEEP=out/keep test/Faults/java.py out/java
```

[Times.java](2027-01-01-pocketwasm-in-java/Times.java) measures the class. [Compare.java](2027-01-01-pocketwasm-in-java/Compare.java) with one of the three files beside it measures the engines, with the questions of [questions.mjs](2027-01-01-pocketwasm-in-java/questions.mjs). Each says in its first lines what it wants.

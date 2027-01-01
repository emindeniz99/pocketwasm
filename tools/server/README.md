# The engine as one file for a server

`engine.wasm` is PocketWasm itself with QuickJS and Lua, compiled to one WebAssembly file of 3.2 MB, 1.2 zipped. A server that is not .NET runs scripts and events with it, and gets the same bytes as .NET. It wants nothing from outside: no files, no clock, no network. [Why this way](../../docs/research/2026-12-31-the-engine-as-one-file.md).

A server in .NET does not need it: take the engine as in a game.

**Examples to copy:** [Java](../../samples/server/java/README.md), and [a Worker of Cloudflare](../../samples/server/worker/README.md), whose `pocketwasm.mjs` works in Node too.

## Build it

```sh
tools/server/build.sh out/server
```

It needs Linux x64 and the SDK of .NET 10, takes a minute, and brings the rest by itself. `out/server/net` is the same as a program of .NET, for the test.

**The file is not in git, and `engine.sum` says which one it has to be.** The same sources give the same file, in another folder too. After a change in `src`, in `tools/run` or in `tools/scripts/csharp` it is another one:

1. `WRITE=1 tools/server/build.sh out/server` writes the new sum.
2. `node tools/server/test/test.mjs out/server`, as below.
3. Commit `engine.sum`. The workflow that publishes takes no other file.

**After another .NET in `mise.lock`** `build.sh` stops with *NU1004*: a package comes with the SDK, and `engine.lock.json` names the one of before. `dotnet restore tools/server/engine.csproj -p:For=wasi -p:Locked=false` writes the new one, with the .NET of `mise.lock` and no other. Then the three steps above. From 10.0.402 to 10.0.405 the file stayed the same.

**The game can stand outside:** `GAME=tools/server/Door.cs tools/server/build.sh OUT` makes an engine that asks its server for each function of the game, with one import, `game.call`. [Door.cs](Door.cs) says what goes over. `samples/server/java` is made that way. No sum is kept for this one: its test builds it.

NativeAOT-LLVM makes it, an experiment of the .NET team without a promise. Versions of the compiler and of wasi-sdk are fixed in `engine.csproj` and `build.sh`. Who gives the file to others adds the notices of its parts: [the script engines](../../plugins/guests/engines/LICENSES.md) and .NET.

## Test it

```sh
pnpm --dir tools/scripts install --frozen-lockfile
pnpm --dir samples/server/worker install --frozen-lockfile
node tools/server/test/test.mjs out/server
```

It plays 110 cases of [cases.mjs](test/cases.mjs) in .NET and in the Worker, and each has to give the same bytes: numbers at their edges, dates, emoji, loops without an end, too much memory, mistakes with their lines, events. Then it tries what a public address needs, also with events that work where no step of their script is: [hidden.mjs](test/hidden.mjs). `node tools/server/test/hidden.mjs out/server/net 20000000` plays those in .NET alone, in half a minute, and says how long each took.

- `--page FOLDER`: the page too, made with `node tools/page/build.mjs -o FOLDER --server http://127.0.0.1:8787`. Its engine plays the same cases, and its button is pressed. Needs Playwright.
- `--worker https://ADDRESS`: a Worker that is published already, in some minutes.
- `--steps 500000`: with the ceiling of the free plan.

**In Java**, with Maven and a JDK:

```sh
GAME=tools/server/Door.cs tools/server/build.sh out/java
node tools/server/test/java.mjs out/server out/java
```

The same cases, with the class of the demo page once in C# and once in Java, with four threads at once, and with the code that Maven makes ahead. Then [Hostile.java](test/java/Hostile.java): loops without an end, too much memory, scripts that look for Java, garbage, and 1,000 requests at once of which each has a game of its own. `--java HOME` says which JDK runs it, also more than one.

**Something differs?** Then a server would call an honest player a liar. Look at which one is alone.

## The question and the answer

For who writes another wrapper. The file exports `memory`, `secret`, `_initialize`, `room` and `ask`:

0. Where strangers may ask, call `secret(one, two)` with two random numbers of 32 bits, before all else. The tables of names then have an order that nobody can know. No answer depends on it.
1. Call `_initialize` once.
2. `room(length)` gives the place for a question of so many bytes. Write it there.
3. `ask(length)` gives the place of the answer: its length in four bytes, the lowest first, and then the text in UTF-8.

A question is one line of JSON, a line feed, and the bytes of the script or of the event:

```text
{"language":"js","name":"script.js","function":"price","arguments":[7],"clock":1798747194082,"seed":7,"steps":500000,"megabytes":32}
{"tests":{...},"steps":100000,"allSteps":500000,"megabytes":32}
```

The answers are those of [the Worker](../../samples/server/worker/README.md#what-you-can-ask). The engine does not look whether the limits make sense: the wrapper's server does. When a call ends in an exception of WebAssembly, take a new instance.

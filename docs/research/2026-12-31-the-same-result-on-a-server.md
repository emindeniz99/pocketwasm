# The same script in the browser and on a server

2026-12-31. The demo page shall show that a script gives the same result on a phone, in a browser and on a server. The server is a Worker of Cloudflare, with [PocketWasm as one file](2026-12-31-the-engine-as-one-file.md). Does it give the same bytes, does it fit into Cloudflare's free plan, and what can a stranger do to it?

- **The same bytes in all three.** 110 cases in .NET 10, in workerd and on the page, and 6,114 files of the official JavaScript tests in .NET and in the one file: none differs.
- **The free plan is enough for the examples of the page,** with a limit of 500,000 steps. Only *Too much memory* ends for lack of steps then, for 16 MB take 1.2 million. It is not enough for 20 million steps, nor for an event with three tests.
- **It is not online.** Nobody has tried a real Worker at Cloudflare. All numbers are from workerd, the program that Cloudflare runs Workers with, on a computer of ours.

## What was built

| | |
|---|---|
| [tools/server](../../tools/server/README.md) | builds `engine.wasm`, and the list of cases with its test |
| [samples/server/worker](../../samples/server/worker/README.md) | the Worker, to copy: a script, an event with its tests, a claim of a player |
| [the page](../../tools/page/README.md#the-same-on-a-server) | *Run it on a server too*, only with `--server` |
| [publish-server.md](../publish-server.md) | how the maintainer publishes it, what it costs, how to switch it off |

It stands below `samples`, for that is where people look for something to copy, and in a folder `server`, for Java and Node come beside it. The engine for it is a tool and no sample: nobody shall have to build it by hand.

## The free plan

Cloudflare allows [10 ms of processor time for a request](https://developers.cloudflare.com/workers/platform/limits/), with some patience when a Worker rarely needs more. Milliseconds, as Linux counts them for the thread that runs the Worker:

| | first request of a new process | the next ones | later | |
|---|---:|---:|---:|---|
| the five examples in JavaScript | 7 to 11 | 5 to 8 | 5 to 6 | fits, the first one on the edge |
| the example in Lua, and a claim | 4 | 2 to 3 | 2 | fits |
| an endless loop, stopped after 500,000 steps | 8 | 6 | 6 | fits |
| the same, the most expensive steps that we found | 9 | 7 to 8 | 7 | fits, narrowly |
| an endless loop, 1 million steps | 10 to 12 | 8 | 8 | on the edge |
| event `gift.ts` with 2 tests | 9 to 10 | 5 | 4 | fits |
| **event `offer.ts` with 3 tests** | **26 to 41** | **19 to 29** | **19 to 22** | **does not fit** |
| **an endless loop, 20 million steps** | **80** | **70** | **70** | **does not fit** |
| **the same, the most expensive steps** | **150 to 180** | **150** | **150** | **does not fit** |

[cpu.mjs](2026-12-31-the-same-result-on-a-server/cpu.mjs), two rounds with three processes for each line and the middle of them, on a shared cloud machine with 4 cores and a load of 5 to 10. Each number can be a third larger or smaller, and Cloudflare's machines are others.

| The other limits | allowed | ours |
|---|---:|---:|
| the size of the Worker | 64 MB | 3.2 MB, 1.1 zipped |
| the start of a new one | 1 s | 0.13 s |
| memory | 128 MB | 52 MB, and 84 at most, whatever a script did |
| requests in a day | 100,000 | |

**The start of QuickJS is most of a small request:** 0.7 million steps, where the script takes 0.25. It cannot be done once for all, because the random numbers of JavaScript begin with the clock. A look into the memory of two started engines found the clock in five places, one of them mixed. An engine that takes its clock after the start would save it: one function more in `quickjs.c`. A request would then take about 2 ms and not 5. That is an estimate from the steps, and was not tried.

**The first request of a new Worker took 8 to 15 ms at first.** Now both engines run a script of their own at the start, which has a second for itself, and it takes 7 to 11.

## What differed

- **`Date.now()` was not the time that the game gave.** `ScriptHost` computed nanoseconds in a `double`, and since 1970 those are too many for one: 37.5 % of all milliseconds became the one before. All three places had it alike, so they agreed with each other and not with the clock. Repaired before 0.1.0, for no server could repair it in an app that players have.
- **With 500,000 steps no JavaScript ran at all,** in all three alike, for the start of QuickJS counted against the script. Every case was "equal", and every one an error. The limit is that of the script alone now, in `tools/run` too.
- **By design, a server ends some things that a page does not:** a value of more than 1 MB between script and engine, more than 65,536 characters printed or given, and tests that take more steps together than one request may. The first and the last are errors that say so. The second is cut, and the page cuts its own in the same way before it compares.

Not a difference: NaN has the same bits everywhere, sinus and its relatives the same last digits, a table of Lua the same order with the same seed, and memory ends at the same piece.

## What a stranger can do

40 scripts and modules tried to get much time out of 20 million steps, and memory out of the engine: [worst.mjs](2026-12-31-the-same-result-on-a-server/worst.mjs).

- **None takes more than three times as long as a plain loop.** The worst makes a function with `eval` again and again.
- **The memory stays below 84 MB.** The file itself allows 100, so a Worker does not come to its 128. With a ceiling of 56 MB the engine also ended each script with an error, and went on.
- **Two ways around the limit in the tests of events, both closed.** A plan with `wait` for a million years was a loop in C# without an end. And a module could do its work in the functions that JZ has around each call, whose steps nobody counted. `script.Steps` counts them now, in games too.
- **A trap ended a test without its steps in the count,** so a hundred tests that never end took a hundred times the limit. A stopped call now costs all of its steps.

**2027-01-01: that closed two ways of some dozen.** A review from outside found four more, and a look for their brothers some others: the function that makes room for an argument, the timers of one long `wait`, a long text that a call gives back, the start function of a module, a long answer of the game or an error that a script asks for again and again. With 5 million steps a request took up to 15 seconds, and some had no end within 20. Each was repaired at its place before, and the next place was forgotten. Now a script has one way into its module, the class `Inside` in [Script.cs](../../tools/scripts/csharp/Script.cs): it counts, and a call gets no more than what is left of all steps. `tools/checks.py` stops when a script goes around it. [hidden.mjs](../../tools/server/test/hidden.mjs) has 30 such events. In the engine as one file, in Node, each takes 1 to 47 ms of processor time with 5 million steps, as a loop does. Honest events take 0.3 to 0.8 % more steps and the same time.

## Whether the test can fail

Each of these faults was planted, and the test noticed it: no limit for the size, no ceiling for steps, another page may ask, a page may read that may not, no `vary`, nobody counts requests, one count for all visitors, a wrong clock, a wrong seed, the same seed for all, wrong tests without a word, GET, all steps for one call, any claim is right, a script as Latin text. In the engine, built anew for each: one game for all visitors, no clock, 15 digits in place of 17, 1 MB less memory, steps that a module hides, a wait and a stopped call that cost nothing, no end for what tests write. On the page: two results that are always equal, another clock, the limit of the visitor in place of that of the server, a word about steps that nobody compared, any address allowed.

Four things were wrong in the test itself. The check of 30 requests a minute failed when two runs came within one minute, because wrangler remembers. The first one of memory from the call before ended for lack of steps and had looked at nothing. A request that never ends held up the whole test. And a Worker that such a test had left on the port answered in place of the next one, so three faults were "noticed" for a wrong reason and had to be planted again.

## The same file from the same sources

Two folders gave two files, 16 bytes apart: the compiler of C# puts the place of the sources into the name of what it makes. With `PathMap` both are the same, so a sum can say which file it has to be. **Another computer was not tried,** and GitHub's is the first one that will.

Not better: `wasm-opt` made the file 9 % smaller, 3 % zipped, and not faster; `-O3` in place of `-O2` changed nothing. wasi-sdk 35 does not link with this compiler, which wants 29.

## Not tried

A real Worker, a real token, and whether *Workers Scripts, Edit* alone is enough for wrangler. Whether the free plan has rate limits: Cloudflare's page does not say, and `worker.mjs` works without. Firefox and Safari. A phone. Plugins that are no events.

## Run it again

```sh
tools/server/build.sh out/server
node tools/page/build.mjs -o out/page --server http://127.0.0.1:8787
node tools/server/test/test.mjs out/server --page out/page
cd docs/research/2026-12-31-the-same-result-on-a-server
node cpu.mjs WORKERD ../../../out/server/engine.wasm
node worst.mjs ../../../out/server/engine.wasm
node test262.mjs ../../../out/server TEST262 6000
```

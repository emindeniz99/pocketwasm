# A second core for a plugin: the case for

2027-01-02, before 0.1.0, main at `860936d1`. One side of a discussion, and [the other side](2027-01-02-a-second-core-against.md) did not see it: this page argues for doing something, and names what it costs. Nothing is built. [A script](2027-01-02-a-second-core/for-run.sh.txt) ran three small plugins on the core alone: .NET 10 on x64 with four cores, *Tiny* plus saved states. **Nothing ran in Unity or on a phone, no size was measured, and each KB and day below is a guess** beside a number of `docs/sizes.md`.

**The answer in one line: a second core is the one large thing that no download brings later. Give a plugin workers, each with a memory of its own and no function of the game, under the name `work-1`.**

## 1. What exists today

| | At the same time on a second core? | Who starts it | In an app that is out, with the component and the kit alone |
|---|---|---|---|
| Several plugins, a store each | the core can: stores run on different threads (`test/AttackGuests`, eight at once). The component does not: all of it is in `Update` | the game's C# | by turns, each with its 2 ms of a frame |
| Stacks in one plugin (`stacks-1`) | never. Turns, where the plugin says | the plugin | yes |
| Joining (`wasm.join`) | never. The same store and memory | the plugin | yes |
| `Begin` in slices, and the function of each frame | no. 2 ms of each frame on the game's thread | the game's C#; the plugin only inside its frame function | yes |
| The core's functions on another thread | yes, measured | the game's C#, some 40 lines written before the release | no |
| `WASM_ATOMICS`, or `tools/lower` | never. A program for threads does its work on one, and `thread-spawn` says -1 | the plugin asks and hears no | yes, by turns |

The one thing that the component does on another thread today is to read and check a file.

## 2. The designs

**a. A tick on the component: this plugin computes beside the game.** The whole plugin moves to a second thread. The game's thread keeps a queue of its questions ("how much gold?") and answers them in its next frame, as a Java executor that comes back to the UI thread with `invokeLater`.
- *Door:* none. Rule 5 of `docs/doors.md` says already that an answer may come later.
- *C#:* a field that the plan can set; `Begin`, the frame function and the start run on a thread of the pool, a million steps at a time; each function of the game answers through `Imports.Each` on the game's thread.
- *Costs:* 1 to 2 KB, three to five days, the model in `proof`, a round on phones (the fifth look's numbers).
- *Never:* fast for a plugin that asks the game often. Each question costs a frame, so 100 questions take 1.7 seconds. A shop that draws its window through the game gets slower.
- *When it goes wrong:* a trap as today. But one function of the game that was not wrapped runs on the wrong thread and ends the app without an exception.

**b. A plugin starts a worker.** "Start a second one of me, here is the board as bytes, tell me the best move." The worker has a store, a memory and limits of its own, and gets **no function of the game**, only messages. It is a Web Worker with `postMessage`, an Actor of Luau, an isolate of Cloudflare.

| `work-1` | Types | Gives |
|---|---|---|
| `spawn(at, length)` | `ii:i` | a number above 0 for a worker made of the module at this place; length 0 means this plugin's own file. Its export `work` runs once, and the worker is over when that returns. -45 no module for this app, -48 no room |
| `post(worker, at, length)` | `iii:i` | copies the bytes to it. Worker 0 is whoever started me. 0, or -48 |
| `take(worker, to, room)` | `iii:i` | the length of its next message, copied when it has room. -1: not now. Another number below 0: it ended, and why |
| `wait(worker, nanoseconds)` | `il:i` | the caller sleeps until a message is there, and the game goes on. 1 or 0 |
| `end(worker)` | `i:i` | stops it between two slices. 0 |

- *C#:* one class. For each worker a store, two queues of byte arrays, and a thread on phones and .NET, or a turn in the plugin's own slice in WebGL and where the plan says so. The component gives it as it gives `Stacks`.
- *Costs:* 3 to 5 KB (stacks are 9.6, joining 4.2, `Begin` of the component 1.8 to 2.0); eight to twelve days with a model of two queues and a stop, planted faults and the frozen app; a round on phones.
- *Never:* shared memory, so a picture of 4 MB is copied (not measured). A call of the game: the worker asks its plugin. More speed than cores.
- *When it goes wrong:* a trap ends the worker alone, and `take` says so. Steps and memory count against the plugin's limits. When the plugin ends, its workers stop at the next slice. In the background the system stops every thread, and the plugin has heard `app_event` 1, because it stands in no call. Today a plugin that computes with `Begin` does not hear it at all.

**c. Fork.** A copy of the plugin as it is, memory included: the child tries something, and the parent throws it away.
- *Door:* `work-1.fork(argument)`, `i:i`: a worker that starts at `work` with the parent's memory, globals and tables.
- *Measured:* some 2.8 ms for each MB, 0.14 ms for a plugin of 128 KB, 165 ms and 64 MB more for one of 64 MB.
- *C#:* *Tiny* has no saved states (17.4 KB with the saved starts). A copy without the byte format: 2 to 3 KB, four to six days.
- *Never:* in the middle of a call, with stacks that stand, with joined modules, or with objects of C# in a table. `Save` refuses all four, so a language that joins its programs cannot fork.
- An AI does not need it: the board of the trial is 42 bytes, and a message carries it.

**d. Real threads with shared memory.** Two threads of C# in one store and one memory: Java's world of `synchronized`.
- *Door:* the names exist: `wasi.thread-spawn` (-1 today), `env.__pthread_create_js`, the atomic instructions.
- *C#:* a store that several threads run in; memory through `Interlocked`, designed in `docs/memory.md` and not built; stack, steps, tables, collector and joiner behind locks; every proof again. Weeks, and no guess at its bytes has a basis.
- *Never:* in WebGL, and for modules that `tools/lower` translated. The same answer on a server (0.2 of the roadmap) is lost, and a race in a plugin is a wrong number that only a phone shows.
- WASI took `wasi-threads` out (Wasmtime 47), so its target, `wasm32-wasip1-threads`, has no successor yet.

**e. WASI 0.3 and the Component Model.** Tasks run here already, by the converter that a server brings, on stacks. The text of the Component Model has two sets of built-ins ([Text.md](https://github.com/WebAssembly/component-model/blob/main/design/mvp/Text.md), read 2027-01-02):
- 🧵 `thread.new-indirect`, `thread.suspend`, `thread.resume-later`: threads by turns, which "do not allow a single component instance to increase its internal parallelism". A later converter makes calls of `stacks-1` of them. 0 KB in the app.
- 🧵② `thread.spawn-ref`, `thread.spawn-indirect`, `thread.available-parallelism`: they wait for [shared-everything threads](https://github.com/WebAssembly/shared-everything-threads), a draft. [The roadmap of WASI](https://wasi.dev/roadmap) names "threading built-ins" as candidates, with no release.

So the standard gives no second core until that draft is done, and then it is design d. An app of 2027 answers `available-parallelism` with 1. Without shared memory the standard's shape is two components side by side: design b.

**f. Only a door.** It exists: a plugin imports `work-1.HAS-spawn`, an app of today answers 0, and the plugin goes the slow way. That costs nothing and gives an app of 2027 nothing.

| To keep it open | The smallest thing |
|---|---|
| a | a sentence in `doors.md`: a function of the game may answer a frame later, also when it is quick today |
| b, c | the names and types above in `doors.md` and `tools/forms.py`, and the word `work-1` for `Module.Parts` |
| d, e | there: -1, `tools/lower`, the converter, `stacks-1` |

## 3. Who would use it

A cheap phone runs 70 to 125 million steps a second (`2027-01-01-how-many-steps-a-call-needs.md`). The phone columns are calculated from that, not measured.

| Plugin | Steps | One core of the PC | Slices of 2 ms at 60 frames | A phone's core | A phone in slices, at 60 and at 30 frames |
|---|---:|---:|---:|---:|---:|
| Path finding: 40 flow fields of 256 x 256, a tower defence after each wall | 78 million | 253 ms | 2.1 s | 0.6 to 1.1 s | 5 to 9 s, 10 to 19 s |
| AI opponent: Connect Four, 8 moves ahead | 166 million | 410 ms | 3.4 s | 1.3 to 2.4 s | 11 to 20 s, 22 to 40 s |
| Level: 4 caves of 384 x 384 | 468 million | 995 ms | 8.3 s | 3.7 to 6.7 s | 31 to 56 s, 62 to 111 s |

- **On another thread** the three took 250, 412 and 1,150 ms. A frame of the game took 6.44 to 6.51 ms alone and 6.45 to 6.49 ms beside it (the median of each run; the worst frame 7.2 alone and 7.1 beside).
- **Workers** (design b, by hand): the AI's seven first moves took 414 ms with one worker, 232 with two, 152 with three. A new worker took 0.05 ms.
- **Against it:** one flow field is 2 million steps, 16 to 28 ms of a phone, and done in 8 to 14 frames of slices. Small work needs no core. The case begins near 100 million steps.
- **Today's way out:** the plan raises *Milliseconds Per Frame*. At 8 ms the plugin is four times as fast, and half of the game's frame is gone.
- **Not measured:** unpacking and parsing large data; a compiler on the phone (the sample language translated 373 bytes in 0.4 ms, so small programs need nothing; Python is open); a fight played again to check it, which the roadmap gives to the server.

## 4. Phones and Unity

| | What it means for a worker | Source, read 2027-01-02 |
|---|---|---|
| IL2CPP's collector is Boehm's. Without the incremental mode it "stops the main CPU thread", perhaps for "hundreds of milliseconds". A thread is registered, and its stack is searched | the worker stands still with the rest, and its stack is one more to search. The engine's loop makes no garbage, so a worker causes no collection. Not measured | [Unity 6000.7](https://docs.unity.com/en-us/engine/current/manual/analysis/performance-memory/managed-memory/incremental-garbage-collection), [Unity, 2015-07-09](https://unity.com/blog/engine-platform/il2cpp-internals-garbage-collector-integration) |
| Cores: the Moto G Play 2024 has 4 large and 4 small; a Dimensity 6300 has 2 large and 6 small. Unity sets affinity and priority of its main, render and job threads by that | with 2 large cores the game's main and render threads probably have both (the page does not say), and the worker gets a small one. At half the speed (a guess) that is still four times a slice, which is an eighth of a large core | [Qualcomm](https://www.qualcomm.com/products/snapdragon-680-4g-mobile-platform), [MediaTek](https://www.mediatek.com/products/smartphones/mediatek-dimensity-6300), [Unity](https://docs.unity.com/en-us/engine/current/manual/platform-specific/android/developing/optimization/thread-configuration) |
| iOS suspends an app in the background; another thread than the main one has a stack of 512 KB | a worker stops and goes on with the app. Without functions of the game it needs 25 KB of stack (`docs/use.md`) | [Apple](https://developer.apple.com/documentation/uikit/extending-your-app-s-background-execution-time), [Apple](https://developer.apple.com/library/archive/documentation/Cocoa/Conceptual/Multithreading/CreatingThreads/CreatingThreads.html) |
| WebGL: "Managed (C#) threads aren't supported" | workers take turns in the plugin's slice: the same answers, no gain | [Unity 6000.7](https://docs.unity.com/en-us/engine/current/manual/platform-specific/webgl/intro/technical-overview) |
| Unity's job system is for Burst and plain data | it cannot run an interpreter in managed C#. A thread of .NET can | |
| 32 bits: a `long` is not written in one piece | what two threads share is an `int`, `Interlocked` or a lock. Workers share two queues | |
| Heat and battery | a second busy core warms a cheap phone, and a warm phone slows every core. Nobody measured it, so the plan must be able to switch workers off | |

**What the second core costs the frame:** nothing on a PC with idle cores. On a phone nobody knows, and half a day with `unity/Trial` would say.

## 5. What I would do

1. **Build b before 0.1.0, small:** the five functions, at most two workers at once, by turns in WebGL, and the plan can say "by turns" for any phone. Of a, b and d it is the only one where no function of the game can land on the wrong thread, which was the largest danger of a. The plugin decides, so no C# of a game has to foresee it. And it is the shape that browsers, [Roblox](https://create.roblox.com/docs/scripting/multithreading) and Cloudflare chose for code of others; Roblox added it after years on one thread.
2. **Not a as a part.** A sample of 40 lines for a game that wants it is enough, and the sentence on answers that come later.
3. **Fork later:** write the name down now, and put `work-1` under rule 3, so that `fork` says -52 in an app that has workers.
4. **Never d in this core,** and for e nothing in the app: converters and `stacks-1` carry the standard, by turns.
5. **If b is too much now:** fix the door of b in `doors.md` all the same, correct "two plugins run on two cores already" to "in a game that writes the C# for it", and ship the sample. Then an app of 2027 can ask and can never do it.

**What it costs, honestly:** two weeks and a phone round before a release that has no hurry, 3 to 5 KB in every app, a second path to test (threads and turns), and a kind of fault that is new here: two threads. Nobody has asked for it, and events, rules and prices do not compute.

**What I would regret in 2029:** only b. Phones have eight cores, and a plugin has an eighth of one. Each other gap of the five looks was closed by a file from a server. This one is C# in the app, and a language that translates its programs on the phone, an AI opponent or a generated level in an app of 2027 would take 8 to 17 times as long as one core of the same phone needs, and more against two or three cores. I would not regret d, c or a.

## Not done

No phone, no Unity, no IL2CPP, no size. The workers of the trial are 20 lines of C# and no door. A large message, a collection beside a worker and a warm phone were not measured.

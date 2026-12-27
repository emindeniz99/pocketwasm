# The browser's own engine below the C# API

A trial of 2026-12-26. In WebGL a game runs inside an engine for WebAssembly already. The trial hands a module to that engine and keeps the C# API: `Module`, `Instance`, `Imports`, `Memory`, `Function` and `Call`.

**It was built the same day: [docs/browser.md](../browser.md) says how it works now. This page is the trial before it.** Three things came out better or other than here: the counter is written in C# and takes 7 ms in place of 20, a call of C# takes 170 ns in place of 288, and the build grows by 16 KB in place of 10, for more code of it is C# now. Point 4 of the list at the end was measured and not built.

**Recommendation: build it, as a part of the package that a game turns on for one module at a time. The interpreter stays and takes over when the browser cannot.** Scripts ran 17 times as fast as interpreted in Chromium, on average over 20 programs, and none of them could stop the page. It is not smaller: a build grows by 10 KB with Brotli.

What was used: Unity 6000.0.85f1's il2cpp and emscripten with `-O3`, without the editor. Chromium 159. JavaScriptCore of WebKitGTK 2.52.6, the engine of Safari, as a program (`jsc`) and in a page. No Mac, no iPhone, no Firefox and no Android phone was here.

## What a game would write

```csharp
var module = new Module(bytes);
if (!Browser.Use(module, out string why))
    Debug.Log("interpreted: " + why);
var instance = new Instance(module, imports, store);   // as before
```

`Use` writes a counter into the module and gives it to the browser. All that follows stays the same. `false` means that the browser does not take this module, and the interpreter runs it.

## How fast

Milliseconds, best of three rounds, Chromium. "As C#" is [tools/to-csharp](../../tools/to-csharp/README.md), which needs the module when the game is built. "No counter" cannot stop a loop, and is here to show what the counter costs.

| Program | Interpreted | As C# | Browser | Browser, no counter |
|---|---:|---:|---:|---:|
| C loop | 28.8 | 2.48 | 2.50 | 2.02 |
| C fib | 2.75 | 0.31 | 0.185 | 0.155 |
| C sieve | 15.6 | 2.55 | 1.16 | 0.785 |
| C planets | 6.58 | 0.845 | 0.205 | 0.145 |
| C matrix | 9.91 | 0.655 | 0.25 | 0.18 |
| C checksum | 8.29 | 0.455 | 0.455 | 0.375 |
| C sort | 4.82 | 0.755 | 0.405 | 0.27 |
| C particles | 5.4 | 0.46 | 0.17 | 0.10 |
| QuickJS starts | 16.4 | 13.1 | **44.3** | 15.6 |
| JS fib(20) | 38.7 | 8.28 | 3.5 | 1.89 |
| JS 20,000 objects | 226 | 32.3 | 9.28 | 4.99 |
| JS entities | 8.78 | 1.98 | 0.5 | 0.27 |
| JS vectors | 10.5 | 1.25 | 0.39 | 0.22 |
| JS particles | 4.82 | 1.03 | 0.195 | 0.12 |
| JS path | 9.61 | 1.18 | 0.355 | 0.205 |
| JS events | 18.7 | 2.1 | 0.78 | 0.45 |
| JS inventory | 8.16 | 0.925 | 0.325 | 0.2 |
| JS results | 9.52 | 1.0 | 0.31 | 0.175 |
| JS behaviour | 2.1 | 0.35 | 0.105 | 0.06 |
| JS parse | 9.51 | 1.28 | 0.545 | 0.28 |
| **Mean, times as fast** | 1 | 7.3 | **17** | 28 |

Two runs of the table gave 14.5 and 17 times: the machine is shared, and the interpreted column moved most. In `jsc` the means were 6.0, 16.3 and 21.8.

So "20 to 50 times" holds for calculations, and without a counter. With the counter it is 11 to 40 times for all but the start.

**The start is slower.** A module of 676 KB costs 23 ms once, in `Use`: 20 for the counter and 2 for the browser's reading. Each start of QuickJS then took 38 to 44 ms in place of 16. Its first script took 9.7 ms and not 3.6. The engine compiles each function when it runs for the first time. In `jsc` a start took 60 ms.

What single steps cost, in nanoseconds:

| Step | Interpreter | Browser, Chromium | Browser, `jsc` |
|---|---:|---:|---:|
| C# calls a function of the module | 59 | 130 | 103 |
| The module calls a function of C# | 48 | 288 | 340 |
| `Memory.ReadInt` | 6 | 80 | 107 |
| `Memory.Read` of 1 KB | 15 | 519 | 584 |
| `Memory.Write` of 1 KB | 55 | 121 | 149 |

A script that mostly calls C# gains little. One that calculates between its calls gains a lot. With exceptions of WebAssembly itself (Unity's *WebAssembly 2023*) the two calls take 81 and 236 ns in Chromium.

## How big

The core with the validator and nothing else, less the same program with empty classes. `.js`, `.wasm` and metadata, each with Brotli 11:

| | `-O3` | `-Oz` |
|---|---:|---:|
| The core with its interpreter | 28.2 KB | 26.5 KB |
| The browser's engine beside it | 38.6 KB | 36.4 KB |

The JavaScript is 4.7 KB of the 10.

Taking the interpreter out would not pay. Interpreter, compiler and validator are about 40 of 75 KB of the core's machine code (x64). By that share some 14 KB with Brotli would go, and with them the fallback. This is an estimate, not a build.

## What works and what does not

The trial ran the official tests of WebAssembly 3.0. Each module that it takes went to the browser, the others to the interpreter.

| | Right | Traps with other words | Wrong | Left out by the runner |
|---|---:|---:|---:|---:|
| Chromium, 255 files | 60,151 | 3,705 | 81 | 1,281 |
| `jsc`, 260 files | 60,317 | 3,691 | 85 | 1,284 |

The wrong ones, by cause:

- **Nearly all: a memory that several modules share.** An interpreted module cannot reach a memory in the browser, and most of the rest fails because that module is missing.
- **Two files about types that are equal but not the same.** The glue names types too simply.
- **One: an exception that crosses from one module to another.** It arrives as the end of the call.
- **Four only in `jsc`**, which gives another object each time where the standard wants the same one. Chromium has the two of them right that ran there.

Five files are missing in Chromium. They read through a null reference, V8 waits for a signal of the system there, and this container does not give it. A page without any code of ours crashes the same way.

A comparison of 29 things that a game does gave the same lines as the interpreter, in Chromium, in `jsc` with 1 MB for all calls, and in a WebKitGTK page.

| Question | Answer |
|---|---|
| Calls in and out | Work with the four number types. A function that takes or gives a vector or a reference sends the module to the interpreter. The glue is WebAssembly, so a call makes no JavaScript number and no `BigInt`. |
| Exceptions of C# | Go through the module and come out as they went in. The module cannot catch them, also with `catch_all`. |
| Memory for C# | Another memory than Unity's, so it is **copied**. A view is not possible: C# compiled by il2cpp reads one memory only. `ReadInt` copies too, so read a whole struct at once. |
| Endless loops | **The counter stops them.** `Limits.Fuel` works, `Call.Spend` too. The count is near that of the interpreter and not equal: small functions are free, and a loop pays for its round at once. |
| Deep recursion | A trap, as before. The browser finds the end of the stack inside the module. Before C# runs below a deep module, the glue asks for 128 KB of stack. Without that look a C# function was cut off in its middle, once in each round. With it none was, in 36,000 calls in Chromium and 51,000 in `jsc`. |
| Limit of memory | `memory.grow` in the module compares with a number that C# sets. Objects of the module (GC) have no limit but the browser's. |
| Wrong modules | The core's validator runs first, then the browser's own. |
| WASI | The class `Wasi` works unchanged: arguments, environment, clock, random, streams, exit. [The plugin](../../plugins/wasi/README.md) was not tried. It reads the memory of the program, so its own module needs the link that is missing. |
| Components, joined modules | Not yet: they share memories. |
| Pausing a call (`Begin`, `RunFor`) | Not in the trial. Possible, see below. |
| Saved states | Not in the trial. Memory and globals can be read when the rewriting exports them. A table holds functions, so it would need a list of their numbers. A paused call cannot be saved at all. |
| Exported globals and tables | C# sees its own copy, which goes stale. Globals need a short way through JavaScript. |
| Reports of traps | The kind and the text are there. `Calls`, the functions on the way, are not. |

The rewriting takes 2,130 of the 2,478 valid modules in the official tests, and V8 finds each result valid. It leaves 165 that import a memory, 124 whose memory has 64 bits, small pages or threads, and 59 with several memories.

### A limit that nobody expects: 124 memories

Chromium gave a page 124 memories on this machine, whatever their size, and then no more. Each keeps a large range of addresses free. `jsc` gave 5,000. A game with one module for each enemy reaches that limit. The interpreter has no such limit. A phone may give fewer, which was not measured.

An instance that C# forgets gives its memory back only when both collectors ran. A `Dispose` is needed.

### Endless loops: why a counter and no worker

A browser cannot stop a module from outside. Two ways were weighed:

- **A counter in the module.** Costs about 40% of the speed, works everywhere, and leaves the calls as they are. This is what the trial does.
- **A worker**, which the page can end. The module then runs on another thread, and a call of C# has to wait for Unity's thread. Waiting needs `SharedArrayBuffer`, so the page needs the headers COOP and COEP, and whoever hosts the game has to send them. Calls would become messages. It also loses the state of the module when it ends it. Not tried.

### Pausing

- **JSPI** (JavaScript Promise Integration) lets a call wait. The place is there: when the counter runs out, the module could call a function that waits for the next frame, in place of a trap. A small page showed it in Chromium: 100 endless loops beside each other and 61 frames a second. One pause took about 10 µs, and 5,000 calls could be paused at once. It needs its own registers for each call. It works only when no C# function stands between, as for compiled functions now.
- **Asyncify** rewrites the whole module, so that each function can leave and come back. It runs in all browsers, and the module gets bigger and slower. Not tried.
- **Not at all** is a good first version: a game that wants to pause takes the interpreter for that module.

## Which browsers

Read on 2026-12-26. The first stable version that has it:

| | Chrome | Firefox | Safari |
|---|---:|---:|---:|
| What the glue needs | any that runs Unity 6 | the same | the same |
| Exceptions, `exnref` | 137 | 131 | 18.4 |
| Garbage collection | 119 | 120 | 18.2 |
| Tail calls | 112 | 121 | 18.2 |
| Memories with 64 bits | 133 | 134 | 27.3 |
| Relaxed SIMD | 114 | 145 | 27.3 |
| [JSPI](https://raw.githubusercontent.com/mdn/browser-compat-data/main/webassembly/api/Suspending.json) | 137 | 153 | 27.0 |

Sources: [webassembly.org](https://webassembly.org/features/), [MDN's tables](https://raw.githubusercontent.com/mdn/browser-compat-data/main/webassembly/api/Suspending.json), and the notes of [Firefox 153](https://developer.mozilla.org/en-US/docs/Mozilla/Firefox/Releases/153), [Safari 27](https://developer.apple.com/documentation/safari-release-notes/safari-27-release-notes.md) and [Safari 27.3](https://developer.apple.com/documentation/safari-release-notes/safari-27_3-release-notes.md).

`Use` does not look at versions. It asks the browser to read the module, and says `false` when it refuses. So an old browser is slower and not broken.

Known places where it does not work:

- **Chrome reads at most 8 MB at once on the page's thread**, 4 KB before version 115. A bigger module goes to the interpreter, or needs a way that waits. The number of the version comes from [Chromium's source](https://raw.githubusercontent.com/chromium/chromium/main/third_party/blink/renderer/bindings/core/v8/v8_initializer.cc) and its dates.
- **WeChat mini games** take WebAssembly [only from a file in the package](https://developers.weixin.qq.com/minigame/dev/guide/performance/perf-webassembly.html), so no downloaded module.
- **Lockdown Mode** of Apple [turns WebAssembly off](https://bugs.webkit.org/show_bug.cgi?id=273824). Unity's game does not start there either.

## Headers of the page

A page with a Content Security Policy for scripts needs `'wasm-unsafe-eval'` to compile WebAssembly: Chrome 97, Firefox 102, Safari 16 ([MDN](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Content-Security-Policy)). Unity's own `.wasm` needs the same word. Chromium was asked for this page:

| Policy | A module from bytes | A `.wasm` file, as Unity loads it |
|---|---|---|
| none, or one without a word about scripts | works | works |
| `script-src 'self' 'unsafe-inline'` | refused | refused |
| the same with `'wasm-unsafe-eval'` | works | works |

So a page that can start the game can run modules, and no new header is needed. The address that modules come from has to stand in `connect-src`, as for any download.

## How a game chooses

Per module, in code. A setting for the whole project would be wrong, because the answer depends on the module:

| The module | Take |
|---|---|
| is known when the game is built | [tools/to-csharp](../../tools/to-csharp/README.md): 7 times, on all platforms, starts fast |
| comes later and calculates much: JavaScript, Lua, paths, a simulation | the browser |
| is small and mostly calls C# | the interpreter |
| pauses, is saved, shares a memory, or stands in hundreds of instances | the interpreter |

On other platforms `Browser.Use` would say `false`, so one line serves all builds.

## What to build, in this order

1. **The seam in the core.** `Memory` gets a second place to be, behind a define that is on for WebGL only. Other platforms pay nothing. The trial patches a copy of the core with some 10 places.
2. **`Browser.cs` and `browser.jslib` in the Unity package**, with `Dispose`, exported globals, and the store's count of memory.
3. **The tests of this page in `test/il2cpp.sh web`**, with the official tests and the comparison.
4. **The counter before the download.** A tool can write it when the module is made. A game then saves the 20 ms, and the signature covers the result. The browser must still never run a file without a counter.
5. **Later, when somebody asks:** pausing with JSPI, and a memory that two modules share. Both modules have to be in the browser then.

Before a release somebody has to run it in Safari on an iPhone, in Firefox, in Chrome on an Android phone, and as a build of the Unity editor.

**What speaks against it:** a second engine to test for each change of the core, behaviour that depends on the player's browser, and faults of engines that nobody here can repair. A game that needs none of the speed should leave it off.

Nobody seems to offer this for Unity yet. [An article](https://zenn.dev/ruccho/articles/261136f7bdb003) shows how to call a second module from a `.jslib`, without limits and with copied memory.

## Run it

The scripts of the trial are in the history: commit 8e8bbe6e2, folder `docs/research/2026-12-26-the-browsers-engine`. They patch a copy of the core as it was then. What became of them: `test/Browser` and `bench/browser.sh`. Only [the pause with JSPI](2026-12-26-the-browsers-engine/pause.mjs) is still there, because nothing of it was built.

| Script | Shows |
|---|---|
| `run.sh chromium compare` | the 29 comparisons; `edge`: the end of the stack; `costs`: single steps |
| `speed.sh chromium` | the table of speeds, also with `jsc` |
| `spec.sh` | the official tests |
| `size.sh` | the bytes |
| `rewrite.mjs FOLDER` | which modules the counter fits, without a browser |
| `pause.mjs` | a pause with JSPI |

The official tests, the comparison and the bytes were taken again after the core of the evening was merged. The tests gave the same numbers, the bytes were within 100. The table of speeds is from before that merge.

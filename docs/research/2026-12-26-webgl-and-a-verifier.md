# The engine in a browser, and a finished program on two devices

Measured on 2026-12-26 with the core at 5aba37243. Browser: Unity 6000.6.7f1, WebGL, IL2CPP for speed, stripping High, no threads. Chrome 159 without a window and Safari 27.2 on a Mac (M2 Pro), Safari 27.2 on an iPad Pro 11" (M5). Devices: the iPad and a Moto G Play 2024, Unity 6000.3.27f2, stripping High.

**1. With Unity's default setting for WebGL the core does not keep a module inside of its memory.** Reads and writes outside of it go through. One attribute repairs it.

**2. The verifier gives the same 764 answers as V8, byte for byte, on both devices, with every part and with *Small*.**

## 1. In a browser

### The memory is not guarded

`Memory` leaves the check of the standard to the check of .NET for arrays ([how-it-works.md](../how-it-works.md)). Unity builds WebGL with *Enable Exceptions: Explicitly Thrown Exceptions Only* unless the game changes it, and then il2cpp writes no such check. [Small.cs](scripts/web/Small.cs) shows it without the engine:

| | default | *Full Without Stacktrace* |
|---|---|---|
| `a[4] = 77` on an `int[4]` | **no exception** | `IndexOutOfRangeException` |
| `a[7]` | **0** | `IndexOutOfRangeException` |
| The length of a text that is null | **0** | `NullReferenceException` |
| `throw` in C# | caught | caught |

The official tests in Chrome:

| Wrong of 64,450 | default | *Full Without Stacktrace* | default, and the core asks for the check |
|---|---:|---:|---:|
| Interpreted, in one go and in slices | **278** | 8 | 8 |
| Compiled to C# | **451** | 8 | 8 |
| of these, writes outside of the memory that went through | **97 / 145** | 0 | 0 |
| WASI 0.1, of 764 | **2** | 0 | 0 |

The 8 are the signalling NaN of [phones.md](2026-12-26-phones.md), the same as on the iPad. So "it is never a write outside of an array of .NET" in how-it-works.md does not hold for such a build: a module changes objects of the game that lie behind its memory.

**What repairs it.** In a copy I put `[Il2CppSetOption(Option.ArrayBoundsChecks, true)]` on every class of the core. The attribute is in `Compiled.cs` already, but only with `WASM_COMPILED`. With it all results are those of the full setting. It costs 2 KB in the trial's file of 15.4 MB, and it is faster than the full setting. Tried with this one editor. Not looked at: whether `plugins/` or a game's own functions rely on such exceptions too. The alternative is a build that stops with an error when the setting is the default.

### Right or wrong

With the attribute, and the same with *Full Without Stacktrace* where a browser had both.

| Part | Chrome | Safari's engine, Mac | iPad |
|---|---|---|---|
| spec, spec-slices | 8 wrong | 8 wrong | 8 wrong, in Safari too |
| spec-compiled | 8 wrong | **the page ends**, see below | **the page ends**, in Safari |
| wasi-0.1 | right | right | right, in Safari too |
| components | right | right | waits |
| wasi-0.2-and-0.3, config-values-log | right | right | right |
| http-rules | 2 wrong, about the test | 2 wrong, the same | 2 wrong, the same |
| use | 1 wrong, and 2 of 10 pieces end the page | the same 1; the 2 were left out | the same 1; the 2 were left out |
| first-start, second-start, events, frames, speed | right | right | right |
| samples Orbit and Event | right: the cube flies, bought for 400 coins | right | waits |

"Safari's engine, Mac": the specification tests and the samples ran in Safari, and all but the samples in Apple's web view without a visible window, because the Mac was locked. "iPad" is the page in Apple's web view in an app of its own, [Web.swift](scripts/web/Web.swift), because of the speed below. Left out: `files`, `network` and the two parts on a thread, for a browser has none of that.

- **http-rules:** `Thread.Sleep` returns at once in a browser (200 ms took 0), so the test never waits.
- **The memory of a page is freed only between two frames.** What one frame makes stays until its end, and Unity's page ends at 2 GB with `OOM`. "damaged and endless" as a whole, and `signatures` and `loader` of `use`, make more than that in one frame. With a frame for each case the first is right; the other two were not split further. The wrong line of `use` is the same: 200 instances of QuickJS, opened and dropped in one frame, stay as 586 MB. A game that opens many instances should do so over several frames.
- **Safari's stack is smaller.** In `spec-compiled`, within the default `NativeStack` of 512 KB, the page ends with `RangeError: Maximum call stack size exceeded`, on the Mac and on the iPad. C# cannot catch it. It is `call_indirect.wast:585`, a function that calls itself through a table without end. The same without a table, `call.wast`, goes well, and Chrome gives "call stack exhausted" for both. So in Safari a module that was compiled to C# can end the page. A smaller `NativeStack` for WebGL would leave room; how small was not measured.

| The last step that went well | Chrome | Safari, Mac | iPad, Safari over http |
|---|---:|---:|---:|
| Calls into C# and back, `Nesting` allows 250 | 1,033 | 2,943 | waits |
| Bytes for compiled functions, `NativeStack` allows 524,288 | 1.5 million | 17.8 million | **not even 524,288** |

### Speed

ms. Chrome and the Mac's web view: the middle of three runs. The iPad: one run. The clock of Safari's engine has steps of 1 ms. The app is the table of phones.md.

| | Chrome, default | with the attribute | *Full* | Mac, web view, attribute | iPad, web view, attribute | iPad, app |
|---|---:|---:|---:|---:|---:|---:|
| Loop of 1,000,000 | 8.4 | 9.0 | 10.3 | 10 | 8 | 6.8 |
| `fib(22)` | 1.0 | 1.1 | 1.1 | 1 | 1 | 0.67 |
| C: loop | 25.6 | 27.1 | 31.3 | 31 | 16 | 10.7 |
| C: fib / sieve | 2.4 / 13.8 | 2.6 / 14.3 | 2.9 / 16.2 | 3 / 16 | 1 / 8 | 0.97 / 5.3 |
| C: planets / matrix / checksum | 4.9 / 7.1 / 5.9 | 5.2 / 8.2 / 6.6 | 5.9 / 9.3 / 7.6 | 6 / 9 / 7 | 3 / 5 / 3 | 2.5 / 4.4 / 2.7 |
| C: sort / particles | 3.8 / 4.2 | 4.2 / 4.5 | 4.4 / 5.1 | 4 / 5 | 2 / 3 | 1.7 / 2.5 |
| QuickJS starts | 9.7 | 10.3 | 10.9 | 10 | 6 | 6.8 |
| JS `fib(20)` | 27.5 | 30.7 | 33.8 | 35 | 23 | 15.9 |
| JS, 20,000 objects | 156 | 174 | 189 | 198 | 131 | 94 |
| JS: entities / vectors / particles / path | 6.5 / 5.5 / 3.7 / 6.1 | 7.3 / 6.3 / 4.1 / 6.5 | 7.8 / 6.8 / 4.4 / 7.0 | 8 / 7 / 4 / 8 | 5 / 4 / 3 / 4 | 3.8 / 3.4 / 2.1 / 3.5 |
| JS: events / inventory / results | 11.1 / 4.8 / 4.9 | 11.5 / 5.1 / 5.4 | 12.3 / 5.5 / 5.7 | 13 / 6 / 6 | 7 / 3 / 4 | 5.1 / 2.7 / 2.9 |
| JS: behaviour / parse | 1.6 / 6.7 | 1.8 / 7.1 | 1.8 / 7.4 | 2 / 8 | 1 / 5 | 1.0 / 4.0 |

**On the iPad the page needs about 1.2 to 1.5 times what the app needs.** Against the default, the attribute costs up to a sixth, *Full* up to a third.

**Safari is 10 to 50 times slower on a page from a plain `http` address in the network.** It turns its compiler off there. A page with nothing but `fib(30)` in WebAssembly takes 51 ms on the iPad and 1 from its own address, on the Mac 80 and 2. The trial's loop took 215 ms that way. Apple's header `WKWebpagePreferences.h` describes the mode. So test on a device over https, or the numbers say nothing. That https is fast was not measured here.

QuickJS from its file to the first script in Chrome: 18.4 ms the first time, 5.2 from the saved start.

**Garbage** in `Update`, 600 frames, twice each: 54 and 61 bytes a frame with an event in Chrome, 61 and 61 in the Mac's web view, 0 and 0 without an event in both. That is with `frames` as the only part of the page. After all other parts the same counter says 0 with an event too, on the iPad as well. Probably new objects then fill old pages of the heap, which it does not see. `Update` took 0.0 ms in the middle and at most 1. The frames came every 17 ms in Chrome and on the iPad.

### Size

What a game with the sample Orbit has more than an empty one, in KB of 1,024 bytes. Its `.wasm` and `.data` files, as they are and with Brotli 11.

| | Full | with Brotli | *Small* | with Brotli |
|---|---:|---:|---:|---:|
| Default exceptions | 618 + 157 | 143 + 41 | | |
| *Full Without Stacktrace* | 624 + 157 | 158 + 41 | 114 + 32 | 30 + 9 |
| the same, il2cpp for size | 573 + 152 | 144 + 45 | 112 + 32 | 25 + 10 |

*Full Without Stacktrace* itself costs an empty game 72 KB, 16 with Brotli.

## 2. A finished program

`aprv.wasm` of apple-purchase-receipt-verifier, 3 MB of Rust and OpenSSL, in an app with the class `Verifier` of `test/Verifier/Program.cs` ([VerifyApp.cs](scripts/web/VerifyApp.cs)). "Every part" has `WASM_SIGNATURES` and `WASM_COMPONENTS` too.

**All 764 answers are the same as V8's, in all four builds. 168 purchases verified, no trap.** `tools/wasm-trap-host.mjs calls --reference` compared them, and it noticed one answer that I changed on purpose.

| ms, the first start | iPad, every part | iPad, *Small* | Moto, every part | Moto, *Small* |
|---|---:|---:|---:|---:|
| Read the module | 30 | 27 | 89 | 77 |
| New instance / its first function | 1.7 / 43 | 1.5 / 42 | 11 / 415 | 9 / 418 |
| **Receipt `sandbox-g5`,** 7,556 bytes, first / then | 17 / **15.8** | 16 / **14.6** | 164 / **156** | 164 / **157** |
| **Signed transaction,** 2,357 bytes, first / then | 62 / **57** | 58 / **53** | 612 / **574** | 603 / **562** |
| All 764 calls, s | 13.0 | 12.0 | 125.9 | 125.7 |
| The longest call, a receipt of the largest size allowed | 580 | 572 | 5,816 | 6,161 |

"Then" is the median of 30. There were four starts of each build on the iPad and three on the Moto. The receipt and the transaction differ by less than 2% between them, the rest by less than 7%, but for the Moto's 1 to 2 ms in a new instance. On the Moto a transaction takes half a second, so a game does it on another thread or in slices.

| Memory, MB | iPad, every part | iPad, *Small* | Moto, every part | Moto, *Small* |
|---|---:|---:|---:|---:|
| The module, in C# | 3.9 | 3.9 | 4.1 | 3.9 |
| One instance after a receipt, as the core counts it | 5.4 | 5.4 | 5.4 | 5.4 |
| 86 instances at once and all answers, in C# | 660 | 718 | 663 | 721 |
| the same, the whole app | | | 922 | 1,000 |

*Small* needs more there because it has no `WASM_PIECES`: a memory is there as a whole. 76 MB of the C# are the calls themselves.

## What waits

The iPad is locked and nobody is near it: components, spec-compiled in the web view, the two parts stack, *Full Without Stacktrace* as a whole, and the samples.

[MacWeb.swift](scripts/web/MacWeb.swift) is the web view on a Mac that needs no open screen. [WebBuild.cs](scripts/web/WebBuild.cs) builds the trial, [serve.py](scripts/web/serve.py) serves it and keeps what the pages say. The trial's copy for the browser runs what a test does on a thread at once, and gives each heavy case a frame.

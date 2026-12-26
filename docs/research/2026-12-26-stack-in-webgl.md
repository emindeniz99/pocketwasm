# The stack in a browser, and limits that hold there

Measured on 2026-12-26 with Unity 6000.0.85f1's il2cpp and emscripten, `-O3`. Browsers: Chromium 159, and JavaScriptCore of WebKitGTK 2.52.6, the engine of Safari, as a program (`jsc`) and in a page of its MiniBrowser. No Mac and no iPhone was here.

**In WebGL `Limits.Nesting` is 100 now and `Limits.NativeStack` 256 KB, in place of 250 and 512 KB, and a compiled call pays for what a browser takes. With them no page ends, also with the 1 MB that the main thread of an iPhone has.**

## Why the page ended

A browser keeps the frames of WebAssembly on a stack of its own. At its end it throws a `RangeError`, which C# never sees, and Unity's page ends. Three things take more there than on a phone's processor:

- **Each variable of a frame has its own place**, 16 bytes in Safari, until the engine optimizes the function. So a function with 60 parameters takes 1.8 KB, where clang on x64 takes 0.5.
- **A `try` in C# goes through JavaScript**, unless the game uses WebAssembly's own exceptions. Each way from C# into a module and back has one.
- **A call through a table goes through a function that finds the target.** Nobody paid for its frame. In `call_indirect.wast:585` a function calls itself that way without end: 128 bytes paid, some 390 taken.

Safari allows 5 MB, but never more than the thread has. The iPad gave out where `jsc` does with `ulimit -s 1024`.

## How deep it goes

The number of turns before the page ends, with no limit in the way. "js": exceptions through JavaScript, the usual build of Unity 6000.0. "wasm": exceptions of WebAssembly itself (*Target WebAssembly 2023*).

| Way | 1 MB, js | 8 MB, js | Chromium, js | 1 MB, wasm | 8 MB, wasm | Chromium, wasm |
|---|---:|---:|---:|---:|---:|---:|
| A module and C# in turns | 456 | 3,392 | 464 | 880 | 6,528 | 1,520 |
| The same, and C# catches and throws again | 352 | 2,016 | 308 | 1,248 | 5,568 | 1,584 |
| Lua's `pcall` with Emscripten | 316 | 2,016 | 360 | 760 | 4,736 | 1,136 |
| A script of JZ and the game | **252** | 1,600 | **304** | 568 | 3,456 | 928 |
| Compiled function, C# and back | **204** | 1,520 | **284** | 260 | 2,016 | 632 |
| Compiled and interpreted in turns | 416 | 3,328 | 560 | 504 | 4,032 | 1,264 |
| Compiled function with 60 parameters | 496 | 18,688 | 992 | 496 | 18,688 | 992 |

250 turns were allowed. That was more than there is for one way, and leaves nothing for the game's own calls for the others.

The page of WebKitGTK agrees with `jsc`: compiled and interpreted in turns, 300 hold and 440 end the page with 1 MB, and with 8 MB 1,000 hold and 4,000 do not.

## What changed

| | was | in WebGL |
|---|---:|---:|
| `Limits.Nesting` | 250 | 100 |
| `Limits.NativeStack` | 512 KB | 256 KB |
| A change between compiled and interpreted code or C# pays | 416 bytes | 832 |
| A call through a table pays for the function that finds the target | 0 | 256 |
| A parameter pays, beside its variable | 0 | 16 |

Other platforms keep their numbers. The last three are constants of `Compiled.cs` with `UNITY_WEBGL`, so a file that `tools/to-csharp` writes is the same for all.

The largest `NativeStack` that stops a compiled recursion before the page ends:

| | 1 MB, before | 1 MB, now | Chromium, before | Chromium, now |
|---|---:|---:|---:|---:|
| the worst of 13 shapes | 440 KB | **712 KB** | 624 KB | **912 KB** |

So the limit of 256 KB leaves a factor of 2.8 on an iPhone. 100 turns of the widest way take 355 KB beside it. The rest, some 190 KB, is for Unity and the game.

## Tried

- All official tests of 3.0 with their modules as C#, 4,814 functions: 64,201 right in `jsc` with 1 MB, in a WebKit page with 1 MB and in Chromium. Before, the first two ended at `call_indirect.wast:585`.
- 23 ways to go deep, at the usual limits: all hold on 768 KB. On 512 KB two do not, *two stores in turns* and *a script of JZ*.
- The same built with `-O1`, on 1 MB: all hold.
- QuickJS as C#: endless recursion, `map` in `map`, `toString` in `toString`, `JSON` 20,000 deep. All end in a trap.

`test/il2cpp.sh web` repeats the first two for Chromium, and for 1 MB when `jsc` is there.

## The price

- **A script in compiled QuickJS calls itself 148 times deep, and 300 with 512 KB.** Interpreted it is 2,300 deep and takes nothing of this stack.
- Lua allows 200 `pcall` inside each other, and here 100 are the end.
- A game that knows its players' browsers can set more: `new Limits { Nesting = 250, NativeStack = 1 << 19 }`. Chromium and Safari on a Mac held that.

## What this does not show

- An iPhone. Its main thread has 1 MB by Apple's documentation, and the results fit what the iPad did.
- How much Unity's own calls take below a game's `Update`. In a click on a button there are more than in `Update`.
- Firefox, and a build with `-O0`.
- Two stores count for themselves. Three that call each other in turns at 100 each can still end the page.

# A module may not end the page

2026-12-27. Unity 6000.0.85f1's il2cpp and emscripten, `-O3`, exceptions through JavaScript, without il2cpp's checks of arrays except those that the core asks for. WebKitGTK 2.52.6, as a page in its MiniBrowser and as the program `jsc`, both with 1 MB for all calls, and Chromium 159. No iPhone, no iPad and no Unity editor was here.

[On an iPad](2026-12-27-on-an-ipad.md) two tests went wrong in Apple's web view: the official tests of compiled modules ended the page with "Maximum call stack size exceeded", and the test of components that want too much took 2 GB and did not end in 6 minutes.

**1. The stack was repaired before that evening, and the iPad had the core from before.** Its page was built from 5aba37243, of 13:28 on the 26th. The limits for WebGL came at 17:07 with 0d613d084.

**2. Most of the 2 GB were the test's own. But looking for them showed that a module could do the same, on purpose, with the usual limits.** That is repaired.

## The stack

| Official tests of 3.0, their modules as C# | 5aba37243, as on the iPad | 9f7f9b92f |
|---|---|---|
| `jsc`, 1 MB | the page ends | 64,201 right, 0 failed |
| a page in WebKitGTK, 1 MB | the page ends | 64,201 right, 0 failed |

- **How much a page has:** Safari gives calls 5 MB, but never more than the thread has, and the main thread of an iPhone has 1 MB by Apple's documentation. The iPad gave out where both do here with 1 MB ([the measurements](2026-12-26-stack-in-webgl.md)).
- **What the limits have to be:** `Nesting` 100 and `NativeStack` 256 KB, as they are now in WebGL.
- **Who sets them:** the core, when it is compiled for WebGL. The page of settings has nothing to ask.

With the old limits, `NativeStack` 512 KB and what a compiled call paid then, the new test ends the page in both. With 512 KB alone it does not: that calls pay for what a browser takes helps more than the smaller limit.

## Where the 2 GB come from

A browser lets nobody look at the variables of running WebAssembly. So Unity's collector works between two frames only, and what C# throws away in a frame stays until its end. The trial ran all 42 bombs in one frame. In `jsc`:

| In one frame | MB |
|---|---:|
| all | 2,249 |
| of these the test, which built its files by copying them again and again: "types in each other" alone 1,225 | some 1,600 |
| the core with the 42 files, 132 at most for one | some 620 |

Nothing of it is lost. The test builds its files with fewer copies now and leaves 1,026 MB, and the trial takes eight frames for it, with 444 MB at most in one.

## What a module could do

A module with an endless loop is stopped by its steps, 10 billion without another number, or 500 million in the component for Unity. What it makes C# throw away on the way counted nowhere, for on other platforms the collector takes it. Measured in `jsc`, with 5 million steps each:

| In a loop without end | Bytes that stay, for a step |
|---|---:|
| a table grows by 1 | 18.3 |
| C# reads 2 MB, over the edges of the pieces of a memory | 15.6 |
| a function of the game makes a short text | 14.0 |
| C# reads a text of 60 KB | 9.8 |
| C# reads a text of 8 bytes | 9.1 |
| an exception is thrown and caught | 8.0 |
| a stack is made and ended | 0.6 |
| objects of the module, large arrays, calls that make nothing | 0 to 0.3 |

At 10 bytes a step 2 GB are full after 200 million steps. With the usual limits and long texts the page had 1.6 GB after one second, 3.5 after two, and its most, 4 GB in this build, after three. Then the module did not end: 90 seconds later it still ran. The iPad showed the same: its page had 2 GB and did not come to an end.

A plugin in Kotlin or Dart does not do this by itself: its objects lie in one array of the core, which has a collector of its own.

## The repair

`src/PocketWasm/Garbage.cs`, for WebGL only. When C# calls into a module, the store remembers what C# uses. Before each function of C#, and wherever the main loop drops something (exceptions, tables, stacks, a memory without pieces), it looks again. **More than 256 MB beside what the store counts ends the call in a `Limit`.** A paused call begins anew with each part, for between them the collector had its time.

- It looks at the real number of `GC.GetTotalMemory`, so the garbage of the game's own functions is in it.
- **The price:** the look takes 1 to 7 ns. A call of a function of C# takes 42 ns in `jsc` and 54 in Chromium, before and after. One that reads a short text takes 175 in `jsc`, before 165, and 182 in Chromium, before and after. The best of three.
- Other platforms have two empty methods and no call of them.

At the usual limits one call takes a page some 512 MB: 256 that the store counts, and 256 of garbage. What one function of C# takes at once comes on top.

## Tried

`test/Page/run.sh`, also part of `test/il2cpp.sh web`, in a page of WebKitGTK, in `jsc` and in Chromium:

- 16 cases, each in a page of its own. Ten modules that never end, in one of which the game catches the error and goes on, and two in the browser's own engine. Four that have to work: 255 MB of memory that are written, 400 MB that the game takes between two calls and between two parts of a paused one, and a memory that grows 4,000 times.
- With `WASM_NO_PIECES`, where such a memory is garbage, and with `WASM_SWITCHING`, in `jsc` only.
- The four official files that go too deep, as C#.
- Faults planted in a copy: the places where the core looks, what the store counts, the parts of a paused call, and the old limits. All were noticed but one: a look that another one covers, which is gone now.

## Found on the way: il2cpp cuts one side of a choice

The trial app then failed at another place, only as IL2CPP: components with texts of 16 bits gave C# wrong letters above U+00FF. The reason was one expression, with `one` a `byte`:

```csharp
(char)(isHigh ? one << 8 : one)    // 0x4E00 on .NET, 0 with the il2cpp of Unity 6000.0.85f1
```

Both sides are an `int` in C#. il2cpp takes the type of the plain `byte` for the common variable, `uint8_t`, and cuts the other side to it. Calculate in an `int` first, and choose with an `if`. The code with the fault is gone since. A search in the C++ of the whole trial app, 34 files with the core, the components and the plugins, finds no other place, and it does find the known one in a small program.

## What stays open

- **The iPad with the newest core.** These two parts have to run there again. The trial has the smaller bombs now.
- **Several calls in one frame.** Each has its own 256 MB, and the core does not know where a frame ends. A game that calls eight hostile modules in one frame can still fill a page. So can the game itself.
- How much an iPhone allows a page. The iPad allowed 2 GB.

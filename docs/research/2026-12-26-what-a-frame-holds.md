# What may a module do in a frame on a cheap phone?

Measured on 2026-12-26 on a Moto G Play 2024 (Android 14, 28 °C, never throttled) with the core at 56ade0b04, Unity 6000.3.27f2, IL2CPP Release, stripping High, ARM64. The modules are those of [samples/ready](../../samples/ready), [samples/sqlite](../../samples/sqlite), [tools/lower](../../tools/lower/README.md) and [tools/started](../../tools/started/README.md). The iPad was locked: [what waits for it](#the-ipad).

**Physics with 21 bodies, a window that changes, a line of text or five lookups in SQLite each fit into a frame of 16.7 ms, one or two of them at a time. The first call of most does not: with Rapier, Yoga, HarfBuzz and QuickJS it takes 11 to 51 ms, so make it while the game loads. A Kotlin module that tools/lower translated stops for up to 35 ms with 1,000 objects that stay, and 143 ms with 10,000. Ten changed lines halve that for the small one.**

All of [unity/Trial](../../unity/Trial) is right on the phone at this commit: 22 of 22 parts, among them the converter with async (85 tests of the side of C#, 84 programs), WASI 0.3 from a server (20 of 20 lines), the cookies, and the events, whose 16 pictures are whole.

## Once in a frame

For the pages: this is what a game feels. Each line ran alone for 600 frames on the main thread at 60 frames in a second, two rounds.

| ms, once in a frame | usual | 95 of 100 below | the first call |
|---|---:|---:|---:|
| Rapier, 21 bodies: a step, and all places | 4.6 | 7.6 | 24 to 38 |
| Rapier, 51 bodies | 4.9 | 7.9 | 37 to 40 |
| Rapier, 101 bodies, until they lie still | | 12.6 | 47 to 51 |
| Yoga, a window of 101 parts, one changed | 4.1 | 4.3 | 20 to 21 |
| HarfBuzz, a new line of 40 letters | 2.0 | 2.1 | 15 |
| SQLite in memory, 5 lookups by number | 0.7 | 1.4 | 1.0 |
| SQLite in memory, one row changed by itself | 1.3 | 2.1 | 1.7 |
| QuickJS, a function over 100 objects, called by its text | 6.3 | 7.2 | 11 |
| Kotlin, 100 of 1,000 monsters move, own collector | 4.9 | 6.3 | 4 to 12 |
| the same, translated by tools/lower | 6.0 | 7.5 | 8, **later up to 51** |

**The same work takes about twice as long once in a frame as in a loop without a rest,** 4.9 ms and not 2.1 for Kotlin. Between two frames the phone rests, and its clock goes down. The tables below come from such loops on a thread of their own, so double them for a frame. That holds for other pages with numbers of a loop too.

## Ready programs

Three rounds, which agree to some percent. "Linux" is what the pages say today.

| ms | Moto | Linux |
|---|---:|---:|
| **SQLite from npm:** read and check the module | 33 | 18 |
| open | 15.5 | 3.2 |
| 10,000 rows in one transaction | 496 | 169 |
| 1,000 lookups by number | 53 | 14.7 |
| a count over 10,000 rows with a rule | 16 | |
| the 20 strongest, by an index | 0.95 | |
| save 410 KB, open them again with a lookup | 1.4, 24 | 0.9, 8.5 for 262 KB |
| **SQLite in a file:** open a new one | 32 | |
| 10,000 rows in one transaction | 512 | |
| 1,000 lookups by number | 54 | |
| one new row by itself, one changed by itself | 1.1, 1.3; longest 8.2 | |
| close, open again with a lookup | 3.3, 32 | |
| **HarfBuzz:** read, begin with a font of 757 KB | 14, 8 | 5 |
| a word of 5 letters, a line of 40, one of 40 in Arabic, 200 letters | 0.16, 0.74, 1.2, 3.4 | |
| **Yoga:** read, begin | 3.0, 4.6 | 1 |
| 101 parts: another width, one part changed | 5.8, 1.7 | |
| 401 parts: the same | 24, 6.5 | |
| **Rapier:** read | 84 | 25 |
| a step with 21 bodies, falling and later | 2.6, 3.1 | 0.5 |
| with 51 | 3.4, 3.2 | |
| with 101 | 7.3, 4.9 | |
| with 201 | 24, 16 | |

- **The phone is 3 to 6 times slower than the machine of the pages.**
- **A database in a file costs nothing more here than one in memory,** except 0.7 ms for each change that stands alone. So `OpenFile` is the better choice for all but tiny ones: nothing has to be saved.
- **Rapier's bodies stand at the same bits on the Moto and on .NET on an M2,** with 21, 51, 101 and 201 bodies after 300 steps. The 24 checks of samples/ready and the 51 of samples/sqlite are right on the phone.
- C# holds for the open database 4.5 MB, for HarfBuzz with its font 2.9, for Rapier's first world 5.1.

## Kotlin: the core's own collector, and tools/lower

[game.kt](scripts/frame/game.kt): monsters that stay, and four small objects in each frame for each one that moves. Both give the same results.

| | own collector | translated |
|---|---:|---:|
| Read and check the module, ms | 5.1 | 3.1 |
| Start, ms | 6.9 | 6.8 |
| A call of `add`, µs | 0.34 | 0.49 |
| A frame, 1,000 monsters, 100 move, ms | 2.1 | 3.1 |
| **The longest pause, 1,000 monsters, ms** | **0.69** | **35** |
| A frame, 10,000 monsters, 100 move, ms | 18 | 26 |
| **The longest pause, 10,000 monsters, ms** | **7.7** | **143** |
| 20,000 words counted and sorted, ms | 544 | 816 |
| What the store counts, 1,000 monsters | 0.8 MB | 37 MB, most of it untouched |

- Translated is 1.5 times as slow on the phone, not 1.3. Reading is faster, for the file asks for less.
- These are the longest of five rounds; the usual collection takes 0.5 and 4.2 ms.
- **On the phone the tool itself needs 0.8 s for 119 KB and 1.3 s for 194 KB,** and makes the same file as in Node.

### Why it stops so long, and a trial

The collector of `runtime.wat` visits each cell of each page after about 1 MB of new objects, in interpreted WebAssembly, with two calls for a cell. Most pages have nothing alive in them. [sweep.patch](scripts/frame/sweep.patch) looks at the 256 bytes of marks first and gives such a page back whole, and it finds a mark without the two calls. Pages of the 16-byte cells are left out, for a value of the game may stand there that has to be dropped. It makes the module 86 bytes larger.

| Longest pause, ms | today | with the patch |
|---|---:|---:|
| 100 monsters | 26 | 9.8 |
| 1,000 | 34 | 15 |
| 10,000 | 139 | 96 |
| counting words | 29 | 13 |

A usual frame stays the same, and counting words gets 4 % faster. At 60 frames in a second 15 of 600 frames came late with today's file, and 2 with the patch. `test/Lower/run.sh` with `objects random official damaged module` and COUNT=2000 ends right with it. **Recommendation: take the patch.** What is left with many objects that stay is marking them; only a collection in small steps would help there.

## QuickJS: plain, saved and started

The file goes through `Loader`: the first time it is checked and kept, later it is found and not checked. The library is that of the [report on started modules](2026-12-26-started-by-a-tool.md).

| ms | plain, first | plain, later | saved, first | saved, later | started, first | started, later |
|---|---:|---:|---:|---:|---:|---:|
| no library | 75 | 39 | 93 | 19 | 63 | 22 |
| 5 KB | 124 | 84 | 141 | 20 | 72 | 28 |
| 52 KB | 555 | 509 | 578 | 30 | **96** | **41** |
| 208 KB | 2,272 | 2,227 | 2,318 | 66 | **120** | **71** |

- **The started module wins where it counts, at the first start:** 0.1 s and not 2.3. Later the saved start is 3 to 11 ms ahead.
- The first script after it takes 30 ms in a plain engine with the 52 KB, 38 in a saved and 37 in a started one, for its functions are made at their first call.
- C# holds for 52 KB 5.0 MB plain, 4.4 saved and 6.6 started; for 208 KB 7.1, 8.4 and 12.6.

## For the pages

- [ready-programs.md](../ready-programs.md): the table "Once in a frame", and beside each "ms" the Moto's.
- [languages.md](../languages.md) and tools/lower: 1.5 times as slow on a phone, and the longest pause. "A phone will need some three to four times as long" for the tool: 0.8 to 1.3 s for these two files.
- samples/sqlite: "a query in each frame does not" is too strict. Five lookups by number take 0.7 ms of a frame.
- Everywhere: call each function once while the game loads.

## The iPad

It is locked, and nobody is there. What waits stands in one place, in the order of its worth: [steps.txt](scripts/evening/steps.txt), 25 steps. [run.sh](scripts/evening/run.sh) runs all of it without a hand. It waits until the iPad is unlocked, takes up a step again that a lock has cut, leaves out what is done, and has an app in front that keeps the iPad awake when no test is. The seven Unity apps and the one for web pages are built, signed for the iPad and kept, so nothing has to be compiled in the evening. `fake-xcrun.py` plays an iPad that locks itself, refuses starts and ends apps; with it all 25 steps end.

1. The whole trial at 56ade0b04.
2. The numbers of this report.
3. The forms of the interpreter by turns, there and back: today, cells joined, a switch behind 8 cells, labels. Then the official tests with the last two.
4. The parts in WebKit that did not run yet, with the default setting and the checks of arrays, and with Full. These pages have the core at 44819204c.
5. A development build and how deep its calls may go.

When the two ticks are in, their apps take the places of the ones in 3.

## Again

`scripts/frame`: `App.cs` and `Promises.cs` with the samples and the package, and a clock around `Heap.Collect` and `lower.slow`; `ProBuild.cs`, `table.py`.

Not measured: garbage for C#, heat over many minutes, and a game that draws much beside it.

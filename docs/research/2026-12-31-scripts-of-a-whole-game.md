# When a whole game is made of scripts

2026-12-31. This engine is for events, plugins and rules. A large game can also keep its screens and most of its logic in scripts, and its door here must not close on that. So: what does it cost, and what would such a game miss that no server can bring later? Tried on .NET with the engines of the package, QuickJS-ng 0.18 and Lua 5.5.1.

**How to read the times.** The programs count steps, which are the same on each device and under any load. Times for the cheap phone are calculated with two numbers that a Moto G Play 2024 gave [before](2026-12-28-the-last-run-on-two-devices.md): 173 ms for the mean of nine small games, and 20.6 µs for `game.hero.heal(1)`. They make 10.9 and 13.2 ns of a step, and the larger one stands here. **Nobody took these times on a phone.** Times "on a PC" are .NET, the best of 15, while others used the machine.

## What came of it

| Found | Done |
|---|---|
| An app that knows `Start` alone ended with `out of bounds memory access` on an engine that [tools/started](../../tools/started/README.md) had started | `Start` and `StartFor` see it by themselves |
| A `Map` with whole numbers as keys was slow in QuickJS | two lines in our patch |
| A collection comes in the middle of some frame | `ScriptHost.Collect()` |
| An engine never gave memory back | it does in `Collect()` |
| Generic methods are closed for [the large open door](../open-door.md) | [tried as IL2CPP](#generic-methods-through-the-large-door) |
| A script cannot give the game a function | [a number for one](../script-host.md#one-function-for-all-that-happens), a page |
| Large tables in a script | they stay in C#, a page |

## Calls

| JavaScript, all functions of the engine warm | Steps | µs on the phone |
|---|---:|---:|
| `game.add(2, 3)` | 585 | 8 |
| `game.hero.heal(1)`: three calls | 1,538 | 20 |
| `hero.heal(1)`, `hero` in a variable | 581 | 8 |
| set a text; visible; a place | 720; 570; 587 | 10; 8; 8 |
| fetch a part and set its text | 1,527 | 20 |
| 200 numbers as a list; as bytes | 19,184; 978 | 250; 13 |
| C# calls `tick(dt)`; `drag(x, y)` | 689; 752 | 9; 10 |
| C# calls a function by its number | 2,612 | 34 |
| C# asks for a row, a record of three fields | 3,701 | 49 |
| one `await` | 4,845 | 64 |
| one row of a table in C#, as JSON | 14,333 | 190 |

A window with 100 parts, each with a text, a picture, a place and a function for its press: 4.4 ms with the parts kept, 9 to 10 with each fetched anew. 100 texts in one call: 1.6 to 1.9 ms.

## Many scripts

Five files of two compilers written in JavaScript, 455 KB, only read and not run:

| | As text | Started ahead |
|---|---:|---:|
| Steps | 65,455,818, 144 a byte | 387 |
| Phone, calculated | 0.7 to 0.9 s | not tried |
| PC: the start and the scripts | 233 ms | 1.2 ms |
| PC: read and check the `.wasm` | 5.7 ms | 6.7 ms |
| Download with Brotli | 258 KB and 123 KB | 692 KB |

- **A made program of 400 small functions** takes 225 steps a byte in JavaScript and 142 in Lua.
- **`new Function(text)` takes 232 steps a byte** for the same five files, `Run` 144. So give a file to `Run`.
- The started file has all of the engine's memory. A new version of the scripts is a new file.

**How `ScriptHost` sees it.** A new engine has no place for bytes yet, so `guest_room(0)` gives 0. An engine that anybody ever wrote into gives another number, and only then C# asks `guest_forget` for the sum of the members that it was started with. In a new Lua that function would read a state that is not there, so the order counts. The export `_initialize` says nothing: Python comes without it and still wants its start.

## Large tables

| Rows with eight fields | 1,000 | 5,000 | 25,000 |
|---|---:|---:|---:|
| JSON | 112 KB | 578 KB | 2,962 KB |
| `JSON.parse`, million steps | 14 | 71 | 352 |
| Phone, calculated | 0.2 s | 0.9 s | 4.6 s |
| Memory | 0.8 MB | 3.7 MB | 18.8 MB |
| One `Collect()` | 9 ms | 41 ms | 201 ms |
| Worst of 20,000 frames that make 40 circles | 29 ms | 171 ms | 758 ms |
| The same with `Collect()` every 1,500 frames | 28 ms | 125 ms | 0.6 ms |
| Worst of 20,000 frames without circles | 1.9 ms | 1.9 ms | 1.9 ms |
| Lua: the table; its worst frame with circles | 0.2 s; 10 ms | 1.1 s; 11 ms | 5.4 s; 19 ms |

**`Collect()` helps when it comes before the memory has grown by half.** With 25,000 rows that takes longer than 1,500 such frames, with 1,000 rows not. 40 circles in each frame are a hard case: most scripts make none.

## Memory that comes back

The `malloc` in the engines is dlmalloc of wasi-libc, which only grows. A script that ended kept what it had needed for as long as the engine lived. Of the 26th of December there was a trial that walks over the free blocks and writes zeros over each whole page, and the core holds no memory for such a page. It was never joined, still holds, and is [heap.h](../../plugins/guests/heap.h) now, called behind the collection.

A script makes 60,000 rows and forgets them. As an IL2CPP program for x64, the best of 20 for the time of one more `Collect()`, on a busy machine:

| | The engine holds | The process, after ten collections of C# | One more `Collect()` |
|---|---:|---:|---:|
| QuickJS, before | 18.4 MB | 35.7 MB | 0.23 ms |
| QuickJS, now | **0.4 MB** | **16.7 MB** | 0.18 ms |
| Lua, before | 21.4 MB | 37.9 MB | 0.04 ms |
| Lua, now | **0.3 MB** | **15.4 MB** | 0.04 ms |

- **The files:** 134 bytes more for QuickJS, 126 for Lua.
- **Right behind `Collect()` the process does not fall.** IL2CPP gives a block back to the system when it was free in several collections.
- **When a script keeps each 100th row, nearly nothing comes back:** 18.0 of 18.4 MB stay, and 20.6 of 21.5. A page has to be free as a whole.
- **Steps:** 1.2 million more for 18 MB, so a `Fuel` of less than some million stops it. That is a `ScriptError`, and the engine goes on from its `Checkpoint()`.
- **The attack:** 30,000 calls of `malloc`, `calloc`, `realloc` and `free` with a walk behind each 500, three sets of flags, also with memory that another part of the module takes in between. V8 and the core agree, no block lost a byte, and at the end 159 of 162 pages were free.
- Python has a `malloc` of its own above that one and was not changed.

## A Map with whole numbers

QuickJS-ng 0.18 makes the hash of a number from the bits of its double, times an odd number, and takes the last bits of it for the row. In a whole number these are zeros. Steps for one look:

| Keys | 100, 1,000 and 10,000 keys, before | Now |
|---|---:|---:|
| 0, 1, 2 | 2,234; 19,762; 7,333 | 329; 321; 305 |
| from a million on | 346; 338; 309 | 339; 325; 306 |
| times, a second apart | 2,338; 13,846; 20,958 | 329; 318; 311 |
| halves | 2,338; 20,766; 2,518 | 334; 340; 313 |
| BigInt | 4,052; 37,780; 13,880 | 383; 385; 363 |
| texts | 367; 368; 358 | 409; 400; 372 |
| objects | 663; 738; 555 | 317; 303; 289 |

The upper bits come down now: `h ^ h >> 16` behind one more multiplication, 15 bytes. A multiplication alone does not help, for it never moves a bit down. **test262** by [its script](scripts/quickjs/test262.sh): 82,220 tests, the same 40 known errors with our patch and without. The fault is in QuickJS-ng itself, and they do not know of it from us yet.

## Generic methods through the large door

Tween libraries and asset loaders consist of generic methods, and the large open door refused each. `SetEase<T>(T tween, Ease ease)` takes its type from the tween now, and `Load<T>(string name)` from a name.

**A first try of 35 lines was wrong, and .NET hid it.** `MakeGenericMethod` of .NET throws when a type does not fit what `where` asks for. That of IL2CPP does not look:

| `SetCurve<T>(T motion, Curve curve) where T : Motion`, given a player | |
|---|---|
| .NET | `violates the constraint of type 'T'` |
| IL2CPP, 6000.0 | goes on as if the player were a motion, and gives it back without a word |
| with a look of our own at `where` | an error in words, on both |

What was tried, 260 tests each: x64 with Minimal and High, with `-Os` and shared generics (*Faster (smaller) builds*), without the checks for null and arrays as in WebGL, and ARM64 in qemu. Among them lists, arrays and results of `int`, `double`, `bool` and two structs with which no line of the game calls these methods: IL2CPP runs them with code that it shares for all types. **Not tried:** phones, Unity 2022.3, and a tween library itself.

For ARM64 with `-Os` the new lines are 1.8 KB, zipped, by the difference of two programs that have the door and nothing else.

**Not built: functions with a result,** such as the `Func` that a list asks for its rows. The game waits for the answer in the middle of a frame, so the door would have to call the script at once, and it knows neither the script nor its engine. A method with `[Guest]` that calls the script is five lines.

## Do it again

[run.sh](2026-12-31-scripts-of-a-whole-game/run.sh)` OUT`, two minutes. `BEFORE=FILE` puts another `quickjs.wasm` beside ours for the `Map`. [memory.sh](2026-12-31-scripts-of-a-whole-game/memory.sh)` ENGINE.wasm...` makes the IL2CPP program for the memory.

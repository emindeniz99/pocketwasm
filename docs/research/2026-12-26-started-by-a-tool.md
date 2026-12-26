# Can a started program come from a server?

2026-12-26. Yes, and the app needs nothing for it. A tool runs the start of a module once, on the machine that builds the scripts, and writes an ordinary module that stands where the start ended. The game downloads that file and begins at once. This is what [Wizer](https://github.com/bytecodealliance/wasmtime/tree/main/crates/wizer) of the Bytecode Alliance does; its library works for us as it is.

**Recommendation:** make started files on the server. `SavedStart` becomes an option for the starts that only the device can do. Do not put the tool on the device. [Why](#what-to-do).

## Numbers

QuickJS with a library of the game, the same as in the [report on saved starts](2026-12-25-saved-start.md): classes with four methods, and ten objects of each. Milliseconds, the best of 30, as il2cpp code of Unity 6000.0 for x64 with `-O3`. Other tests ran on the machine at the same time, so read them as sizes and not to the tenth. No phone took part.

| Library | plain start | saved start | started module | reading it, not checked | checked |
|---|---:|---:|---:|---:|---:|
| none | 9.7 | 2.4 | 1.5 | 1.1 | 10.4 |
| 5 KB | 22.6 | 2.4 | 1.8 | 1.6 | 11.4 |
| 52 KB | 160 | 3.5 | 2.6 | 2.4 | 12.0 |
| 208 KB | 520 | 10.1 | 3.2 | 1.7 | 11.7 |

A plain or saved start has to read QuickJS too: 0.5 ms not checked, 6.7 checked. `Loader` checks a file once, when it comes. So a game with the library of 52 KB is ready after 5.0 ms with the started module and after 4.0 with a saved start. With 208 KB it is 4.9 against 10.6. On .NET the 52 KB took 2.0 and 3.7.
The first script afterwards takes the same time in both: 6 to 10 ms with 52 KB, for the core makes the code of QuickJS's functions at their first call.

| Library | the file | Brotli | QuickJS and the library, Brotli | held in memory | with a saved start |
|---|---:|---:|---:|---:|---:|
| none | 772 KB | 296 KB | 261 KB | 3.2 MB | 2.8 MB |
| 5 KB | 843 KB | 312 KB | 261 KB | 3.4 MB | 2.9 MB |
| 52 KB | 1,399 KB | 394 KB | 262 KB | 4.6 MB | 3.4 MB |
| 208 KB | 3,312 KB | 625 KB | 263 KB | 8.6 MB | 5.4 MB |

The module keeps its file, and with it the state, beside the memory that was made from it. That is the difference in memory, which .NET counted after a collection.

Node makes the file in 0.14 to 0.31 seconds. The game began from the files of Node and of the core and gave the same results.

In the app, ARM64, `-Os`, stripping High, zipped, with the validator:

| A game with | adds |
|---|---:|
| `Loader`, which is all that a started module wants | 61.6 KB |
| and `Save` and `Restore` | 65.8 KB |
| and `SavedStart` | 67.7 KB |

Games that do not call `SavedStart` have none of it at that level.

## On the device

The tool is a module too, of 1.07 MB, 217 KB with Brotli, and needs three small functions of the game. It ran on the core as il2cpp code: 0.4 s before the start and 0.4 to 0.8 s after it, on a server's processor, while a saved start writes its state in 3 to 19 ms. A phone takes several times as long. Most of the tool is Wizer's check of the module, which our core has done already.

So the device gains nothing: it would download 217 KB and work for seconds, to save 6 KB in the app.

## What each can do

| | Started module | `SavedStart` |
|---|---|---|
| The first start on a device | as fast as the next ones | the slow one, and it writes a file |
| Needs in the app | nothing | 1.9 KB beside saved states, 6.1 beside the loader alone |
| Somebody changes the file | a hash or a signature shows it, as for each module | a player can change the state |
| What the device knows: the player, the language, the date | not there while it starts; give it afterwards | there |
| A small change of the library | the whole file is downloaded again | only the library is, and the next start is slow |
| Tables that the program changes while it runs, dropped segments | Wizer refuses each module that has such an instruction, used or not | saved |
| Memories, tables or globals that the module imports | refused | saved, unless a table or global refers to a function of another module or of C# |
| Objects of garbage collection, references in globals | refused | refused, when there is one at that moment |
| Several memories | yes, by Wizer's code; not tried | yes |
| Open files, a call that pauses | no: files belong to the game's `Services`, and a call has to be at its end | no |

**Which programs fit?** Of 213 published modules, those of the [report on languages](../languages.md), Wizer takes 122. It refuses 62 because they import a global, a memory, a table or a tag of exceptions, 25 for `data.drop`, and 4 for a table that changes. Of our 33 test programs it takes 25: C, C++, Rust, Go, Zig, Swift, Python, Ruby, PHP, Lua and others. It refuses Kotlin, Dart, Scala, OCaml, Java through TeaVM and MoonBit.
Only QuickJS, a program in C, ran afterwards; of the others we only know that Wizer takes them.

## What to watch

- **Random numbers.** The seed is in the file, so all players would draw the same ones. The tool gives no random bytes and a clock that stands, so nobody takes them for real. Give scripts a function of the game: `Math.random = chance`.
- **No secrets** in the start, for the file has the whole memory.
- **The start has only what the tool gives.** A library that asks the game for something while it loads ends the tool with the name of the function.
- **A new version of the game's functions** needs no new file, as long as their names stay: QuickJS on this core calls by name.

## What to do

**Done the same day:** 1 is [tools/started](../../tools/started/README.md), for any module that Wizer takes. 2 and 3 are done too: `WASM_NO_SAVED_START`.

1. **Make the tool a part of `tools/`**, for Node, as `join-component` is. A team that ships QuickJS with its library gets one command more in its build. What is there now is a trial that knows QuickJS: [make.mjs](scripts/started/make.mjs), 47 lines.
2. **Say in the pages: first a started module.** It is as fast or faster, the first start on a device too, it can be signed, and it adds nothing.
3. **Keep `SavedStart` as an option,** for starts that need the device, for libraries that change each day, and for what Wizer refuses. In Unity's default stripping level the unused class stays in the app, so a define that is off would save its 1.9 KB there. That is a decision about the package, and not made here.
4. **Keep `Save` and `Restore`.** They give a script engine back after a script that ran too long, and they hold the state of a player.

Not tried: a phone, the other languages after Wizer, a started module together with [functions as C#](../../tools/to-csharp/README.md), and components, for which Wizer has a part of its own.

[run.sh](scripts/started/run.sh) makes the tables; `bench/size.sh` made the one about the app.

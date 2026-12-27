# Five strangers who only read the pages

2026-12-26, with the core at `5cfb840e5`. A fresh copy, an empty home folder, and nothing on the `PATH` but .NET 10, Node 22 and the tools that each Linux has. Five people did what the pages say, in their order. What they needed more was installed when a page or an error asked for it.

**Each command on the pages worked as it is printed.** The five stopped between the commands: at a word, a missing sentence, or an error that did not say what to do. Where words were enough I repaired them, one commit for each page. The first list is what is left.

**This report came a day late.** [Another reader](2026-12-26-a-stranger-follows-the-guides.md) did the same walk on the same day, and the pages had been written anew when this one arrived. So its commits are not joined. What the new pages lacked was carried over on 2026-12-27, and the first list says what became of each point. "What the errors say" shows the texts of this reader; [the ones in the core](2026-12-26-a-stranger-follows-the-guides.md#the-errors-as-a-beginner-meets-them) name the type and also the call that gives it.

Unity itself was not there. Its component, importer and settings ran on the stand-in of `unity/Check`, on Linux.

## What words cannot repair, worst first

1. **On Windows nobody can install the package.** `unity/stage.sh` needs bash and Python 3, there is no zip to download, and many Unity programmers work on Windows. The pages now say so. **Done:** `unity/stage.mjs` needs Node alone. It has not run on a real Windows.
2. **A program with a `main` does nothing and says nothing.** Whoever drops a program in Rust or Kotlin on the component and presses Play sees an empty Console, because *Start Function* has to be `_start`. The class `Wasi` without `Write` drops what a program prints, also in silence. **Done:** both say so, the component in the editor, the class outside of Unity.
3. **In Unity a component is an import error, also with the tick *Component Model*.** The importer only tries `new Module`. The page now advises the ending `.bytes`. **Done:** the importer takes it with the tick, and names the tick without.
4. **A plain 3 for a `float` is a wrong number without an error.** `Call("half", 3)` gave 2, and `Call("half", Bits.Of(3f))` gave 1069547520, which are the bits of 1.5. The page explains it now. **Stands:** no overload of `Call` sees the mistake, and [the page](../use.md#errors) names it.
5. **`unity/stage.sh` without Python leaves half a package.** It deletes and copies first and fails at line 21, with `python3: command not found`. The folder looks right and has no `.meta` files. **Done:** all is read before anything is deleted.
6. **No template has a chest and a level.** The first example of the designer's page was "Players from level 5 find a chest this weekend, with 100 gold, once". *Treasure* asks for no level, and *Message* has no picture. I changed the example; a field for the level in *Treasure* would be the better answer. **Stands.**
7. **Nobody learns how to build a Kotlin module.** The page compares it, and the commands stand in `test/Languages/run.sh` only. With these a module of 133 KB was there after four commands and 11 seconds, and it ran. **Half done:** [the page](../languages.md#pick-one) says where the commands stand.
8. **A start function that takes numbers** shows the right sentence and then five lines of C# from inside of the engine. **Done.**

## A hole in the tests

`unity/check.sh` asked `parts.py` for `small`. That choice is called `tiny` now, so the script got nothing, tested a full build twice and Tiny never. It is repaired, and Tiny passes. The Unity page had the same old name.

`test/grows.sh` stood exactly at its limit for the core alone. My texts add one block of 512 bytes to that DLL, so I wrote the line anew. It now also takes in 1,024 bytes that had grown before.

## How far each one came

Minutes are those of the machine, four cores, with a fast network. Reading comes on top: the README has 2,571 words and the Unity page 3,097.

| | Commands | Time | Where it ended |
|---|---:|---|---|
| **a.** Unity, one method from a plugin | 4 for "Try it", 1 for the package, 1 for the plugin | 10 s | It runs. Stops: Python, on a Mac Apple's clang, and what "fuel" is |
| **b.** Designer in the panel | 4 | 1 minute, 55 s of it one build | An event is saved after two numbers, a check, a name and two dates. Stop: the example that no template can make |
| **c.** A Rust program with files | 7, with Rust itself | 20 s | It runs and keeps its scores. Stops: 2.2 MB where a page says 82 KB, and no example for a program that only prints |
| **d.** A component in Rust | 5, and 1 that no page named | 12 s, and 95 s for `wasm-tools` | It runs in .NET, and converted by Node. Stops: `wasm-tools: command not found`, and Unity's import error |
| **d.** A Kotlin module | none on the pages | 11 s | See above |
| **e.** The smallest app | none | | Three choices stood on three pages, and the largest one, 620 KB for `UnityWebRequest`, was not on the first page or in `docs/sizes.md` |

I did not try the address of `git clone`, and took a copy.

## Repaired

| Page | What was wrong |
|---|---|
| README | `Call` with a name that is not there was called an `ArgumentException`, and is a `WasmTrap`. "Validator" and "QuickJS" came before their explanation. No way to the smallest app |
| docs/net.md | The same wrong exception in the server's code. New: a program with a `main`, which the page's test runs |
| plugins/wasi | `rustc -O` makes 2.2 MB, and with `-C strip=symbols` 80 KB |
| docs/languages.md | 22 tools and no word on how to run a module or where its commands stand |
| docs/components.md | `wasm-tools` was used and not named as something to install. What to do in Unity |
| unity/README.md | A table of 15 errors with what to do. A program with a `main`. The smallest app in four steps. *Small* is *Tiny*. Apple's clang. Links that lead out of the package |
| idea-to-phone.md | The example. `Utf8.cs` is not needed there, and beside the sample JavaScript it stopped the project from compiling, because it was there twice |

## What the errors say to a beginner

| Mistake | Before | Now |
|---|---|---|
| no such import, or a small letter | `unknown import: game.show` | `unknown import: game.show, type "iif:"`, and in the editor `The game gives it with Imports.Add, in Awake` |
| wrong type | `incompatible import type: game.show` | the same with `type "iif:"`, which is the right one |
| an endless loop | `out of fuel` | in the editor also `one call took more than Million Steps. An endless loop?` |
| a page "404", a zipped file, a text | `magic header not detected` | `magic header not detected: no .wasm file` |
| a component | `unknown binary version` | `unknown binary version, or a component` |
| `"int:"` for `"i:"` | `no type is called n` | `no type is called n: i, l, f or d` |

These were good as they are: a part that a tick took out, which names the tick; a key without the tick *Signed modules*; a wrong number of arguments; a function for each frame with a wrong type; a call before the module is there; a wrong value for a component.

Two more to know. A file with one changed byte can still be a right module, and runs: only a SHA-256 or a signature finds that. And the texts cost bytes: measured with IL2CPP for x64 with `-Os`, in their first and longer form, 42 to 207 zipped with every part, and up to 554 in the core alone.

## What held

- The panel: a wrong number, a bad name and an end before the beginning each had a sentence that says what is allowed. *Save* stays closed until the check has passed.
- The pages' own test, `test/Pages`. It is why no command was wrong.
- The game's `Awake` script of the Unity page, word for word: the Console said what the page says.

## What I did not try

Unity, a Mac, Windows, a phone; the sentences about these come from reading. Swift, Dart, Java and the others of the language page. The pages for signatures, saved starts, Extism and `tools/to-csharp`.

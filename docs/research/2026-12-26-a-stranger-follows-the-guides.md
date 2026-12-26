# A stranger follows the guides

Five readers began at the [README](../../README.md) on 2026-12-26, in a fresh clone and an empty home folder, and did what the pages say. Then the pages and the texts of errors were repaired. This report has what is left first, the worst at the top, then the walks and the errors.

**One AI agent played all five.** It had not seen the project before and opened no source until a page sent it there or left it standing. Its minutes are those of an agent on a Linux machine with 4 cores and a fast network. No person, no Unity editor and no phone took part.

## What is left, worst first

### 1. The sizes on the front page were too small

`docs/sizes.md` was measured at midday. 36 commits to the core came after it, and nobody measured again. `bench/size.sh` on the evening of the same day, KB of 1,000 bytes, zipped:

| | The table says | Today |
|---|---:|---:|
| with the validator, ARM64, `-Os`, High | 52.3 | 57.6 |
| everything, ARM64, `-Os`, High | 146.9 | 175.3 |
| with the validator, x64, `-O3`, Minimal | 73.4 | 73.8 |
| everything, x64, `-O3`, Minimal | 178.1 | 204.7 |

"Today" has the new texts of errors in it, 0.7 KB in the build with the validator, x64, `-Os`, High: 59.7 without them and 60.3 with them.

The first line of the README has the new numbers, and its table says that it is older. Left to do: run `bench/size.sh` for all lines, for `docs/sizes.md`, `docs/features.md`, the table of the README and `unity/Size`, which are older too. `test/grows.txt` stops a core that grows, and it does not know what the pages say.

### 2. A designer can lock the panel with the first click

Choose a template before the panel is ready, which takes 5 to 15 seconds. **Start** and **Check** stay off, the top says **Compiling**, and nothing ends it. No message, no error in the browser's console.

The last line of `tools/scripts/panel/page/page.js` calls `compile()` when the engines are there. `compile()` switches both buttons off, and then returns early because a template is chosen: `if (mine !== turn || chosen) return`. Three runs of three did it. A change in the form brings the buttons back.

Repair: call `compile()` there only when no template is chosen, and still set `ready`. Add a line to `panel/test.mjs` that chooses a template at once; that test waits for `ready` before it touches anything, so it cannot see this. The pages tell designers to wait and how to get out.

### 3. The Unity package is never tested with Tiny

`unity/check.sh` asks `parts.py small` for the ticks. That word is gone, `tiny` took its place. `parts.py` prints its help and ends with 1, the script does not look, and the list of ticks is empty. So the run without ticks happens twice, and the last line is `PACKAGE_PASS`.

With `tiny` in a copy of the script the package passes: 98 checks as in the editor, 95 as in a player. So Tiny works today, and nobody would notice if it stopped.

Repair: write `tiny`, and end the script when `parts.py` fails.

### 4. Tiny shuts out the events of the panel, and the settings page does not say so

All nine templates make modules with exceptions. Tiny has none, so a game that shipped with Tiny can never show an event, and no download changes that. The pages say it now ([the smallest app](../../unity/settings.md#the-smallest-app)). *Project Settings > WebAssembly* does not: the text of *Exceptions* there speaks of C++. It should name the panel, JZ and Lua.

Whether *Exceptions* belongs into Tiny is a decision: it costs 3 to 6 KB.

### 5. Two wrong arguments give a wrong answer and no error

| Call | What comes back |
|---|---|
| `Call("half", 3)`, where the function takes a float | 2. The 3 was read as the bits of a float; `Bits.Of(3f)` is right |
| `Call("add", 5000000000, 1)`, where it takes 32 bits | 705032705. The upper half is dropped |

The second can be an `ArgumentException` for a number that fits neither `int` nor `uint`. The first cannot be seen in a `long`. A form of `Call` that takes `object` or `double` would see both, for some bytes.

### 6. The address in the README is not there yet

`git clone` of the README is the first command, and the repository has not been made public. The README now also says what to do with the folder at hand. On the day of the publication, clone once from outside.

### 7. The README is too long

It has 2,900 words. *Try it* stands on the first screen now, and a reader can stop there. *Use* is a second page inside of it: a list of eight long points, calls over many frames, modules from a server, signatures. It should become `docs/use.md`, with one line for each point here. That was left undone because other work changes the same lines at the moment. `unity/README.md`, 3,800 words, has the same trouble below *Use*.

### 8. Smaller things

- **`too much memory: types`** does not name `Limits.Bytes`. The texts that begin so stand in seven places of `src`, and six files of tests name them.
- **`Trap: unreachable`** is all that Rust says when memory runs out. `docs/net.md` says it; the engine could, when a growth was refused before.
- **`Loader` without its folder** throws a `DirectoryNotFoundException` about `a.lock`, a file that the reader has never heard of.
- **Components** say `unknown import: test:host/all@1.2.3#add` without the next step. The loader and the converter have to say the same, so a change belongs in both.
- **`docs/features.md`** has a `?` in place of the KB of *Stacks* and *The calls of a trap*.
- **`unity/Size/README.md`** ends with "weighed 4 KB and not 1". Its table says 3.4 and 5.6 for exceptions.
- **Two words for one thing:** a tick and a define. `docs/net.md` explains it; the README uses *define* first.
- **"No event ran in Unity yet"** in [five events](../../tools/scripts/docs/five-events.md), and "the sample Event ran in the editors" in the Unity page. Both are true, of two different events, and read like a contradiction.
- **The panel opens with an editor for code.** A designer has to know that the field *Begin with* makes it go away.

## The walks

| Who | Commands until the first success | Minutes | Stopped |
|---|---:|---:|---|
| README, *Try it* | 5, with the SDK | under 1 | at the first command: the address is not there |
| (a) one method of C# called from a plugin, Unity | 3 | under 1 for the package and the plugin | no editor here. `test/Pages` plays the page's script on the stand-in |
| (b) an event in the panel | 4 | 2, one of them for the build | at *Compiling*, see 2 |
| (c) a program in Rust | none on the pages | | no page showed the class `Wasi`. The source did |
| (d) a component | 7 | under 1, and 2.5 to compile `wasm-tools` | `wasm-tools: command not found`. The C# named seven things that the page does not have |
| (d) a module of Kotlin | none on the pages | | a line in a table said that it runs. It does, with the lines for the program in Rust |
| (e) the smallest app | none | | the size of Tiny stood on a page without a link to it, and no page said what a server cannot bring |

After the repair `test/Pages/pages.py` walks (c) and (d) too, and all 44 of its checks pass. A first component is there after 7 commands and under 30 seconds, without the time for `wasm-tools`.

### What was wrong on the pages

- **A missing function** was an `ArgumentException` in the README and in the sample server. The engine throws a `WasmTrap`, `Unlinkable`.
- **"52 to 73 KB"** at the top was the bare core, and an old number. The Unity package adds 148 to 190, and 75 to 122 with Tiny, by a table that is older too.
- **Install** in Unity began with a zip that nobody can download.
- **A choice *Small*** that is called *Tiny*.
- **Words before they are explained:** module, plugin, `"ii:"`, WASI, WIT, *Ready*. Each has a sentence now where it comes first, but for WIT, which the page about components shows by a file.

## The errors, as a beginner meets them

A small program made each mistake. The official tests compare the beginning of a message, so the help stands behind it.

| Mistake | It said | It says |
|---|---|---|
| a wrong name of an import, or none | `unknown import: game.say` | `unknown import: game.say. Imports.Add has to give it as "ii:"` |
| a wrong type of an import | `incompatible import type: game.say` | `... game.say. Imports.Add has to give it as "ii:"` |
| a program that wants WASI | `unknown import: wasi_snapshot_preview1.fd_write` | `... This is WASI: take the class Wasi or Services` |
| a wrong name in `Call` | `the module exports no function ad` | `... ad. See Module.ExportNames` |
| out of fuel | `out of fuel` | `out of fuel: more steps than Limits.Fuel. An endless loop?` |
| a web page, a zipped file, text | `magic header not detected` | `...: no .wasm file. A web page, zipped, text?` |
| an empty file | `unexpected end` | `unexpected end: the file is empty` |
| half a file | `unexpected end, length out of bounds` | `...: the file is cut off or damaged` |
| a component given to `Module` | `unknown binary version` | `...: a component, for ComponentFile and WASM_COMPONENTS` |
| a module given to `ComponentFile` | `a module, not a component` | `...: new Module(file) reads it` |
| a signature `s:` | `no type is called s` | `... s. Take i, l, f or d` |

**Longer texts were tried and cut.** The first form named both types of a wrong import and explained each letter. It cost 1.1 KB in the smallest build, and this one 0.7.

**Good as they were:** a signature without a colon, too few arguments (`the function takes 2 arguments and got 1`), a part that a define took out (it names the define), a part that needs one (`WASM_ATOMICS`, `WASM_PROPOSALS`), and old exceptions, which name the command that translates them.

**Not better, on purpose:** a bare `unexpected end` in the middle of a file. The official tests know longer texts that begin with it, and `unexpected end: ...` would be the beginning of none of them. A changed byte says `unknown local` or `unknown type`, which is the rule that it broke.

`Texts` in `test/Safety/Program.cs` holds each text of the core.

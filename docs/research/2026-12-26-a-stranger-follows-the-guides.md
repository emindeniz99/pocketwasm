# A stranger follows the guides

Five readers began at the [README](../../README.md) on 2026-12-26, in a fresh clone and an empty home folder, and did what the pages say. Then the pages and the texts of errors were repaired. This report has what is left first, the worst at the top, then the walks and the errors.

**One AI agent played all five.** It had not seen the project before and opened no source until a page sent it there or left it standing. Its minutes are those of an agent on a Linux machine with 4 cores and a fast network. No person, no Unity editor and no phone took part.

## What is left, worst first

What the first walk found first is repaired: the sizes are measured by one command, `unity/check.sh` tries Tiny, *Use* and the Unity page are split, and four more errors name their limit. The rest goes on here, with what the second walk added.

### 1. Classes of the game for scripts, and Lua with functions of the game

Somebody from MoonSharp or xLua looks for `UserData.RegisterType` or `[LuaCallCSharp]` first. There is nothing of the kind: each thing that a script may do is a function by itself, and an object crosses as a number. For Lua not even functions are ready to copy, only `test/Use` has a start. The work on bindings for guests brings both. [Scripts as text](../scripts.md) says today that they are not there, so it has to change with that work.

### 2. A designer can lock the panel with the first click

Choose a template before the panel is ready, which takes 5 to 15 seconds. **Start** and **Check** stay off, the top says **Compiling**, and nothing ends it. The last line of `tools/scripts/panel/page/page.js` calls `compile()` when the engines are there. `compile()` switches both buttons off, and then returns early because a template is chosen. Three runs of three did it. Repair: call it there only when no template is chosen, and let `panel/test.mjs` choose one at once.

### 3. Tiny shuts out the events of the panel, and the settings page does not say so

All nine templates make modules with exceptions. Tiny has none, so a game that shipped with Tiny cannot show an event later. [The pages](../../unity/settings.md#the-smallest-app) say it now. *Project Settings > WebAssembly* speaks of C++ at *Exceptions*. It should name the panel and JZ.

### 4. Two wrong arguments give a wrong answer and no error

| Call | What comes back |
|---|---|
| `Call("half", 3)`, where the function takes a float | 2. The 3 was read as the bits of a float; `Bits.Of(3f)` is right |
| `Call("add", 5000000000, 1)`, where it takes 32 bits | 705032705. The upper half is dropped |

The second can be an `ArgumentException` for a number that fits neither `int` nor `uint`. The first cannot be seen in a `long`. A form of `Call` that takes `object` or `double` would see both, for some bytes.

### 5. A script in QuickJS cannot wait

`QuickJs.cs` calls the engine with `Call`, so a script runs to its end in one frame, and a function of the game that wants to give its result later is a trap. The engine can do both with `Begin`. A `RunFor` in that class, and a function that takes values and builds no text, would bring what coroutines of xLua users do. Generators work today, over many frames.

### 6. A phone was not at hand

The section [on the phone](../../unity/first-plugin.md#it-runs-in-the-editor-and-fails-on-the-phone) comes from the texts of the package and from the trial on two devices. Open: what the component says for an address with `http://` in a build. Unity refuses that when the request begins, and `Download` of `WasmBehaviour` does not catch what is thrown there, so `Error` may stay empty.

### 7. The address in the README is not there yet

`git clone` of the README is the first command, and the repository has not been made public. The README also says what to do with the folder at hand. On the day of the publication, clone once from outside.

### 8. Smaller things

- **Files to copy bring some 20 warnings** into a new project of .NET, which checks for null: `QuickJs.cs`, `Utf8.cs` and those of `plugins`. A line `#nullable disable` at their top would end that. The page switches the check off for the whole project.
- **`QuickJs.cs` does not say** that its module wants `MissingFunctionsTrap`. Only the page of `tools/started` did.
- **Two words for one thing:** a tick and a define. `docs/net.md` explains it.
- **"No event ran in Unity yet"** in [five events](../../tools/scripts/docs/five-events.md), and "the sample Event ran in the editors" in the Unity page. Both are true, of two different events, and read like a contradiction.
- **The panel opens with an editor for code.** A designer has to know that the field *Begin with* makes it go away.

## The walks

| Who | Commands until the first success | Minutes | Stopped |
|---|---:|---:|---|
| README, *Try it* | 5, with the SDK | under 1 | at the first command: the address is not there |
| (a) one method of C# called from a plugin, Unity | 3 | under 1 for the package and the plugin | no editor here. `test/Pages` plays the page's script on the stand-in |
| (b) an event in the panel | 4 | 2, one of them for the build | at *Compiling*, see 2 above |
| (c) a program in Rust | none on the pages | | no page showed the class `Wasi`. The source did |
| (d) a component | 7 | under 1, and 2.5 to compile `wasm-tools` | `wasm-tools: command not found`. The C# named seven things that the page does not have |
| (d) a module of Kotlin | none on the pages | | a line in a table said that it runs. It does, with the lines for the program in Rust |
| (e) the smallest app | none | | the size of Tiny stood on a page without a link to it, and no page said what a server cannot bring |

After the repair `test/Pages/pages.py` walks (c) and (d) too, and all 44 of its checks pass. A first component is there after 7 commands and under 30 seconds, without the time for `wasm-tools`.

### The second walk

Three others began at the README in a fresh clone after *Use* and the Unity page had been split.

| Who | Before | Now |
|---|---|---|
| wants scripts of their own, in Lua or Python | "QuickJS or Lua as one download" in a table, and no link, command or C# | JavaScript with functions of the game, a reload and limits: 8 commands, under a minute. Lua and Python as programs, one command to build both |
| comes from MoonSharp or xLua | none of the words that they know stood on any page | [a table](../scripts.md#you-come-from-moonsharp-or-xlua) with twelve of them, and what is not there |
| has only a phone build that fails | no page said how to read the Console of a phone | a line for each cause that the package can name |

The first try with QuickJS ended in `unknown import: env.host_module_normalize. Imports.Add has to give it as "ii:i"`. That named the place at once; what it could not say is that a script never calls this one.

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

**Added later that day:** `too much memory: types, above Limits.Bytes`; `unreachable, after Limits.Bytes allowed no more memory`, when a growth was refused in the same call; `make the folder first: there is none for ...` of the loader and of saved starts; and `ComponentImports.Add has to give it` behind the missing function of a component, in the loader and in the converter.

`Texts` in `test/Safety/Program.cs` holds the texts of the core.

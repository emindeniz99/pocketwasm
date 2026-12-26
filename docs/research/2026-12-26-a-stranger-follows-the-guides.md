# A stranger follows the guides

Five readers, and later six more, began at the [README](../../README.md) on 2026-12-26, in a fresh clone and an empty home folder, and did what the pages say. Then the pages and the texts of errors were repaired. This report has what is left first, the worst at the top, then the walks and the errors.

**One AI agent played all of them.** It had not seen the project before and opened no source until a page sent it there or left it standing. Its minutes are those of an agent on a Linux machine with 4 cores and a fast network. No person, no Unity editor and no phone took part.

## What is left, worst first

What the first walk found first is repaired: the sizes are measured by one command, `unity/check.sh` tries Tiny, *Use* and the Unity page are split, and four more errors name their limit. The rest goes on here, with what the second and third walk added. The points keep their numbers.

### New: a component of a stranger can hold the game for ever

`SECURITY.md` said that all faults which the attacks showed are repaired. `test/AttackTasks/known.txt` has 33 lines that stand, and the test runs in each check and says "wrong, as known". By the page's own list these are holes: a process that ends, a call without end, gigabytes that no limit counts. They are in the C# of the converter, `ComponentTasks.cs` and `ConvertedComponent.cs`. [The report of the attack](../../test/AttackTasks/2026-12-26-report.md) says how to repair each. The pages say now that the converter is not for strangers. They told people to call `Stop` on a component's call, and no class has it: a repair would add it.

### 1. Classes of the game for scripts, and Lua with functions of the game

Somebody from MoonSharp or xLua looks for `UserData.RegisterType` or `[LuaCallCSharp]` first. There is nothing of the kind: each thing that a script may do is a function by itself, and an object crosses as a number. For Lua not even functions are ready to copy, only `test/Use` has a start. The work on bindings for guests brings both. [Scripts as text](../scripts.md) says today that they are not there, so it has to change with that work.

### 2. A designer can lock the panel with the first click

Choose a template before the panel is ready, which takes 5 to 15 seconds. **Start** and **Check** stay off, the top says **Compiling**, and nothing ends it. The last line of `tools/scripts/panel/page/page.js` calls `compile()` when the engines are there. `compile()` switches both buttons off, and then returns early because a template is chosen. Three runs of three did it. Repair: call it there only when no template is chosen, and let `panel/test.mjs` choose one at once.

### 3. Tiny shuts out the events of the panel, and the settings page does not say so

All nine templates make modules with exceptions. Tiny has none, so a game that shipped with Tiny cannot show an event later. [The pages](../../unity/settings.md#the-smallest-app) say it now. *Project Settings > WebAssembly* speaks of C++ at *Exceptions*. It should name the panel and JZ.

### 4. A whole number for a float gives a wrong answer and no error

`Call("half", 3)`, where the function takes a float, gives 2: the 3 was read as the bits of a float, and `Bits.Of(3f)` is right. A `long` cannot show the mistake. **An overload does not see it either.** Tried with C# 14: beside `Call(string, params long[])` a second form with `params double[]` or `params object[]` gets `3f` and `1, 2.5f`, and a plain `3` still goes to `long`, which is the case that fails. `Call("update")` without a number then fits both and does not compile (CS0121). A look at the value would refuse floats that are right. So `Call` stays, and *Use* names the mistake among its errors. The other half of this point, a number that is too large for 32 bits, is an `ArgumentException` since the same evening.

### 5. A script in QuickJS cannot wait

`QuickJs.cs` calls the engine with `Call`, so a script runs to its end in one frame, and a function of the game that wants to give its result later is a trap. It does not run the jobs of QuickJS either, so what stands behind an `await` never comes, without an error. `qjs_execute_pending_job` of the module runs one. The engine can do both with `Begin`. A `RunFor` in that class, and a function that takes values and builds no text, would bring what coroutines of xLua users do. Generators work today, over many frames.

### 6. A phone was not at hand

The section [on the phone](../../unity/first-plugin.md#it-runs-in-the-editor-and-fails-on-the-phone) comes from the texts of the package and from the trial on two devices. An address with `http://` ended without a word in a build, because Unity throws when the request begins and nobody caught it. `Error` says it now: `could not load it: Insecure connection not allowed: http://...`. The stand-in for Unity plays that. No build here has shown the words of Unity itself.

### 7. The address in the README is not there yet

`git clone` of the README is the first command, and the repository has not been made public. The README also says what to do with the folder at hand. On the day of the publication, clone once from outside.

### 8. Smaller things

Four of these are gone: the files that a game copies have `#nullable disable`, and `tools/checks.py` asks for it; `QuickJs.cs` gives all functions that its module names; the pages say *define* for a name such as `WASM_NO_SIMD` and *tick* for the box in Unity; and the two sentences about events say which events they mean.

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

### The third walk

Three others, after the second.

| Who | What stood in the way | Now |
|---|---|---|
| a server programmer who runs plugins of customers | [the page's server](../net.md#a-server-with-plugins-of-customers) let two calls run at a time, for all customers together. Eight endless ones of one customer held a short one of another for 0.86 s, and more of them would hold it for as long as they come. No page said what a plugin costs, how to switch one off, how it writes to the log, or that a request which nobody waits for goes on | a turn for each customer: the same short call takes 2 to 7 ms. A log with an end, a largest size, 429, and an end when the client goes |
| somebody from security with one day | `SECURITY.md` in 300 words, and twenty reports behind it. What is open stood in seven files called `known.txt`, which no page named. One sentence was wrong, see the first point above | [a page](../security-check.md) with what is shown, what is not, what is open, and a plan for the day |
| the author of a plugin in Rust who never saw the game | nothing. The first plugin in Rust came with the C# of a game, and no page had Cargo, a test, or what a panic looks like | [a page](../rust-plugin.md): 6 commands to a tested plugin and a game of 20 lines that plays it |

**A store holds 1.1 MB before a module does anything.** `Limits.Registers` is 2^17 numbers of 8 bytes, stood on no page, and is not in `Limits.Bytes`. With 2^14 the server made 9,300 calls in a second in place of 3,900, and each held 516 KB in place of 1,412. A game with ten components in a scene pays 10 MB for it. A smaller usual value, or a stack that grows, is worth a look by whoever works on the core.

**Reading a file** took up to 44 bytes for each byte of it, for a file of 300,000 memories. `new Module(file, true, maxBytes)` has a limit, 256 MB, which stood on no page either.

**What held:** 94,000 changed files of two modules ended in a result or a `WasmTrap`. The mistakes of the plugin author each had a text that names the place: a wrong name, a wrong type, no `#[no_mangle]`, no end, too deep, too much memory. Only a panic said nothing but `unreachable`. One line in the plugin gives its words to the game's log.

[day.cs](2026-12-26-a-stranger-follows-the-guides/day.cs) changes the files and measures the reading, [cost.cs](2026-12-26-a-stranger-follows-the-guides/cost.cs) the stores. .NET 10, Linux x64, 4 cores.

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

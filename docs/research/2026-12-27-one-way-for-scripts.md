# One way for scripts, and a component for them

2026-12-27. Two questions. Does a game still need `QuickJs.cs` beside `ScriptHost`? And can somebody in Unity run a script from the Inspector, without a line of C#?

## `QuickJs.cs` is gone

It was a file of 266 lines to copy, for QuickJS as npm publishes it. Scripts got functions that take and give numbers and texts. Since the engines lie ready in `plugins/guests/engines`, only its size spoke for it. So we measured that: one game that loads a module with WASI and uses texts, tables, lists and tasks as each game does, without scripts, with the one and with the other. Both give scripts the same two functions. IL2CPP of Unity 6000.0, ARM64, `-Os`, program and metadata zipped:

| | `QuickJs.cs` | `ScriptHost` | |
|---|---:|---:|---:|
| in the app, High | 28.4 KB | 30.3 KB | 1.9 more |
| in the app, Minimal | 19.7 KB | 32.1 KB | 12.4 more |
| the engine | 302.8 KB | 278.7 KB | 24.1 less |
| **together, High** | **331.2 KB** | **309.0 KB** | **22.2 less** |
| **together, Minimal** | **322.5 KB** | **310.8 KB** | **11.7 less** |

A game that ships its engine gets smaller with `ScriptHost`. Only one that brings the engine from a server and keeps stripping at Minimal pays 12 KB more in the app. For that it gets classes, answers that come later, Lua and Python, and types in the editor.

`scripts/two-ways-for-scripts/size.sh` makes the table. An earlier try had a game that used no texts and tables: then whoever comes first pays for all of them, and both ways seemed to take 200 KB.

What used the file has moved: the sample of the Unity package, `samples/two-engines`, the trial app, `test/Tower` and `tools/started`. The sample brings its engine along now and asks no server. The cases of its attack that nobody else had are in `test/AttackGuests`: 20 scripts that end badly or behind an `await`. The scripts of older reports find the file in `scripts/published-quickjs`.

**One thing only `QuickJs.cs` could do before,** and `ScriptHost` can now: begin with an engine that [tools/started](../../tools/started/README.md) started on your computer, with a library in it. `ScriptHost.Beginning()` writes what the tool has to know of your classes. Lua works that way too.

## A component for scripts: not there, and what it would be

`unity/Components` has *WebAssembly* for a plugin and *WebAssembly Saved Start*. *Start Function* and *Frame Function* of the first call plugins by a name, and `Begin` is for C#. None of them knows `ScriptHost`. So the first script in Unity takes about 15 lines of C#: `First`, `Run`, `Update` and an error for the Console.

**What it would be:** *Scripts > WebAssembly Scripts*, beside the component *WebAssembly*, which has the engine as its file and the limits.

| In the Inspector | What it does |
|---|---|
| *Files* | a list of scripts, which run one after the other when the engine has started |
| *Save The Start* | loads them once and goes on from there at the next start of the app |
| `Call (string)` in *On Click* of a button, or in any other event of Unity | calls a function of the scripts by its name |

- **It finds the game by itself.** It gives scripts each component on the same object whose class has `[Guest("name")]`. The generator takes a `MonoBehaviour`, and shows scripts nothing of Unity's own members. We tried that with a class of that name, not in Unity.
- **What stays C#** is the class with `[Guest]`: what scripts may do. Without one a script can print and compute, and nothing else. A component that lets a script move any object, without such a class, would open the whole game to it. We advise against that.
- **It calls `Update` and `Remember`,** and writes the errors into the Console with the place in the script.

**What it would cost:** about 100 lines. A prototype added 7.5 KB with Minimal and 9.3 with High, zipped, to a game that has `ScriptHost`. The game of `tools/sizes.py` uses next to nothing of Unity, so a real one shares part of that. It would stand behind the tick *One class for all guests*, and who does not tick that pays nothing. With High a game with the tick that has no such component would not pay either.

**Open before somebody builds it:** Unity takes `.txt` and `.bytes` as text for a field, and not `.js`, `.lua` or `.py`. An importer for `.lua` and `.py` is 20 lines like the one for `.wasm`. For `.js` it has to be tried in an editor. Until then a script would be named `shop.js.txt`.

**Our advice: build it,** without *Save The Start* at first, which did not change the size, and with the importer. The prototype is not in the repository.

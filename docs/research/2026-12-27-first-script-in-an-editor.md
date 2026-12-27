# "Your first script" in a real editor

2026-12-27. [unity/first-script.md](../../unity/first-script.md) followed word for word in a new project of Unity 6000.3.27f2 from its template Universal 3D, on a Mac, with the package of 98e9d8f2f. **It works as written: Play says the three lines that the page promises, in JavaScript and in Lua, and so does the app on a Moto G Play 2024, with nothing changed.**

No hand did this. [A script in the editor](scripts/first-script/Walk.cs) took each step by the same functions as the buttons, in the order of the page, one start of the editor for each. It says how the editor calls things. So nobody saw the windows, and dragging a file with the mouse is not tried: the fields take the files.

| Step | What came | Seconds, with a start of the editor |
|---|---|---:|
| Install, `node unity/stage.mjs` | no error, a page *WebAssembly*, five samples | 15 |
| 1. the tick, *Apply* | `WASM_GUESTS` is set, no error | 8 |
| 2. the sample *JavaScript* | `quickjs.wasm` is a `WasmFile` | 23 |
| 3, 4, 5. the class, the script, the component | compile at once, no error | 9 |
| 6. *Shop Scripts* on an empty object, Play | *WebAssembly* comes with it, *Asset* and *Script* take the files, the three lines | 14 |
| another text in `shop.js.txt`, Play | the new text | 9 |
| the same in Lua | the same three lines | 9 |
| *Write Files For Guests* | is in the menu. `shop.d.ts` and `shop.d.lua`, and the same for the class `game` of the sample | 6 |
| a build for Android | the three lines in the phone's log | 86 |

How long a person takes was not measured.

## Where the page and the editor differ

1. **A mistake in the script did not name its line. Repaired on the page.** The page said that a `ScriptError` has the line, but its own class did not show it: the error left `Begin`, and the component said "quickjs: could not load it: TypeError: not a function" with a stack of C# only. `Failed` hears only of errors in calls that wait. With a `catch` in `Begin` the Console says `TypeError: not a function` and `at buy (shop.js:4:8)`. The same with a mistake outside of a function, with a text that is no JavaScript, and in Lua.
2. **The Package Manager has another place** in Unity 6000.3 and 6000.6: *Window > Package Management > Package Manager*. In 2022.3 and 6000.0 it is *Window > Package Manager*. The page and the README say both now.
3. *Project Settings* is in the menu *Edit*, which the page says now.

**For the component, not repaired:** when a function of the game in `Started` throws, "could not load it" is not what happened. The module was there.

One red line in the Console at the first starts, an `ArgumentOutOfRangeException` in `SearchDatabase`, is Unity's own search. Nothing of the package is in its stack.

## What it adds to the download

The APK of the same project, all settings those of the template (IL2CPP, ARM64, Minimal), bytes:

| | APK | more |
|---|---:|---:|
| the new project | 33,199,859 | |
| with one `UnityWebRequest` of the game, without the package | 33,749,371 | 549,512 |
| with the package, the sample and the page's files | 34,276,597 | 1,076,738 |

**Half of the 1.08 MB is not the package, but Unity's own code for the network,** which the component uses for *Url*. Most games have it already. For those the page costs 527 KB: 279 for `quickjs.wasm`, as the page says, and 248 for the core, the bindings, the sample and the classes. A game that never asks a server gets the other 550 KB too, and no page says so yet.

## Not tried

A hand and a mouse, Windows, a project of 2022.3 with these steps, and iOS.

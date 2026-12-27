# The package in 2022.3 and 6000.3, Full and Tiny

2026-12-26, the package at 1a1adcb34, in new projects of Unity 2022.3.62f3 and 6000.3.27f2 with Unity UI and all five samples imported. Tiny was chosen as a user does it, by the page's own `Apply`.

**Everything compiles, and nothing of the package gives a warning.** The new sample Event plays in both editors and on a phone.

| | 2022.3 | 6000.3 |
|---|---|---|
| Import of the package and all samples: entries in the Console | 0 | 0 of the package |
| Editor, Full and Tiny: compiles | yes, yes | yes, yes |
| Player for Android (IL2CPP, ARM64), Full and Tiny | yes, yes | yes, yes |
| Player for iOS: Unity's build, Full and Tiny | yes, yes | yes, yes |
| the same compiled by Xcode 27.2 | yes, yes, with iOS 15 | yes, yes |
| Warnings of C# or C++ from the package | 0 | 0 |

**Xcode 27.2 does not take a new project of 2022.3 as it is:** Unity sets iOS 12 there, and Xcode wants 15 or later. That is not the package. A line in unity/README.md may save somebody the search: *Player > Target minimum iOS Version: 15*.

## The samples in the editor

| | Full | Tiny |
|---|---|---|
| Event, `Forget` | the window with "400 coins"; "Buy, 400 coins"; then 600 coins, 50 gem and 1 skin, nothing in the Console | no window |
| Event once more, without `Forget` | "this player gets no offer", and the things are there | no window |
| Orbit | the cube flies its whole round | the same |
| Offer | three answers | the same |
| Wasi | "Hello from greeting" | "Hello from the plugin" |
| JavaScript | the three heroes | one error that names the tick |

In Tiny **the Event is an error as MAC.md says it**, once at the import and once in Play, each with "WASM_NO_EXCEPTIONS", and the import also names the tick "Exceptions". The game goes on, with the player's line at the top. The JavaScript sample says "modules from a server are not in this game: Project Settings > WebAssembly, tick "Modules from a server"".

One small thing: the line in Play does not name the tick, only the symbol. The import does. On a phone only the first one is there.

## On the Moto

The four apps, touched as with a finger: with Full the offer comes, "400 coins" opens the question, "Buy, 400 coins" ends with 600 coins and the things. With Tiny there is no window and one error in the log. Both versions of Unity give the same pictures.

[Kit.cs and Play.cs](scripts/editors) run it: `Kit.All` in batch mode with graphics, then `Kit.Set` and `Kit.Build` with P_SET, P_TARGET, P_OUT and P_ID.

## Later, at 9419f9c44

| | 6000.6.7f1 | 6000.3 with the Universal Render Pipeline and only the new Input System | 2022.3 with both |
|---|---|---|---|
| All five samples in the editor, Full and Tiny | right | right, before the pipeline was set | right, before the pipeline was set |
| Players for Android and iOS | Full and Tiny | Full | Full |
| Warnings of the package | one, UAC0009: `DEVELOPMENT_BUILD` in `WasmBehaviour.cs` is deprecated | 0 | 0 |

**The Event plays with Tiny now:** its module needs no exceptions any more.

Not tried: Unity 6000.0, and a finger on the buttons with the new Input System at this commit. The signed order was not looked at apart from what the sample does.

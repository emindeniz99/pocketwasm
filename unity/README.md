# WebAssembly in Unity

Runs `.wasm` modules in a Unity game, in C# only: with Mono and IL2CPP, on phones too. A plugin in C or Rust, a script engine, or rules of the shop can come as a file, also after the game is in the store: read [what the stores say to that](../docs/app-stores.md) first. A module reaches its
own memory and the functions that you give it, nothing else. For the latest version of each line: Unity 2021.3, 2022.3, 6000.0 and later.

It interprets, so it is for events, rules and small work in a frame, not for heavy work in each frame.

## Install

Each release will have the package as a zip to unpack into the folder `Packages` of your project. There is no release yet. Until then one command in a clone of the repository writes the package there, on Windows, a Mac or Linux. It needs [Node](https://nodejs.org) 18 or later and nothing else. Close Unity first, and write the path of your project in place of `MyGame`:

```sh
node unity/stage.mjs MyGame/Packages/com.emindeniz99.pocketwasm
```

`Packages/com.emindeniz99.pocketwasm/package.json` is in your project then. Open the project again: *Project Settings* has a page *WebAssembly*. The same command replaces it with a newer one: [what to look at then](../docs/new-version.md#you-update-this-package).

*Window > Package Manager > In Project > WebAssembly > Samples* has ten samples. In newer versions, such as 6000.3, the Package Manager is below *Window > Package Management*. Import one, add its component to an empty object and press Play:

- **Orbit**: a plugin in C moves a cube in each frame, and calls two functions of the game.
- **Offer**: JavaScript that [JZ](https://github.com/dy/jz) compiled to WebAssembly chooses an offer of the shop. It gets and gives numbers only.
- **Event**: a weekend offer in TypeScript with windows, a clock and saved data. Needs the package Unity UI, which a project from the command line does not have; the Console says so then. Runs with *Tiny* too.
- **JavaScript**: scripts as text, without a build step. QuickJS runs them, `Engines/quickjs.wasm` of the package. Needs the tick *One class for all guests* of [the settings](settings.md#other-ticks). When the project has the part *Saved starts* too, the started engine stays on the device, and the second Play goes on from there. Without it one yellow line says so, and the sample runs all the same.
- **Script games**: seven games that are only a script each, one of them in 3D, on one small host in C#. Change a line while you play, and the game changes. [How](script-games.md)
- **Windows**: an offer and a shop that a script fills, opens and moves. Put it into your app before the release, and your server can send new windows later. Needs the package Unity UI. [How](windows.md)
- **Event demo**: the home screen of a small game, with an offer that runs out, rewards for seven days and a lucky wheel. All of that is one script on the sample *Windows*, so import both. [What is in which file](windows.md#a-small-game-that-does-it)
- **Open door, small** and **Open door, large**: no scene, but files to copy, one of the two or none: [your own plugins and scripts find the classes of the game by their names](../docs/open-door.md), also years after the release.
- **Wasi**: a program that prints. WASI is what such programs ask for the time, random numbers and a place to print. It comes from the core or from a plugin of 4 KB in its place, which can come from a server. It needs *Services* of the settings, which a new project has. Programs that open files need more: [Files of a program](settings.md#files-of-a-program).

## Go on

| You want | Read |
|---|---|
| your class in TypeScript, JavaScript or Lua, as text that you change without a build | [Your first script](first-script.md) |
| <a id="your-first-plugin"></a>to write a plugin in C or Rust, and see it run | [Your first plugin](first-plugin.md) |
| <a id="when-something-is-wrong"></a>to know what an error means, and which line it was | [When something is wrong](first-plugin.md#when-something-is-wrong) |
| a game whose rules are a script that you change while it runs, in the editor, on a phone or on a web page | [Games made of scripts](script-games.md) |
| new windows from your server, made in Unity after the release | [Windows from a server](windows.md) |
| a new version of a plugin, of your app, or of this package | [A new version](../docs/new-version.md) |
| to know why the build for a phone fails, or the app on it | [On the phone](first-plugin.md#it-runs-in-the-editor-and-fails-on-the-phone) |
| <a id="from-a-file-or-a-server"></a>modules that a server gives, kept and signed | [Modules from a file or a server](server.md) |
| <a id="limits"></a>limits for time and memory | [Limits](settings.md#limits) |
| <a id="the-smallest-app"></a><a id="what-is-in-the-game"></a>a small app, and the rest later | [What a server can bring later](settings.md#what-a-server-can-bring-later) |
| a program that opens or keeps files | [Files of a program](settings.md#files-of-a-program) |
| <a id="webgl"></a>a game in a browser | [WebGL](settings.md#webgl) |
| one class of your game for all plugins and scripts, without letters for types | [One class for plugins and scripts](first-plugin.md#one-class-for-plugins-and-scripts) |
| all that the engine can do, in C# without the component | [How to use it](../docs/use.md) |

## Use

1. Put a `.wasm` file below `Assets`. Unity imports it, and an error in it is in the Console at once. The Inspector shows what it exports and imports.
2. Add the component *Scripts > WebAssembly* to an object and give it the file.
3. Write the name of a function in *Start Function* or *Frame Function*. The function of each frame may take the seconds since the last one.

A module that wants functions of the game gets them in C#, in an `Awake` as in [your first plugin](first-plugin.md), because the module starts in `Start`. Each field of the Inspector has the same name in C# without spaces: *Million Steps* is `MillionSteps`.

The type of such a function is a text: `"iif:"` says two whole numbers, a float and no result. The letters are `i` and `l` for 32 and 64 bits, `f` for float and `d` for double. A call takes and gives `long`; `Bits.Of` and `Bits.Float` or `Bits.Double` turn floating point into it and
back. For a float write `Bits.Of(3f)`: a plain 3 is a wrong value there, and no error says so. `WasmBehaviour.Create(gameObject, file)` does it without the Inspector, and `new Instance(file.Module, imports)` without the component. All copies of an asset share `file.Module`: it is read once, and it keeps the code that the first copy made.

**A program with a `main`**, in Rust, C, Kotlin or another language, gets WASI from the component: what it prints is in the Console, and it has the clock and random numbers. Write `_start` into *Start Function*, which is the name of `main` in the file. In Rust: `rustc -O -C strip=symbols --target wasm32-wasip1 greet.rs`. With *Tiny*, [put WASI into the program](../plugins/languages/README.md#a-plugin-that-needs-no-c-from-here) before. The component gives it no files: [Files of a program](settings.md#files-of-a-program).

**A component**, a `.wasm` file whose functions take texts and lists, is an asset like any other when the tick *Component Model* is on. The component *WebAssembly* does not run it: pull it onto a field of the type `WasmFile` and write [`new ComponentFile(file.Bytes)`](../docs/components.md#call-it-from-c) in C#.

## Saved starts

A script engine with a library of the game has much to do before the first script. **Do that on your computer, if you can:** [tools/started](../tools/started/README.md) makes a module of the started engine. It is fast at the first start too, you can sign it, and the app needs nothing for it.

When the start needs the player's device, or the tool refuses the module, take the tick *Saved starts*, which a new project does not have, and add the component *Scripts > WebAssembly Saved Start* beside the first one: the first start does it and saves the state on the device, and the next ones go on
from there. On a server's processor QuickJS with a library of 52 KB was ready after 5 ms instead of 173. On a phone, a Moto, QuickJS without a library took 9 ms from a saved state and 47 without.

```csharp
var saved = gameObject.AddComponent<WasmSavedStart>();
saved.Version = SavedStart.VersionOf(library);    // another library is another start
saved.First = instance => { scripts.Start(instance); scripts.Run(library); };
saved.Restored = scripts.StartRestored;
```

*Functions* of the component calls functions of the module without any C#. *Version* is for what the start uses: `SavedStart.VersionOf` makes it of the text of the library, so nobody has to raise a number. When a class with `[Guest]` has other members after an update of the app, `scripts.StartRestored` refuses the state, and the start is a first one by itself. A new module needs no new version, and a damaged file is written again.

- **Without a long frame:** set *Start Milliseconds Per Frame* to 2 and give the component `StartStep` in place of `First`, as in [your first script](first-script.md#without-a-stutter). Another thread reads the state, and the first start is saved when all of it is done. That one frame writes the file.
- What belongs to every start goes into `Started`. The state has the seed of random numbers too, so a script engine draws the same ones at each start: the sample JavaScript gives it `Random.value` of Unity.
- Unity does not copy a function, so a copy of a template or prefab has no `First` and no `Restored`. Set them in an `Awake` of the same object. A start without `First` has a file of its own.
- Without a *File Name* it has the name of the module, which for one from a server is the last part of its address. `alice/plugin.wasm` and `bob/plugin.wasm` are never taken for each other, but each writes over the file of the other, and each start is a first one. Give them two names.
- The file is in `Application.temporaryCachePath`: the device may delete it, and then the next start is a first one.
- A player who changes the file changes what the scripts do, as with every file on a device. Let a server decide what is worth money, and keep secrets out of the engine.

## Saved states, and pausing

With the tick *Saved states*, which a new project does not have, `b.Instance.Save()` gives the state of a module as bytes. To go on from one, set `Make` before the component starts:

```csharp
b.Make = (module, imports, store) => Instance.FromState(state, module, imports, store);
```

A call of *Frame Function* that needs more than *Milliseconds Per Frame*, 2 at first, goes on in the next frame, and the function is called again after its end, with the seconds since the last call. The game draws and plays meanwhile. `Call` of the
component still ends in an error at its limit. For a call of your own that takes several frames, use `Begin` of the component:

```csharp
b.Begin("solve", (call, error) => { if (error == null) Debug.Log(call.Result); }, 42);
```

The component runs it in each frame for *Milliseconds Per Frame*, 2 at first, up to *Million Steps For Long Work* in all. The function gets the result once, or the error, which the Console has too. When a window has begun the call and closes, the call goes on; look in your function whether the window is still there. When the component itself goes, the function gets an error.

Do not run a call in a coroutine: Unity ends the coroutine with its object, and then the call stands in the middle of the module for good, so nothing else gets in. After five seconds of that the Console says so, in the editor and in development builds.

Calls of one component wait for each other, because a frame can end in the middle of the module's `malloc`:

- While `solve` runs, the *Frame Function* is not called, and it comes before the next `Begin`. Run `solve` in a second component when both have to go on.
- `b.Call` ends a *Frame Function* first that needs more than one frame, up to *Million Steps*, all in this frame. While `solve` runs, `b.Call` is an error.
- A call that waits for a C# function lets others in, and goes on when they have ended.

[The README](../docs/use.md#calls-over-many-frames) has the rule, and `AnyOrder` for modules that need none.

A C# function may give its result later, such as after a download. It says so with `Pending later = c.Later();`, and `later.Done(result)` lets the module go on in the next frame. The module sees a plain call.

## iOS 27 and older lines of Unity

An app for iOS that you build with the SDK of iOS 27 ends at its start when it has no scene, Apple's `UIScene`. Unity 2021.3 and 2022.3 do not write one. Apple stops the app before the first line of PocketWasm runs, and the log says "UIScene life cycle is required for apps built with this SDK".

- Unity 6000.3 writes the scene, and its apps start. 6000.0 was not tried.
- With an older line, add it to the Xcode project that Unity wrote: `UIApplicationSceneManifest` in `Info.plist`, and a scene delegate in `UnityAppController.mm` that starts Unity. [Apple's guide](https://developer.apple.com/documentation/uikit/transitioning-to-the-uikit-scene-based-life-cycle) has the steps. The whole trial of this package ran that way with 2021.3 on an iPad.

## What was tried

`unity/check.sh` compiles the package with the compilers of Unity 2022.3 and 6000.0, with each part in and out, and plays the component, the importer, the page and the samples on a stand-in for Unity. `unity/il2cpp.sh` does it with Unity's
own linker and il2cpp at all four stripping levels. In a real editor, 6000.3 and 2022.3, the first steps of these pages, the scripts and all five samples [ran in a new project](../docs/research/2026-12-28-a-new-project-in-the-real-editor.md), and an app of it on an Android phone. With 2021.3 they ran in the editor, and the whole trial on an Android phone and an iPad ([what was run](../docs/decisions.md)). The [whole trial](../docs/research/2026-12-28-the-last-run-on-two-devices.md), with the five events of the panel, ran on an Android phone, an iPad and in part on an iPhone. **Not tried in a real editor:** what a hand does there with a mouse, such as pulling a file onto a field. [MAC.md](MAC.md) has the steps.
